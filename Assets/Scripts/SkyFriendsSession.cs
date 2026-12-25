using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Relay;
using Unity.Services.Relay.Models;
using Unity.Services.Lobbies;
using Unity.Services.Lobbies.Models;
using UnityEngine;

namespace AmiriOffroad.Native {
    // Internet co-drive with an opt-in public directory and private codes.
    // Relay allocates 1–3 clients; NGO provides
    // DTLS transport. Each driver owns their local vehicle physics; remote
    // visuals are presentation-only (no collision, no remote forces).
    public sealed class SkyFriendsSession : MonoBehaviour {
        const byte Protocol=1;
        const int MaxRoom=4;
        const float SnapshotInterval=.10f,PeerMinInterval=.045f,StaleSeconds=3f;
        const string Hello="amiri.friends.hello.v1",Welcome="amiri.friends.welcome.v1",
            Roster="amiri.friends.roster.v1",Up="amiri.friends.car.up.v1",Down="amiri.friends.car.down.v1";
        enum Phase { Idle,Connecting,Ready,Disconnected }
        static SkyFriendsSession instance;
        NetworkManager net;
        UnityTransport transport;
        GameObject netObject;
        Phase phase;
        int generation,capacity=4,startStage,localSlot,rosterCount;
        string code="",joinInput="",status="Find online drivers or create a private room.";
        bool isHost,driving,handlersReady,closeRequested;
        float deadline,nextSnapshot,nextHello;
        VehicleMotor motor;
        SkyAdventureWorld world;
        uint sequence,relaySequence;
        readonly Dictionary<ulong,Peer> peers=new Dictionary<ulong,Peer>(MaxRoom);
        readonly Dictionary<ulong,int> roster=new Dictionary<ulong,int>(MaxRoom);
        readonly Dictionary<ulong,Ghost> ghosts=new Dictionary<ulong,Ghost>(MaxRoom);
        readonly List<ulong> removed=new List<ulong>(MaxRoom);
        GUIStyle label,heading,field,roomButton,roomSelected,driverNameLabel,roomSmall;
        string nickname="Driver",directoryStatus="Browse to see available public rooms.",ownedLobbyId="",sessionHostName="";
        readonly List<DirectoryRoom> directoryRooms=new List<DirectoryRoom>();
        bool browseEnabled,browseBusy,directoryPingBusy,autoDrive,keyboardForName;
        float nextBrowse,nextDirectoryPing;
        string lastPublished="";int directoryMisses;
        Vector2 directoryScroll;
        sealed class DirectoryRoom {public string Host,Code;public int Count,Capacity,Stage;public bool Driving;}
        const string NicknamePref="amiri.online.nickname";
        static string DirectorySchema=>"amiri-sky-public-v1-"+SkyStageLayout.Count.ToString(System.Globalization.CultureInfo.InvariantCulture);
        static Task authTask;
        TouchScreenKeyboard keyboard;
        sealed class Peer { public int Slot;public bool Hello;public bool HasSequence;public uint LastSequence;public float LastAt=-99; }
        struct Pose {
            public uint Sequence;public int Stage,MapCount,Paint;
            public Vector3 Position;public Quaternion Rotation;public float Speed,Steer;
        }
        sealed class Ghost {
            public GameObject Root,Visual;public Vector3 Target;public Quaternion Rotation;
            public bool HasSequence;public uint Sequence;public float LastAt;
            public Vector3 From;public Quaternion FromRotation;public float Blend;
            public int Paint=-1;
            public readonly List<Transform> Spin=new List<Transform>();
            public readonly List<Transform> Steer=new List<Transform>();
        }
        public static bool Driving=>instance&&instance.driving;
        public static int StartingStage=>instance?instance.startStage:0;

        public static SkyFriendsSession Open(){
            if(instance)return instance;
            instance=new GameObject("Sky Journey online friends").AddComponent<SkyFriendsSession>();
            instance.nickname=CleanName(PlayerPrefs.GetString(NicknamePref,"Driver"),true);
            DontDestroyOnLoad(instance.gameObject);return instance;
        }
        public static void Close(){
            if(!instance)return;var s=instance;instance=null;s.DisposeSession();Destroy(s.gameObject);
        }
        public static void Attach(VehicleMotor car,SkyAdventureWorld map){
            if(!Driving)return;
            instance.motor=car;instance.world=map;instance.nextSnapshot=0;
            // Stagger the cars behind the spawn where the road actually supports
            // each wheel. Ghost cars are intentionally non-colliding.
            if(instance.localSlot>0&&map){
                Vector3 forward=map.Forward;
                Vector3 p=map.Spawn-forward.normalized*(3.4f*instance.localSlot);
                if(map.Sample(p.x,p.z,out float h,out _)&&map.Sample(p.x-1,p.z-1.5f,out _,out _)&&map.Sample(p.x+1,p.z+1.5f,out _,out _)){
                    p.y=h;car.ResetAt(p,Quaternion.LookRotation(forward.sqrMagnitude>.01f?forward:Vector3.forward).eulerAngles.y);
                }
            }
        }
        public static bool DrawHud(Rect rect){
            if(!Driving)return false;var s=instance;s.Styles(rect.height*14);
            HudSkin.DrawCard(rect);
            string msg="ROOM DISCONNECTED • SOLO TEST";
            if(s.phase==Phase.Ready){
                msg=$"ONLINE  {s.rosterCount}/{s.capacity}";
                float nearest=float.PositiveInfinity;ulong nearestId=0;
                if(s.motor)foreach(var kv in s.ghosts){var g=kv.Value;if(!g.HasSequence||Time.realtimeSinceStartup-g.LastAt>StaleSeconds)continue;float d=Vector3.Distance(s.motor.transform.position,g.Target);if(d<nearest){nearest=d;nearestId=kv.Key;}}
                if(!float.IsInfinity(nearest)){string who=!s.isHost&&nearestId==NetworkManager.ServerClientId&&!string.IsNullOrEmpty(s.sessionHostName)?s.sessionHostName:"FRIEND";msg+="  •  "+who+" "+Mathf.RoundToInt(nearest)+"m";}
            }
            // Tap to inspect the online room, then copy the code or leave.
            return GUI.Button(rect,msg,s.roomButton);
        }
        public static void DrawDrivingPanel(Action resume,Action leave){
            if(!Driving){resume();return;}var s=instance;
            Rect safe=DrivingUI.SafeRect();float h=safe.height,w=safe.width,pw=Mathf.Min(w*.75f,h*1.32f),x=safe.center.x-pw*.5f,y=safe.y;
            s.Styles(h);HudSkin.Fill(new Rect(0,0,Screen.width,Screen.height),new Color(.025f,.05f,.055f,.65f));
            HudSkin.DrawCard(new Rect(x,y+h*.07f,pw,h*.86f));
            Rect Row(float top,float height=.065f)=>new Rect(x+pw*.08f,y+top*h,pw*.84f,height*h);
            GUI.Label(Row(.10f,.10f),"ONLINE  /  FRIENDS",s.heading);
            bool ready=s.phase==Phase.Ready;
            if(ready){
                string kind=s.isHost&&!string.IsNullOrEmpty(s.ownedLobbyId)?"PUBLIC ROOM • Drivers can find you":s.isHost?"PRIVATE INVITE ROOM":string.IsNullOrEmpty(s.sessionHostName)?"JOINED ROOM":"DRIVING WITH "+s.sessionHostName;
                GUI.Label(Row(.22f,.07f),kind,s.label);
                GUI.Label(Row(.30f,.07f),s.rosterCount+" / "+s.capacity+" connected",s.heading);
                s.DrawSlots(Row(.38f,.08f));
                if(GUI.Button(Row(.49f,.08f),"COPY ROOM CODE  "+s.code,s.roomButton))GUIUtility.systemCopyBuffer=s.code;
                GUI.Label(Row(.58f,.085f),s.status,s.label);
            }else GUI.Label(Row(.24f,.28f),s.status+" You may continue this unsaved run solo.",s.label);
            if(GUI.Button(Row(.69f,.10f),"CONTINUE DRIVING",s.roomSelected)){resume();return;}
            if(GUI.Button(Row(.81f,.08f),"LEAVE ONLINE  /  MAIN MENU",s.roomButton))leave();
        }
        // Original HTML game showed a named, live player browser rather
        // than only an invite-code form. Public visibility here is explicit.
        public void DrawRoom(Action start,Action back){
            Rect safe=DrivingUI.SafeRect();float h=safe.height,w=safe.width,pw=Mathf.Min(w*.94f,h*1.75f),x=safe.center.x-pw*.5f,y=safe.y;
            Styles(h);HudSkin.DrawCard(new Rect(x,y+h*.035f,pw,h*.93f));
            Rect full(float at,float height=.06f)=>new Rect(x+pw*.055f,y+h*at,pw*.89f,h*height);
            GUI.Label(full(.055f,.08f),"ONLINE  /  PLAY WITH FRIENDS",heading);
            GUI.Label(full(.132f,.065f),"Find a driver and join their world, or invite friends privately. Up to 4 players.",label);
            bool ready=phase==Phase.Ready,busy=phase==Phase.Connecting;
            if(ready){
                // A tap on an online driver's row means join and drive there,
                // as in the original game; invite-code joins still wait here.
                if(autoDrive){autoDrive=false;driving=true;start();return;}
                string visibility=isHost&&!string.IsNullOrEmpty(ownedLobbyId)?"PUBLIC ROOM  •  Visible in driver list":isHost?"PRIVATE ROOM  •  Invite code only":string.IsNullOrEmpty(sessionHostName)?"JOINED ROOM":"JOINED  "+sessionHostName;
                GUI.Label(full(.22f,.07f),visibility,heading);
                GUI.Label(full(.30f,.065f),"ROOM CODE  "+code,heading);
                if(GUI.Button(full(.38f,.075f),"COPY ROOM CODE",roomButton))GUIUtility.systemCopyBuffer=code;
                GUI.Label(full(.47f,.065f),rosterCount+" / "+capacity+" connected  •  Stage "+(Mathf.Max(0,startStage)+1),label);
                DrawSlots(full(.54f,.08f));
                if(GUI.Button(full(.65f,.10f),"DRIVE TOGETHER",roomSelected)){driving=true;start();return;}
                GUI.Label(full(.77f,.065f),status,label);
                if(GUI.Button(full(.86f,.065f),"LEAVE ONLINE  /  BACK",roomButton)){Close();back();}return;
            }
            // In landscape, mirror the original list-first page without
            // hiding the private-code option or reducing touch hit sizes.
            float leftX=x+pw*.055f,leftW=pw*.52f,rightX=x+pw*.61f,rightW=pw*.335f;
            Rect L(float at,float height=.055f)=>new Rect(leftX,y+h*at,leftW,h*height);
            Rect R(float at,float height=.055f)=>new Rect(rightX,y+h*at,rightW,h*height);
            GUI.Label(L(.208f),"YOUR NICKNAME",driverNameLabel);
            bool enabled=GUI.enabled;GUI.enabled=enabled&&!busy&&!shutdownPending;
#if UNITY_ANDROID && !UNITY_EDITOR
            if(GUI.Button(L(.262f,.067f),nickname,roomButton)){keyboardForName=true;keyboard=TouchScreenKeyboard.Open(nickname,TouchScreenKeyboardType.Default,false,false,false,false,"Nickname",16);}
#else
            string enteredName=GUI.TextField(L(.262f,.067f),nickname,16,field);
            if(enteredName!=nickname)nickname=CleanName(enteredName,false);
#endif
            GUI.Label(L(.330f,.055f),"Public rooms use this nickname. Use a nickname, not personal information.",roomSmall);
            GUI.Label(new Rect(leftX,y+h*.393f,leftW*.55f,h*.06f),"ONLINE DRIVERS",driverNameLabel);
            bool canRefresh=!browseBusy&&Time.realtimeSinceStartup>=nextBrowse;
            GUI.enabled=enabled&&!busy&&!shutdownPending&&canRefresh;
            if(GUI.Button(new Rect(leftX+leftW*.58f,y+h*.388f,leftW*.42f,h*.068f),browseBusy?"SEARCHING…":browseEnabled?"REFRESH":"FIND ONLINE",roomButton)){browseEnabled=true;_ = BrowseDirectory();}
            GUI.enabled=enabled&&!busy&&!shutdownPending;
            Rect viewport=L(.465f,.275f);
            HudSkin.DrawCard(viewport);
            float rowH=Mathf.Max(h*.091f,34),rowW=viewport.width-Mathf.Max(20,h*.05f);
            if(directoryRooms.Count==0)GUI.Label(viewport,directoryStatus,label);
            else{
                DirectoryRoom selected=null;
                directoryScroll=GUI.BeginScrollView(viewport,directoryScroll,new Rect(0,0,rowW,Mathf.Max(viewport.height,rowH*directoryRooms.Count)));
                for(int i=0;i<directoryRooms.Count;i++){
                    var driver=directoryRooms[i];float yy=i*rowH;Rect row=new Rect(1,yy,rowW-3,rowH-5);
                    HudSkin.DrawCard(row);GUI.Label(new Rect(row.x+6,row.y,row.width*.67f,row.height*.52f),driver.Host,driverNameLabel);
                    string info="Cruiser • Stage "+(driver.Stage+1)+" • "+driver.Count+"/"+driver.Capacity+(driver.Driving?" • Driving":" • In menu");
                    GUI.Label(new Rect(row.x+6,row.y+row.height*.50f,row.width*.69f,row.height*.46f),info,roomSmall);
                    GUI.enabled=enabled&&!busy&&!shutdownPending&&driver.Count<driver.Capacity;
                    if(GUI.Button(new Rect(row.x+row.width*.72f,row.y+3,row.width*.27f-3,row.height-6),driver.Count>=driver.Capacity?"FULL":"JOIN",roomSelected))selected=driver;
                }
                GUI.EndScrollView();GUI.enabled=enabled&&!busy&&!shutdownPending;
                if(selected!=null){
                    SaveNickname();_ = Connect(false,selected.Capacity,selected.Code,false,selected.Host,true);
                }
            }
            GUI.Label(R(.208f),"CREATE ROOM",driverNameLabel);
            float third=rightW/3;
            for(int i=2;i<=4;i++)if(GUI.Button(new Rect(rightX+(i-2)*third,y+h*.265f,third-3,h*.07f),i.ToString(),capacity==i?roomSelected:roomButton))capacity=i;
            GUI.Label(R(.338f,.08f),"PUBLIC: nickname, car, stage, room count and code can be found by other players.",roomSmall);
            if(GUI.Button(R(.419f,.075f),"GO ONLINE  /  PUBLIC",roomSelected)){SaveNickname();_ = Connect(true,capacity,"",true);}
            if(GUI.Button(R(.505f,.072f),"CREATE PRIVATE ROOM",roomButton)){SaveNickname();_ = Connect(true,capacity,"");}
#if UNITY_ANDROID && !UNITY_EDITOR
            if(GUI.Button(R(.586f,.067f),string.IsNullOrEmpty(joinInput)?"ENTER INVITE CODE":joinInput,roomButton)){keyboardForName=false;keyboard=TouchScreenKeyboard.Open(joinInput,TouchScreenKeyboardType.ASCIICapable,false,false,false,false,"Invite code",12);}
#else
            joinInput=GUI.TextField(R(.586f,.067f),joinInput,12,field).ToUpperInvariant();
#endif
            if(GUI.Button(R(.663f,.073f),"JOIN WITH CODE",roomButton)){SaveNickname();_ = Connect(false,capacity,joinInput);}
            GUI.enabled=enabled;
            GUI.Label(full(.755f,.085f),busy?status:directoryRooms.Count>0&&browseEnabled?directoryStatus+"  "+status:status,label);
            if(GUI.Button(full(.86f,.065f),busy?"CANCEL  /  BACK":"BACK",roomButton)){Close();back();}
        }
        static string CleanName(string value,bool useDefault){
            // User names are labels, not markup or identifiers. Bound the
            // posted alias; do not send account name, mail or device IDs.
            var chars=new System.Text.StringBuilder(16);
            foreach(char c in value??""){if(chars.Length>=16)break;if(char.IsLetterOrDigit(c)||c==' '||c=='_'||c=='-')chars.Append(c);}
            string n=chars.ToString();if(useDefault)n=n.Trim();
            return useDefault&&n.Length==0?"Driver":n;
        }
        void SaveNickname(){nickname=CleanName(nickname,true);PlayerPrefs.SetString(NicknamePref,nickname);PlayerPrefs.Save();}
        static bool ValidRoomCode(string s){
            if(string.IsNullOrEmpty(s)||s.Length<4||s.Length>12)return false;
            foreach(char c in s)if(c<'0'||(c>'9'&&c<'A')||c>'Z')return false;return true;
        }
        static async Task InitializeAndSignIn(){
            if(string.IsNullOrEmpty(Application.cloudProjectId))throw new InvalidOperationException("Project not linked");
            await UnityServices.InitializeAsync();
            if(!AuthenticationService.Instance.IsSignedIn)await AuthenticationService.Instance.SignInAnonymouslyAsync();
        }
        static Task EnsureAuthentication(){
            if(authTask==null||authTask.IsCompleted)authTask=InitializeAndSignIn();
            return authTask;
        }
        static string LobbyValue(Lobby room,string key){
            return room?.Data!=null&&room.Data.TryGetValue(key,out DataObject v)&&v!=null?v.Value??"":"";
        }
        static Dictionary<string,DataObject> PublicData(string invite,int count,int stage,bool onRoad){
            // Only public rooms get this data. The Relay join handle in an
            // intentionally open room is public; no private-room code is sent.
            return new Dictionary<string,DataObject>{
                {"schema",new DataObject(DataObject.VisibilityOptions.Public,DirectorySchema,DataObject.IndexOptions.S1)},
                {"join",new DataObject(DataObject.VisibilityOptions.Public,invite)},
                {"car",new DataObject(DataObject.VisibilityOptions.Public,"Cruiser")},
                {"count",new DataObject(DataObject.VisibilityOptions.Public,count.ToString(System.Globalization.CultureInfo.InvariantCulture))},
                {"stage",new DataObject(DataObject.VisibilityOptions.Public,stage.ToString(System.Globalization.CultureInfo.InvariantCulture))},
                {"driving",new DataObject(DataObject.VisibilityOptions.Public,onRoad?"1":"0")}
            };
        }
        static async Task RemoveOwnedLobby(string id){
            if(string.IsNullOrEmpty(id))return;
            try{await LobbyService.Instance.DeleteLobbyAsync(id);}catch(Exception){/* heartbeat stops; abandoned listing expires */}
        }
        void Unlist(){
            string id=ownedLobbyId;ownedLobbyId="";directoryPingBusy=false;directoryMisses=0;lastPublished="";
            if(!string.IsNullOrEmpty(id))_ = RemoveOwnedLobby(id);
        }
        static async Task IgnoreLateQuery(Task<QueryResponse> query){try{await query;}catch(Exception){}}
        async Task BrowseDirectory(){
            if(!browseEnabled||browseBusy||driving||phase==Phase.Connecting||phase==Phase.Ready||shutdownPending||Time.realtimeSinceStartup<nextBrowse)return;
            browseBusy=true;nextBrowse=Time.realtimeSinceStartup+8;int ticket=generation;
            if(directoryRooms.Count==0)directoryStatus="Connecting to public directory…";
            try{
                var auth=EnsureAuthentication();if(await Task.WhenAny(auth,Task.Delay(12000))!=auth){_ = IgnoreLateRequest(auth);throw new TimeoutException("Directory authentication timeout");}await auth;if(!Current(ticket))return;
                var query=LobbyService.Instance.QueryLobbiesAsync(new QueryLobbiesOptions{
                    Count=40,Filters=new List<QueryFilter>{new QueryFilter(QueryFilter.FieldOptions.S1,DirectorySchema,QueryFilter.OpOptions.EQ)}
                });
                if(await Task.WhenAny(query,Task.Delay(9000))!=query){_ = IgnoreLateQuery(query);throw new TimeoutException("Directory query timeout");}
                var response=await query;
                if(!Current(ticket))return;
                var next=new List<DirectoryRoom>();var known=new HashSet<string>();
                if(response?.Results!=null)foreach(var room in response.Results){
                    if(room==null||room.IsPrivate||room.MaxPlayers<2||room.MaxPlayers>MaxRoom||LobbyValue(room,"schema")!=DirectorySchema||LobbyValue(room,"car")!="Cruiser")continue;
                    string invite=LobbyValue(room,"join");if(!ValidRoomCode(invite)||!known.Add(invite))continue;
                    if(!int.TryParse(LobbyValue(room,"count"),out int count)||count<1||count>room.MaxPlayers||!int.TryParse(LobbyValue(room,"stage"),out int stage)||stage<0||stage>=SkyStageLayout.Count)continue;
                    string mode=LobbyValue(room,"driving");if(mode!="1"&&mode!="0")continue;
                    next.Add(new DirectoryRoom{Host=CleanName(room.Name,true),Code=invite,Count=count,Capacity=room.MaxPlayers,Stage=stage,Driving=mode=="1"});
                }
                next.Sort((a,b)=>{int result=(a.Count>=a.Capacity).CompareTo(b.Count>=b.Capacity);if(result==0)result=a.Stage.CompareTo(b.Stage);return result!=0?result:string.CompareOrdinal(a.Host,b.Host);});
                directoryRooms.Clear();directoryRooms.AddRange(next);
                directoryStatus=next.Count==0?"No drivers online yet. Create your public room and others can join.":next.Count+" public room"+(next.Count==1?"":"s")+" available.";
                if(status=="Public directory unavailable. Private invite codes are still available.")status="Find online drivers or create a private room.";
            }catch(Exception e){if(Current(ticket)){directoryRooms.Clear();directoryStatus="Public list unavailable. Try again later.";status="Public directory unavailable. Private invite codes are still available.";browseEnabled=false;Debug.LogWarning("Sky public directory query failed: "+e.GetType().Name);}}
            finally{if(Current(ticket))browseBusy=false;}
        }
        static async Task DeleteLateListing(Task<Lobby> creation){try{var late=await creation;if(late!=null)await RemoveOwnedLobby(late.Id);}catch(Exception){}}
        async Task PublishDirectory(int ticket,string invite){
            string createdId="";
            try{
                var creation=LobbyService.Instance.CreateLobbyAsync(CleanName(nickname,true),capacity,new CreateLobbyOptions{
                    IsPrivate=false,Data=PublicData(invite,rosterCount,startStage,false)
                });
                if(await Task.WhenAny(creation,Task.Delay(9000))!=creation){
                    _ = DeleteLateListing(creation);
                    if(Current(ticket))status="Public listing timed out. Your Relay room works by private code instead.";
                    return;
                }
                var room=await creation;
                createdId=room?.Id??"";if(string.IsNullOrEmpty(createdId))throw new InvalidOperationException("Lobby not created");
                if(!Current(ticket)){await RemoveOwnedLobby(createdId);return;}
                ownedLobbyId=createdId;nextDirectoryPing=Time.realtimeSinceStartup+12;lastPublished=rosterCount+"|"+startStage+"|False";directoryMisses=0;
                status="Public room is visible. Drive now and other players can join.";
            }catch(Exception e){
                if(!string.IsNullOrEmpty(createdId)&&ownedLobbyId!=createdId)_ = RemoveOwnedLobby(createdId);
                if(Current(ticket)){ownedLobbyId="";status="Public listing unavailable. Your Relay room works by private code instead.";Debug.LogWarning("Sky public listing failed: "+e.GetType().Name);}
            }
        }
        static async Task IgnoreLateRequest(Task request){try{await request;}catch(Exception){}}
        async Task MaintainListing(int ticket,string id,int count,int stage,bool onRoad){
            directoryPingBusy=true;nextDirectoryPing=Time.realtimeSinceStartup+12;
            string key=count+"|"+stage+"|"+onRoad;
            try{
                bool changed=lastPublished!=key;
                Task refresh=changed?(Task)LobbyService.Instance.UpdateLobbyAsync(id,new UpdateLobbyOptions{Data=PublicData(code,count,stage,onRoad)}):LobbyService.Instance.SendHeartbeatPingAsync(id);
                if(await Task.WhenAny(refresh,Task.Delay(6000))!=refresh){_ = IgnoreLateRequest(refresh);throw new TimeoutException("Listing refresh timeout");}
                await refresh;
                if(Current(ticket)&&ownedLobbyId==id){if(changed)lastPublished=key;directoryMisses=0;if(status.StartsWith("Refreshing public listing"))status="Public room is visible. Other drivers may join.";}
            }catch(Exception e){
                if(Current(ticket)&&ownedLobbyId==id){
                    if(++directoryMisses>=2){Unlist();status="Public listing lost; invite code still works.";}
                    else status="Refreshing public listing. Your Relay room is still connected.";
                    Debug.LogWarning("Sky public listing heartbeat failed: "+e.GetType().Name);
                }
            }finally{if(Current(ticket)&&ownedLobbyId==id)directoryPingBusy=false;}
        }
        void DrawSlots(Rect area){
            float width=area.width/capacity;
            for(int n=0;n<capacity;n++){
                bool self=n==localSlot,connected=self||roster.ContainsValue(n);
                // A guest may receive Welcome just before the complete roster.
                if(!connected&&!isHost&&roster.Count==0)connected=n==0;
                Rect r=new Rect(area.x+n*width+2,area.y,width-4,area.height);HudSkin.DrawCard(r);
                string title=self?"YOU":connected?(n==0?"HOST":"FRIEND "+(n+1)):"OPEN";
                GUI.Label(r,title,label);
            }
        }
        void Styles(float h){
            if(heading==null){
                heading=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter,fontStyle=FontStyle.Bold,wordWrap=true,normal={textColor=HudSkin.Text}};
                label=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter,wordWrap=true,normal={textColor=HudSkin.Muted}};
                field=new GUIStyle(GUI.skin.textField){alignment=TextAnchor.MiddleCenter,fontStyle=FontStyle.Bold};
                roomButton=new GUIStyle(HudSkin.Button()){alignment=TextAnchor.MiddleCenter,fontStyle=FontStyle.Bold};
                roomSelected=new GUIStyle(HudSkin.Button(true)){alignment=TextAnchor.MiddleCenter,fontStyle=FontStyle.Bold};
                driverNameLabel=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleLeft,fontStyle=FontStyle.Bold,richText=false,normal={textColor=HudSkin.Text}};
                roomSmall=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleLeft,wordWrap=true,richText=false,normal={textColor=HudSkin.Muted}};
            }
            heading.fontSize=Mathf.Max(15,Mathf.RoundToInt(h*.045f));label.fontSize=Mathf.Max(11,Mathf.RoundToInt(h*.027f));field.fontSize=Mathf.Max(14,Mathf.RoundToInt(h*.034f));
            roomButton.fontSize=roomSelected.fontSize=Mathf.Max(12,Mathf.RoundToInt(h*.027f));driverNameLabel.fontSize=Mathf.Max(12,Mathf.RoundToInt(h*.027f));roomSmall.fontSize=Mathf.Max(10,Mathf.RoundToInt(h*.022f));
        }
        bool Current(int ticket)=>this&&instance==this&&ticket==generation&&!closeRequested;
        async Task Connect(bool host,int size,string digits,bool publish=false,string hostAlias="",bool driveOnJoin=false){
            if(phase==Phase.Connecting||phase==Phase.Ready||shutdownPending)return;
            digits=(digits??"").Trim().ToUpperInvariant();
            if(!host&&(digits.Length<4||digits.Length>12)){status="Enter the room code shared by your friend.";return;}
            if(!host)foreach(char c in digits)if(c<'0'||(c>'9'&&c<'A')||c>'Z'){status="Room code must contain letters or numbers.";return;}
            // No external service calls until the player deliberately selects
            // create/join. Offline mode never initializes or signs in to UGS.
            int ticket=++generation;browseBusy=false;autoDrive=driveOnJoin;sessionHostName=host?CleanName(nickname,true):CleanName(hostAlias,false);
            isHost=host;capacity=Mathf.Clamp(size,2,MaxRoom);phase=Phase.Connecting;
            status="Connecting securely to Unity Relay…";deadline=Time.realtimeSinceStartup+35f;
            CloseNetwork();
            try{
                // The previous NGO singleton is destroyed at the frame boundary.
                await Task.Yield();if(!Current(ticket))return;
                if(string.IsNullOrEmpty(Application.cloudProjectId))
                    throw new InvalidOperationException("Project not linked");
                await EnsureAuthentication();
                if(!Current(ticket))return;
                if(NetworkManager.Singleton)throw new InvalidOperationException("Network manager still closing");
                netObject=new GameObject("Sky Friends Relay network");
                transport=netObject.AddComponent<UnityTransport>();
                net=netObject.AddComponent<NetworkManager>();
                net.NetworkConfig=new NetworkConfig{
                    NetworkTransport=transport,EnableSceneManagement=false,ConnectionApproval=true,
                    ConnectionData=new byte[]{Protocol},PlayerPrefab=null,TickRate=20,EnableNetworkLogs=false
                };
                net.ConnectionApprovalCallback=Approve;
                net.OnClientDisconnectCallback+=Disconnected;
                net.OnTransportFailure+=TransportFailure;
                if(host){
                    var allocation=await RelayService.Instance.CreateAllocationAsync(capacity-1);
                    if(!Current(ticket))return;
                    transport.SetRelayServerData(AllocationUtils.ToRelayServerData(allocation,"dtls"));
                    string invite=await RelayService.Instance.GetJoinCodeAsync(allocation.AllocationId);
                    if(!Current(ticket))return;
                    if(string.IsNullOrEmpty(invite)||!net.StartHost())throw new InvalidOperationException("Host failed");
                    if(!Current(ticket))return;
                    code=invite;localSlot=0;startStage=0;roster.Clear();roster[NetworkManager.ServerClientId]=0;
                    rosterCount=1;RegisterHandlers();
                    if(publish){status="Publishing your public room…";deadline=Time.realtimeSinceStartup+15f;await PublishDirectory(ticket,invite);if(!Current(ticket))return;}
                    else status="Private room created. Share the code directly with friends.";
                    phase=Phase.Ready;
                }else{
                    var allocation=await RelayService.Instance.JoinAllocationAsync(joinCode:digits);
                    if(!Current(ticket))return;
                    transport.SetRelayServerData(AllocationUtils.ToRelayServerData(allocation,"dtls"));
                    code=digits;
                    if(!net.StartClient())throw new InvalidOperationException("Client failed");
                    if(!Current(ticket))return;
                    RegisterHandlers();status="Waiting for the host to accept…";
                }
            }catch(Exception e){
                if(Current(ticket)){
                    // Do not expose account identifiers, authentication tokens,
                    // allocation credentials or raw service error payloads.
                    Debug.LogWarning("Sky Friends connection failed: "+e.GetType().Name);
                    Fail(string.IsNullOrEmpty(Application.cloudProjectId)?"Unity project not linked. Enable Relay and Authentication in your own project.":"Could not connect. Check internet, room code and Relay setup, then retry.");
                }
            }
        }
        void Approve(NetworkManager.ConnectionApprovalRequest req,NetworkManager.ConnectionApprovalResponse response){
            response.CreatePlayerObject=false;response.Pending=false;
            if(req.ClientNetworkId==NetworkManager.ServerClientId){response.Approved=true;return;}
            bool valid=isHost&&net&&req.Payload!=null&&req.Payload.Length==1&&req.Payload[0]==Protocol;
            if(!valid){response.Approved=false;response.Reason="Incompatible build";return;}
            if(peers.ContainsKey(req.ClientNetworkId)){response.Approved=true;return;}
            if(peers.Count>=capacity-1){response.Approved=false;response.Reason="Room full";return;}
            int slot=1;while(slot<capacity&&SlotTaken(slot))slot++;
            if(slot>=capacity){response.Approved=false;response.Reason="Room full";return;}
            peers.Add(req.ClientNetworkId,new Peer{Slot=slot});
            response.Approved=true;
        }
        bool SlotTaken(int slot){foreach(var p in peers.Values)if(p.Slot==slot)return true;return false;}
        void RegisterHandlers(){
            if(handlersReady||!net||net.CustomMessagingManager==null)return;
            var m=net.CustomMessagingManager;
            m.RegisterNamedMessageHandler(Hello,ReceiveHello);m.RegisterNamedMessageHandler(Welcome,ReceiveWelcome);
            m.RegisterNamedMessageHandler(Roster,ReceiveRoster);m.RegisterNamedMessageHandler(Up,ReceiveUp);m.RegisterNamedMessageHandler(Down,ReceiveDown);
            handlersReady=true;
        }
        void Send(string name,ulong id,FastBufferWriter writer,NetworkDelivery delivery=NetworkDelivery.ReliableSequenced){
            if(!net||!net.IsListening||!handlersReady)return;
            net.CustomMessagingManager.SendNamedMessage(name,id,writer,delivery);
        }
        void ReceiveHello(ulong sender,FastBufferReader reader){
            if(!isHost||!peers.TryGetValue(sender,out var p))return;
            try{
                if(reader.Length-reader.Position!=1)return;reader.ReadValueSafe(out byte v);if(v!=Protocol)return;
                p.Hello=true;roster[sender]=p.Slot;rosterCount=roster.Count;
                using var writer=new FastBufferWriter(32,Allocator.Temp);
                writer.WriteValueSafe(Protocol);writer.WriteValueSafe(capacity);writer.WriteValueSafe(p.Slot);
                writer.WriteValueSafe(world?world.CurrentStage:0);writer.WriteValueSafe(rosterCount);
                Send(Welcome,sender,writer);BroadcastRoster();
            }catch(Exception){/* malformed message; ignored */}
        }
        void ReceiveWelcome(ulong sender,FastBufferReader reader){
            if(isHost||sender!=NetworkManager.ServerClientId||phase!=Phase.Connecting)return;
            try{
                if(reader.Length-reader.Position!=17)return;
                reader.ReadValueSafe(out byte v);reader.ReadValueSafe(out int cap);reader.ReadValueSafe(out int slot);
                reader.ReadValueSafe(out int stage);reader.ReadValueSafe(out int count);
                if(v!=Protocol||cap<2||cap>MaxRoom||slot<1||slot>=cap||stage<0||stage>=256||count<2||count>cap)return;
                capacity=cap;localSlot=slot;startStage=stage;rosterCount=count;
                phase=Phase.Ready;status="Connected. Drive together or wait for your friends.";
            }catch(Exception){}
        }
        void BroadcastRoster(){
            if(!isHost||!net)return;
            rosterCount=roster.Count;
            using var writer=new FastBufferWriter(64,Allocator.Temp);
            writer.WriteValueSafe(rosterCount);writer.WriteValueSafe(world?world.CurrentStage:0);foreach(var kv in roster){writer.WriteValueSafe(kv.Key);writer.WriteValueSafe(kv.Value);}
            foreach(var p in peers)if(p.Value.Hello)Send(Roster,p.Key,writer);
        }
        void ReceiveRoster(ulong sender,FastBufferReader reader){
            if(isHost||sender!=NetworkManager.ServerClientId||phase!=Phase.Ready)return;
            try{
                if(reader.Length-reader.Position<8)return;
                reader.ReadValueSafe(out int count);reader.ReadValueSafe(out int hostStage);
                if(count<1||count>MaxRoom||hostStage<0||hostStage>=256||reader.Length-reader.Position!=12*count)return;
                var next=new Dictionary<ulong,int>(MaxRoom);int used=0;
                for(int i=0;i<count;i++){
                    reader.ReadValueSafe(out ulong id);reader.ReadValueSafe(out int slot);
                    if(slot<0||slot>=capacity||next.ContainsKey(id)||(used&(1<<slot))!=0)return;
                    used|=1<<slot;next.Add(id,slot);
                }
                if(!next.TryGetValue(NetworkManager.ServerClientId,out int hostSlot)||hostSlot!=0)return;
                if(!next.TryGetValue(net.LocalClientId,out int ownSlot)||ownSlot!=localSlot)return;
                roster.Clear();foreach(var kv in next)roster.Add(kv.Key,kv.Value);rosterCount=roster.Count;if(!driving)startStage=hostStage;
                removed.Clear();foreach(var kv in ghosts)if(!roster.ContainsKey(kv.Key))removed.Add(kv.Key);
                foreach(var id in removed)RemoveGhost(id);
            }catch(Exception){}
        }
        const int PoseBytes=52; // sequence, stage, map count, paint, 3 position, 4 rotation, speed, steer
        static void WritePose(FastBufferWriter w,Pose p){
            w.WriteValueSafe(p.Sequence);w.WriteValueSafe(p.Stage);w.WriteValueSafe(p.MapCount);w.WriteValueSafe(p.Paint);
            w.WriteValueSafe(p.Position.x);w.WriteValueSafe(p.Position.y);w.WriteValueSafe(p.Position.z);
            w.WriteValueSafe(p.Rotation.x);w.WriteValueSafe(p.Rotation.y);w.WriteValueSafe(p.Rotation.z);w.WriteValueSafe(p.Rotation.w);
            w.WriteValueSafe(p.Speed);w.WriteValueSafe(p.Steer);
        }
        static Pose ReadPose(FastBufferReader r){
            Pose p=new Pose();r.ReadValueSafe(out p.Sequence);r.ReadValueSafe(out p.Stage);r.ReadValueSafe(out p.MapCount);r.ReadValueSafe(out p.Paint);
            r.ReadValueSafe(out float x);r.ReadValueSafe(out float y);r.ReadValueSafe(out float z);p.Position=new Vector3(x,y,z);
            r.ReadValueSafe(out float qx);r.ReadValueSafe(out float qy);r.ReadValueSafe(out float qz);r.ReadValueSafe(out float qw);p.Rotation=new Quaternion(qx,qy,qz,qw);
            r.ReadValueSafe(out p.Speed);r.ReadValueSafe(out p.Steer);return p;
        }
        static bool Finite(float n)=>!float.IsNaN(n)&&!float.IsInfinity(n);
        static bool Newer(uint a,uint b)=>unchecked((int)(a-b))>0;
        static bool Valid(ref Pose p){
            if(p.MapCount<1||p.MapCount>256||p.Stage<0||p.Stage>=p.MapCount||p.Paint<0||p.Paint>=CarTuning.Paints.Length)return false;
            if(!Finite(p.Position.x)||!Finite(p.Position.y)||!Finite(p.Position.z)||Mathf.Abs(p.Position.x)>100000||Mathf.Abs(p.Position.y)>100000||Mathf.Abs(p.Position.z)>100000)return false;
            float m=p.Rotation.x*p.Rotation.x+p.Rotation.y*p.Rotation.y+p.Rotation.z*p.Rotation.z+p.Rotation.w*p.Rotation.w;
            if(!Finite(m)||m<.5f||m>1.5f||!Finite(p.Speed)||Mathf.Abs(p.Speed)>120||!Finite(p.Steer)||Mathf.Abs(p.Steer)>1.02f)return false;
            p.Rotation=Quaternion.Normalize(p.Rotation);p.Steer=Mathf.Clamp(p.Steer,-1,1);
            return true;
        }
        void ReceiveUp(ulong sender,FastBufferReader reader){
            if(!isHost||!peers.TryGetValue(sender,out var peer)||!peer.Hello||reader.Length-reader.Position!=PoseBytes)return;
            float now=Time.realtimeSinceStartup;if(now-peer.LastAt<PeerMinInterval)return;
            try{
                Pose p=ReadPose(reader);if(!Valid(ref p)||peer.HasSequence&&!Newer(p.Sequence,peer.LastSequence))return;
                if(world&&p.MapCount!=world.StageCount)return;
                peer.LastSequence=p.Sequence;peer.HasSequence=true;peer.LastAt=now;
                // Host supplies identity and outgoing sequence. A client can
                // never choose another player's ID or write to their physics.
                p.Sequence=++relaySequence;AcceptPose(sender,p);ForwardPose(sender,p);
            }catch(Exception){}
        }
        void ReceiveDown(ulong sender,FastBufferReader reader){
            if(isHost||sender!=NetworkManager.ServerClientId||phase!=Phase.Ready||!net||reader.Length-reader.Position!=8+PoseBytes)return;
            try{
                reader.ReadValueSafe(out ulong id);if(id==net.LocalClientId||!roster.ContainsKey(id))return;
                Pose p=ReadPose(reader);if(!Valid(ref p))return;AcceptPose(id,p);
                if(!driving&&id==NetworkManager.ServerClientId)startStage=p.Stage;
            }catch(Exception){}
        }
        void ForwardPose(ulong owner,Pose p){
            if(!isHost||!net)return;
            using var writer=new FastBufferWriter(80,Allocator.Temp);writer.WriteValueSafe(owner);WritePose(writer,p);
            foreach(var peer in peers)if(peer.Key!=owner&&peer.Value.Hello)
                Send(Down,peer.Key,writer,NetworkDelivery.UnreliableSequenced);
        }
        void SendSnapshot(){
            if(!motor||!world||!net)return;
            int paint=motor.Tuning==null?0:motor.Tuning.Paint;
            Pose p=new Pose{Sequence=++sequence,Stage=world.CurrentStage,MapCount=world.StageCount,Paint=paint,
                Position=motor.transform.position,Rotation=motor.transform.rotation,Speed=motor.Speed,Steer=Mathf.Clamp(motor.Steering,-1,1)};
            if(!Valid(ref p))return;
            if(isHost){p.Sequence=++relaySequence;ForwardPose(NetworkManager.ServerClientId,p);}
            else{
                using var writer=new FastBufferWriter(64,Allocator.Temp);WritePose(writer,p);
                Send(Up,NetworkManager.ServerClientId,writer,NetworkDelivery.UnreliableSequenced);
            }
        }
        void AcceptPose(ulong id,Pose p){
            if(!driving||!world||p.MapCount!=world.StageCount)return;
            if(!ghosts.TryGetValue(id,out var g)){
                if(ghosts.Count>=MaxRoom-1)return;g=new Ghost();ghosts.Add(id,g);
            }
            if(g.HasSequence&&!Newer(p.Sequence,g.Sequence))return;
            g.HasSequence=true;g.Sequence=p.Sequence;g.LastAt=Time.realtimeSinceStartup;
            g.Target=p.Position;g.Rotation=p.Rotation;
            // Don't instantiate a distant car on an island that isn't currently
            // streamed. All friends can drive at their own pace and regroup.
            bool visible=world.Sample(p.Position.x,p.Position.z,out float top,out _)&&Mathf.Abs(p.Position.y-top)<12;
            if(!visible){if(g.Root)g.Root.SetActive(false);return;}
            if(!g.Root)CreateGhost(id,g,p.Position,p.Rotation);
            if(!g.Root)return;
            bool snap=!g.Root.activeSelf||Vector3.Distance(g.Root.transform.position,p.Position)>18f;
            g.Root.SetActive(true);
            if(snap)g.Root.transform.SetPositionAndRotation(p.Position,p.Rotation);
            g.From=g.Root.transform.position;g.FromRotation=g.Root.transform.rotation;g.Blend=0;
            PaintGhost(g,p.Paint);
            foreach(var t in g.Steer)t.localRotation=Quaternion.Euler(0,p.Steer*27,0);
            gSpeed[id]=p.Speed;
        }
        readonly Dictionary<ulong,float> gSpeed=new Dictionary<ulong,float>(MaxRoom);
        void CreateGhost(ulong id,Ghost g,Vector3 p,Quaternion q){
            var prefab=Resources.Load<GameObject>("CarModels/CruiserLow");
            if(!prefab)prefab=Resources.Load<GameObject>("CarModels/CruiserMid");
            if(!prefab)return;
            g.Root=new GameObject("Friend vehicle "+id);
            g.Visual=Instantiate(prefab,g.Root.transform);g.Visual.SetActive(true);
            foreach(var body in g.Visual.GetComponentsInChildren<Rigidbody>(true)){body.isKinematic=true;body.detectCollisions=false;}
            foreach(var c in g.Visual.GetComponentsInChildren<Collider>(true))c.enabled=false;
            foreach(var audio in g.Visual.GetComponentsInChildren<AudioSource>(true))audio.enabled=false;
            Renderer fr=null,rr=null;
            var renderers=g.Visual.GetComponentsInChildren<Renderer>(true);
            foreach(var r in renderers){string n=r.name.ToLowerInvariant();if(n.Contains("wheel_fr"))fr=r;if(n.Contains("wheel_rr"))rr=r;}
            if(fr&&rr&&g.Root.transform.InverseTransformPoint(fr.bounds.center).z<g.Root.transform.InverseTransformPoint(rr.bounds.center).z)
                g.Visual.transform.localRotation=Quaternion.Euler(0,180,0);
            foreach(var r in renderers){
                string n=r.name.ToLowerInvariant();bool front=n.Contains("wheel_fr")||n.Contains("wheel_fl");
                if(!front&&!n.Contains("wheel_rr")&&!n.Contains("wheel_rl"))continue;
                var pivot=new GameObject("Remote wheel steer").transform;pivot.SetParent(g.Root.transform,false);pivot.position=r.bounds.center;
                var roll=new GameObject("Remote wheel roll").transform;roll.SetParent(pivot,false);r.transform.SetParent(roll,true);
                if(front)g.Steer.Add(pivot);g.Spin.Add(roll);
            }
            g.Root.transform.SetPositionAndRotation(p,q);
        }
        void PaintGhost(Ghost g,int paint){
            if(g.Paint==paint||!g.Root)return;g.Paint=paint;if(!ColorUtility.TryParseHtmlString(CarTuning.Paints[paint],out var color))return;
            var block=new MaterialPropertyBlock();
            foreach(var r in g.Root.GetComponentsInChildren<Renderer>(true)){
                var mats=r.sharedMaterials;for(int i=0;i<mats.Length;i++){
                    var m=mats[i];if(!m||!m.HasProperty("_BaseColor"))continue;string n=m.name.ToLowerInvariant();
                    if(n!="material_32"&&!n.Contains("smallspecmap__paint")&&!n.Contains("roof_paint"))continue;
                    r.GetPropertyBlock(block,i);block.SetColor("_BaseColor",color);r.SetPropertyBlock(block,i);block.Clear();
                }
            }
        }
        void RemoveGhost(ulong id){if(ghosts.TryGetValue(id,out var g)){if(g.Root)Destroy(g.Root);ghosts.Remove(id);}gSpeed.Remove(id);}
        void Disconnected(ulong id){
            if(closeRequested)return;
            if(isHost&&id!=NetworkManager.ServerClientId){peers.Remove(id);roster.Remove(id);RemoveGhost(id);BroadcastRoster();}
            else Fail(driving?"Host disconnected. Continue solo or return to menu.":"Room unavailable or host disconnected. Try a fresh code.");
        }
        void TransportFailure(){if(!closeRequested)Fail("Relay connection lost. Return to menu or retry.");}
        void Fail(string msg){
            generation++;phase=Phase.Disconnected;status=msg;code="";rosterCount=0;autoDrive=false;browseBusy=false;
            // Shutdown on next Unity update, not while NGO is dispatching a callback.
            shutdownPending=true;
        }
        bool shutdownPending;
        void Update(){
            if(shutdownPending){shutdownPending=false;CloseNetwork();}
            if(keyboard!=null){if(keyboardForName)nickname=CleanName(keyboard.text,false);else {joinInput=(keyboard.text??"").Trim().ToUpperInvariant();if(joinInput.Length>12)joinInput=joinInput.Substring(0,12);}if(keyboard.status!=TouchScreenKeyboard.Status.Visible){if(keyboardForName)SaveNickname();keyboard=null;}}
            if((phase==Phase.Idle||phase==Phase.Disconnected)&&browseEnabled&&!driving&&!browseBusy&&Time.realtimeSinceStartup>=nextBrowse)_ = BrowseDirectory();
            if(net&&net.IsListening&&!handlersReady)RegisterHandlers();
            if(phase==Phase.Connecting){
                if(Time.realtimeSinceStartup>deadline){Fail("Connection timed out. Check internet/Relay and retry.");return;}
                if(!isHost&&net&&net.IsConnectedClient&&handlersReady&&Time.realtimeSinceStartup>=nextHello){
                    nextHello=Time.realtimeSinceStartup+1.5f;
                    using var writer=new FastBufferWriter(8,Allocator.Temp);writer.WriteValueSafe(Protocol);
                    Send(Hello,NetworkManager.ServerClientId,writer);
                }
            }
            if(phase!=Phase.Ready)return;
            if(!net||!net.IsListening||!net.IsConnectedClient){Fail("Room disconnected.");return;}
            if(driving&&Time.unscaledTime>=nextSnapshot){nextSnapshot=Time.unscaledTime+SnapshotInterval;SendSnapshot();}
            if(isHost&&!string.IsNullOrEmpty(ownedLobbyId)&&!directoryPingBusy){
                int advertisedStage=world?world.CurrentStage:startStage;
                string desired=rosterCount+"|"+advertisedStage+"|"+driving;
                if(desired!=lastPublished)nextDirectoryPing=Mathf.Min(nextDirectoryPing,Time.realtimeSinceStartup+3);
                if(Time.realtimeSinceStartup>=nextDirectoryPing)_ = MaintainListing(generation,ownedLobbyId,rosterCount,advertisedStage,driving);
            }
            foreach(var kv in ghosts){
                Ghost g=kv.Value;if(!g.Root)continue;
                if(Time.realtimeSinceStartup-g.LastAt>StaleSeconds||!world||!world.Sample(g.Target.x,g.Target.z,out _,out _)){g.Root.SetActive(false);continue;}
                if(!g.Root.activeSelf)continue;
                g.Blend=Mathf.Min(1,g.Blend+Time.unscaledDeltaTime/.12f);
                g.Root.transform.position=Vector3.Lerp(g.From,g.Target,g.Blend);
                g.Root.transform.rotation=Quaternion.Slerp(g.FromRotation,g.Rotation,g.Blend);
                if(gSpeed.TryGetValue(kv.Key,out float speed))
                    foreach(var t in g.Spin)t.Rotate(Vector3.right,speed/.43f*Mathf.Rad2Deg*Time.unscaledDeltaTime,Space.Self);
            }
        }
        void OnApplicationPause(bool pause){if(pause&&(phase==Phase.Ready||phase==Phase.Connecting))Fail("Room closed while app was in background. Rejoin from menu.");}
        void CloseNetwork(){
            Unlist();
            if(net){
                net.OnClientDisconnectCallback-=Disconnected;net.OnTransportFailure-=TransportFailure;
                net.ConnectionApprovalCallback=null;
                if(net.IsListening)net.Shutdown(true);
            }
            if(netObject)Destroy(netObject);
            netObject=null;net=null;transport=null;handlersReady=false;nextHello=0;
            peers.Clear();roster.Clear();rosterCount=0;
            foreach(var g in ghosts.Values)if(g.Root)Destroy(g.Root);
            ghosts.Clear();gSpeed.Clear();
        }
        void DisposeSession(){closeRequested=true;generation++;if(keyboard!=null){keyboard.active=false;keyboard=null;}CloseNetwork();driving=false;motor=null;world=null;}
        void OnDestroy(){if(instance==this)instance=null;DisposeSession();}
    }
}
