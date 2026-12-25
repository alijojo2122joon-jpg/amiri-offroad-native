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
        // Cached presentation styles and small view-only state. No generated
        // art, per-draw styles, transport changes, or extra service requests.
        GUIStyle label,heading,field,roomButton,roomSelected,driverNameLabel,roomSmall,
            eyebrow,sectionTitle,caption,compactLabel,tabButton,tabSelected,slotTitle,slotCaption,codeValue,hudTitle,hudDetail;
        int styleDensity=-1,compactPage,roomPane,publicChoiceGeneration=-1;
        bool publicHostChoice;
        Vector2 hostScroll,joinScroll,readyScroll;
        float copyFeedbackUntil,nextHudRefresh;
        string cachedHudTitle="",cachedHudDetail="",cachedHudCombined="",cachedCount="",cachedStage="";
        int cachedHudCount=-1,cachedHudCapacity=-1,cachedCountValue=-1,cachedCapacityValue=-1,cachedStageValue=-1;
        Phase cachedHudPhase=(Phase)(-1);
        static readonly string[] SizeLabels={"2","3","4"};
        static readonly string[] CompactPages={"DRIVERS","HOST","JOIN"};
        static readonly string[] SlotLabels={"HOST","FRIEND 2","FRIEND 3","FRIEND 4"};
        static readonly Color Jade=new Color(.18f,.48f,.34f,1);
        static readonly Color Amber=new Color(.66f,.40f,.13f,1);
        static readonly Color Rose=new Color(.62f,.21f,.17f,1);
        static readonly Color Slate=new Color(.40f,.46f,.42f,1);
        enum UiTone { Quiet,Good,Attention,Error,Working }
        readonly struct RoomMetrics {
            public readonly float U,Pad,Gap,Hit,Line;
            public RoomMetrics(Rect safe){
                U=Mathf.Clamp(Mathf.Min(safe.width,safe.height)/500f,.62f,2.40f);
                Pad=Mathf.Clamp(14*U,10,30);
                Gap=Mathf.Clamp(9*U,6,20);
                Hit=Mathf.Max(44,44*U);
                Line=Mathf.Max(16,18*U);
            }
        }
        string nickname="Driver",directoryStatus="Browse to see available public rooms.",ownedLobbyId="",sessionHostName="";
        readonly List<DirectoryRoom> directoryRooms=new List<DirectoryRoom>();
        bool browseEnabled,browseBusy,directoryPingBusy,autoDrive,keyboardForName;
        float nextBrowse,nextDirectoryPing;
        string lastPublished="";int directoryMisses;
        Vector2 directoryScroll;
        sealed class DirectoryRoom {public string Host,Code;public int Count,Capacity,Stage;public bool Driving;public string ViewInitial,ViewMeta,ViewCount;}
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
        static Rect Inset(Rect r,float p)=>new Rect(r.x+p,r.y+p,Mathf.Max(0,r.width-p*2),Mathf.Max(0,r.height-p*2));
        static Rect Top(Rect r,float h)=>new Rect(r.x,r.y,r.width,Mathf.Clamp(h,0,r.height));
        static Rect Bottom(Rect r,float h)=>new Rect(r.x,r.y+Mathf.Max(0,r.height-h),r.width,Mathf.Clamp(h,0,r.height));
        static Color ToneColor(UiTone tone){
            switch(tone){case UiTone.Good:return Jade;case UiTone.Attention:case UiTone.Working:return Amber;case UiTone.Error:return Rose;default:return Slate;}
        }
        UiTone CurrentTone(){
            if(phase==Phase.Connecting||browseBusy)return UiTone.Working;
            if(phase==Phase.Disconnected)return UiTone.Error;
            if(status.StartsWith("Public listing",StringComparison.Ordinal)&&string.IsNullOrEmpty(ownedLobbyId))return UiTone.Attention;
            if(status.StartsWith("Public directory unavailable",StringComparison.Ordinal)||status.StartsWith("Enter",StringComparison.Ordinal)||status.StartsWith("Room code",StringComparison.Ordinal))return UiTone.Attention;
            if(phase==Phase.Ready||browseEnabled&&directoryRooms.Count>0)return UiTone.Good;
            return UiTone.Quiet;
        }
        string VisibleStatus(){
            if(browseBusy&&phase!=Phase.Connecting)return directoryStatus;
            if(browseEnabled&&phase==Phase.Idle&&status=="Find online drivers or create a private room.")return directoryStatus;
            return status;
        }
        static void DrawAccent(Rect r,Color color,float unit){
            float edge=Mathf.Max(3,3*unit);
            HudSkin.Fill(new Rect(r.x+Mathf.Max(4,4*unit),r.y+r.height*.20f,edge,Mathf.Max(2,r.height*.60f)),color);
        }
        void DrawProgress(Rect r,RoomMetrics m){
            float height=Mathf.Max(2,3*m.U),pad=Mathf.Max(6,7*m.U);
            Rect rail=new Rect(r.x+pad,r.yMax-pad-height,Mathf.Max(1,r.width-pad*2),height);
            HudSkin.Fill(rail,new Color(.35f,.40f,.37f,.20f));
            float run=rail.width*.24f,travel=Mathf.Max(0,rail.width-run);
            float wave=Mathf.PingPong(Time.realtimeSinceStartup*.8f,1);
            HudSkin.Fill(new Rect(rail.x+travel*wave,rail.y,run,rail.height),Amber);
        }
        Rect Frame(Rect safe,RoomMetrics m,bool drivingPanel){
            float edge=Mathf.Clamp(9*m.U,5,22);
            float width=Mathf.Min(Mathf.Max(0,safe.width-edge*2),safe.height*(drivingPanel?1.45f:1.95f));
            return new Rect(safe.center.x-width*.5f,safe.y+edge,width,Mathf.Max(0,safe.height-edge*2));
        }
        void FrameParts(Rect frame,RoomMetrics m,bool shortHeader,out Rect head,out Rect body,out Rect foot){
            Rect inner=Inset(frame,m.Pad);
            float headH=Mathf.Max(shortHeader?44:58,(shortHeader?44:64)*m.U);
            float footH=Mathf.Max(48,48*m.U);
            // Cap chrome for very short safe areas so controls stay scrollable.
            headH=Mathf.Min(headH,inner.height*.24f);footH=Mathf.Min(footH,inner.height*.23f);
            head=Top(inner,headH);
            foot=Bottom(inner,footH);
            body=new Rect(inner.x,head.yMax+m.Gap,inner.width,Mathf.Max(0,foot.y-head.yMax-m.Gap*2));
        }
        bool CanSplit(Rect body,RoomMetrics m)=>body.width>=Mathf.Max(550,610*m.U)&&body.height>=Mathf.Max(258,310*m.U);
        void Header(Rect r,RoomMetrics m,bool compactTabs,bool drivingPanel){
            float leftW=compactTabs?r.width*.20f:r.width*.70f;
            if(compactTabs){
                GUI.Label(new Rect(r.x,r.y,leftW,r.height),"ONLINE",heading);
                Rect tabs=new Rect(r.x+leftW+m.Gap,r.y,r.width-leftW-m.Gap,Mathf.Min(r.height,m.Hit));
                CompactTabs(tabs,m);return;
            }
            float topLine=Mathf.Min(m.Line,r.height*.30f);
            GUI.Label(new Rect(r.x,r.y,leftW,topLine),"AMIRI OFFROAD  /  MULTIPLAYER",eyebrow);
            GUI.Label(new Rect(r.x,r.y+topLine,leftW,r.height-topLine),drivingPanel?"Online room":"Play with friends",heading);
            float chipW=Mathf.Min(r.width*.25f,Mathf.Max(104,144*m.U));
            Rect chip=new Rect(r.xMax-chipW,r.y+Mathf.Max(0,(r.height-m.Hit)*.5f),chipW,Mathf.Min(r.height,m.Hit));
            HudSkin.DrawCard(chip);DrawAccent(chip,Jade,m.U);
            GUI.Label(new Rect(chip.x+6,chip.y,chip.width-12,chip.height),"2–4 DRIVERS",slotCaption);
        }
        void CompactTabs(Rect r,RoomMetrics m){
            float width=(r.width-m.Gap*2)/3;
            bool e=GUI.enabled;
            for(int i=0;i<CompactPages.Length;i++){
                Rect t=new Rect(r.x+i*(width+m.Gap),r.y,width,r.height);
                if(GUI.Button(t,CompactPages[i],compactPage==i?tabSelected:tabButton)){
                    compactPage=i;if(i>0)roomPane=i-1;
                }
            }
            GUI.enabled=e;
        }
        bool StatusFooter(Rect r,RoomMetrics m,string backLabel,string shortDisclosure=null){
            float backW=Mathf.Min(r.width*.33f,Mathf.Max(100,154*m.U));
            Rect info=new Rect(r.x,r.y,Mathf.Max(1,r.width-backW-m.Gap),r.height);
            Rect button=new Rect(info.xMax+m.Gap,r.y,backW,r.height);
            UiTone tone=CurrentTone();
            bool disclosure=!string.IsNullOrEmpty(shortDisclosure)&&phase!=Phase.Connecting&&phase!=Phase.Ready&&(phase==Phase.Idle||publicHostChoice&&publicChoiceGeneration==generation);
            if(disclosure)tone=publicHostChoice?UiTone.Attention:UiTone.Quiet;
            HudSkin.DrawCard(info);DrawAccent(info,ToneColor(tone),m.U);
            float left=Mathf.Max(10,12*m.U),bottom=tone==UiTone.Working?Mathf.Max(7,8*m.U):3;
            GUI.Label(new Rect(info.x+left,info.y+2,Mathf.Max(1,info.width-left-5),Mathf.Max(1,info.height-bottom-2)),disclosure?shortDisclosure:VisibleStatus(),roomSmall);
            if(tone==UiTone.Working)DrawProgress(info,m);
            bool e=GUI.enabled;GUI.enabled=true;
            bool pressed=GUI.Button(button,backLabel,roomButton);
            GUI.enabled=e;return pressed;
        }
        void UpdateHudCopy(){
            if(Time.realtimeSinceStartup<nextHudRefresh&&cachedHudPhase==phase&&cachedHudCount==rosterCount&&cachedHudCapacity==capacity)return;
            nextHudRefresh=Time.realtimeSinceStartup+.25f;cachedHudPhase=phase;cachedHudCount=rosterCount;cachedHudCapacity=capacity;
            if(phase!=Phase.Ready){cachedHudTitle="OFFLINE";cachedHudDetail="Room disconnected";cachedHudCombined="OFFLINE  •  SOLO RUN";return;}
            cachedHudTitle="ONLINE  "+rosterCount+"/"+capacity;cachedHudDetail="Tap for room";
            float nearest=float.PositiveInfinity;ulong nearestId=0;
            if(motor)foreach(var kv in ghosts){var g=kv.Value;if(!g.HasSequence||Time.realtimeSinceStartup-g.LastAt>StaleSeconds)continue;float d=Vector3.Distance(motor.transform.position,g.Target);if(d<nearest){nearest=d;nearestId=kv.Key;}}
            if(!float.IsInfinity(nearest)){
                string who=!isHost&&nearestId==NetworkManager.ServerClientId&&!string.IsNullOrEmpty(sessionHostName)?sessionHostName:"Friend";
                cachedHudDetail=who+"  "+Mathf.RoundToInt(nearest)+" m";
            }
            cachedHudCombined=cachedHudTitle+"  •  "+cachedHudDetail;
        }
        public static bool DrawHud(Rect rect){
            if(!Driving)return false;var s=instance;
            RoomMetrics m=new RoomMetrics(DrivingUI.SafeRect());s.Styles(m);s.UpdateHudCopy();
            bool hit=GUI.Button(rect,GUIContent.none,s.roomButton);
            DrawAccent(rect,s.phase==Phase.Ready?Jade:Rose,m.U);
            float pad=Mathf.Max(10,12*m.U);
            Rect inner=new Rect(rect.x+pad,rect.y+1,Mathf.Max(1,rect.width-pad*1.6f),Mathf.Max(1,rect.height-2));
            if(rect.height<Mathf.Max(38,40*m.U)){
                s.hudTitle.fontSize=Mathf.Clamp(Mathf.RoundToInt(rect.height*.37f),11,24);
                GUI.Label(inner,s.cachedHudCombined,s.hudTitle);
            }else{
                s.hudTitle.fontSize=Mathf.Clamp(Mathf.RoundToInt(rect.height*.32f),12,28);
                s.hudDetail.fontSize=Mathf.Clamp(Mathf.RoundToInt(rect.height*.25f),10,22);
                GUI.Label(Top(inner,inner.height*.52f),s.cachedHudTitle,s.hudTitle);
                GUI.Label(Bottom(inner,inner.height*.48f),s.cachedHudDetail,s.hudDetail);
            }
            return hit;
        }
        public static void DrawDrivingPanel(Action resume,Action leave){
            if(!Driving){resume();return;}var s=instance;
            Rect safe=DrivingUI.SafeRect();RoomMetrics m=new RoomMetrics(safe);s.Styles(m);
            HudSkin.Fill(new Rect(0,0,Screen.width,Screen.height),new Color(.025f,.05f,.055f,.67f));
            Rect frame=s.Frame(safe,m,true);HudSkin.DrawCard(frame);
            s.FrameParts(frame,m,safe.height<440,out Rect head,out Rect body,out Rect foot);
            s.Header(head,m,false,true);
            bool continueNow=s.phase==Phase.Ready?s.ReadyBody(body,m,"CONTINUE DRIVING"):s.DisconnectedBody(body,m);
            if(continueNow){resume();return;}
            if(s.StatusFooter(foot,m,"LEAVE ONLINE"))leave();
        }
        bool DisconnectedBody(Rect area,RoomMetrics m){
            HudSkin.DrawCard(area);
            Rect box=Inset(area,m.Pad);
            Rect button=Bottom(box,m.Hit);Rect message=new Rect(box.x,box.y,box.width,Mathf.Max(0,button.y-box.y-m.Gap));
            DrawAccent(message,Rose,m.U);GUI.Label(new Rect(message.x+12,message.y,message.width-24,Mathf.Min(m.Line*1.6f,message.height)),"ROOM DISCONNECTED",sectionTitle);
            GUI.Label(new Rect(message.x+12,message.y+m.Line*1.6f,message.width-24,Mathf.Max(0,message.height-m.Line*1.6f)),"Continue this online run solo. Your saved offline journey will not be changed.",label);
            return GUI.Button(button,"CONTINUE SOLO",roomSelected);
        }
        int ReadyStage()=>Mathf.Max(0,world?world.CurrentStage:startStage);
        void RefreshReadyCopy(){
            if(cachedCountValue!=rosterCount||cachedCapacityValue!=capacity){cachedCountValue=rosterCount;cachedCapacityValue=capacity;cachedCount=rosterCount+" / "+capacity+" CONNECTED";}
            int st=ReadyStage();if(cachedStageValue!=st){cachedStageValue=st;cachedStage="STAGE  "+(st+1).ToString("00",System.Globalization.CultureInfo.InvariantCulture);}
        }
        void CopyCode(){
            GUIUtility.systemCopyBuffer=code;copyFeedbackUntil=Time.realtimeSinceStartup+1.8f;
        }
        bool ReadyBody(Rect area,RoomMetrics m,string primary){
            HudSkin.DrawCard(area);Rect box=Inset(area,m.Pad);
            RefreshReadyCopy();
            Rect button=Bottom(box,m.Hit);
            Rect view=new Rect(box.x,box.y,box.width,Mathf.Max(1,button.y-box.y-m.Gap));
            float summaryH=Mathf.Max(m.Hit,m.Line*2),codeH=Mathf.Max(m.Hit,50*m.U),slotsH=Mathf.Max(m.Hit,48*m.U);
            float total=summaryH+codeH+slotsH+m.Gap*3;
            bool need=total>view.height;
            float contentW=Mathf.Max(1,view.width-(need?18:0));
            readyScroll=GUI.BeginScrollView(view,readyScroll,new Rect(0,0,contentW,Mathf.Max(view.height,total)),false,need);
            float y=0;
            Rect summary=new Rect(0,y,contentW,summaryH);HudSkin.DrawCard(summary);
            string mode=isHost&&!string.IsNullOrEmpty(ownedLobbyId)?"PUBLIC ROOM":isHost?"PRIVATE ROOM":"JOINED ROOM";
            string detail=isHost&&!string.IsNullOrEmpty(ownedLobbyId)?"Visible in the live driver list":isHost?"Only shared invite codes can join":string.IsNullOrEmpty(sessionHostName)?"Connected to a friend":sessionHostName;
            float split=contentW*.56f;
            DrawAccent(summary,isHost&&!string.IsNullOrEmpty(ownedLobbyId)?Amber:Jade,m.U);
            GUI.Label(new Rect(12,y,Mathf.Max(1,split-16),summaryH*.50f),mode,sectionTitle);
            GUI.Label(new Rect(12,y+summaryH*.5f,Mathf.Max(1,split-16),summaryH*.50f),detail,roomSmall);
            GUI.Label(new Rect(split,y,Mathf.Max(1,contentW-split-6),summaryH*.5f),cachedCount,slotTitle);
            GUI.Label(new Rect(split,y+summaryH*.5f,Mathf.Max(1,contentW-split-6),summaryH*.5f),cachedStage,slotCaption);
            y+=summaryH+m.Gap;
            Rect codeCard=new Rect(0,y,contentW,codeH);HudSkin.DrawCard(codeCard);
            float copyW=Mathf.Min(contentW*.40f,Mathf.Max(94,154*m.U));
            Rect codeText=new Rect(m.Gap,y,Mathf.Max(1,contentW-copyW-m.Gap*3),codeH);
            GUI.Label(new Rect(codeText.x,codeText.y,codeText.width,codeH*.38f),"ROOM CODE",caption);
            GUI.Label(new Rect(codeText.x,codeText.y+codeH*.36f,codeText.width,codeH*.62f),code,codeValue);
            Rect copying=new Rect(contentW-copyW-m.Gap,y+Mathf.Max(0,(codeH-m.Hit)*.5f),copyW,Mathf.Min(m.Hit,codeH));
            if(GUI.Button(copying,Time.realtimeSinceStartup<copyFeedbackUntil?"COPIED":"COPY CODE",Time.realtimeSinceStartup<copyFeedbackUntil?roomSelected:roomButton))CopyCode();
            y+=codeH+m.Gap;
            DrawSlots(new Rect(0,y,contentW,slotsH),m);
            GUI.EndScrollView();
            return GUI.Button(button,primary,roomSelected);
        }
        void DrawSlots(Rect r,RoomMetrics m){
            float width=(r.width-m.Gap*(capacity-1))/Mathf.Max(1,capacity);
            for(int n=0;n<capacity;n++){
                bool self=n==localSlot,connected=self||roster.ContainsValue(n);
                if(!connected&&!isHost&&roster.Count==0)connected=n==0;
                Rect slot=new Rect(r.x+n*(width+m.Gap),r.y,Mathf.Max(1,width),r.height);HudSkin.DrawCard(slot);
                Color tone=connected?Jade:Slate;
                HudSkin.Fill(new Rect(slot.x+r.height*.11f,slot.yMax-Mathf.Max(4,4*m.U),Mathf.Max(1,slot.width-r.height*.22f),Mathf.Max(2,2*m.U)),tone);
                GUI.Label(new Rect(slot.x+3,slot.y+2,slot.width-6,slot.height*.53f),self?"YOU":connected?SlotLabels[n]:"OPEN",slotTitle);
                if(slot.width>=Mathf.Max(55,55*m.U))GUI.Label(new Rect(slot.x+3,slot.y+slot.height*.51f,slot.width-6,slot.height*.40f),self?"Local driver":connected?"Connected":"Available",slotCaption);
            }
        }
        // Original game list first, but small displays can dedicate the
        // whole panel to drivers, hosting, or invite-code entry.
        public void DrawRoom(Action start,Action back){
            Rect safe=DrivingUI.SafeRect();RoomMetrics m=new RoomMetrics(safe);Styles(m);
            Rect frame=Frame(safe,m,false);HudSkin.DrawCard(frame);
            bool ready=phase==Phase.Ready,busy=phase==Phase.Connecting;
            if(ready&&autoDrive){autoDrive=false;driving=true;start();return;}
            bool shortHeader=safe.height<440;
            FrameParts(frame,m,shortHeader,out Rect head,out Rect body,out Rect foot);
            if(ready){
                Header(head,m,false,false);
                if(ReadyBody(body,m,"DRIVE TOGETHER")){driving=true;start();return;}
                if(StatusFooter(foot,m,"LEAVE ROOM")){Close();back();}return;
            }
            bool split=CanSplit(body,m);
            bool embeddedTabs=!split&&safe.width>safe.height*1.25f&&shortHeader;
            Header(head,m,embeddedTabs,false);
            DirectoryRoom selected=null;bool footerPrivacy=false;
            if(split){
                float lw=(body.width-m.Gap)*.54f;
                Rect drivers=new Rect(body.x,body.y,lw,body.height);
                Rect controls=new Rect(drivers.xMax+m.Gap,body.y,Mathf.Max(1,body.width-lw-m.Gap),body.height);
                selected=DrawDirectory(drivers,m);
                footerPrivacy=DrawControls(controls,m,true);
            }else{
                if(!embeddedTabs){
                    Rect tabs=Top(body,m.Hit);
                    CompactTabs(tabs,m);
                    body=new Rect(body.x,tabs.yMax+m.Gap,body.width,Mathf.Max(1,body.yMax-tabs.yMax-m.Gap));
                }
                if(compactPage==0)selected=DrawDirectory(body,m);
                else{roomPane=compactPage-1;footerPrivacy=DrawControls(body,m,false);}
            }
            if(selected!=null){SaveNickname();_ = Connect(false,selected.Capacity,selected.Code,false,selected.Host,true);}
            if(StatusFooter(foot,m,busy?"CANCEL":"BACK",footerPrivacy?HostDisclosure():null)){Close();back();}
        }
        void PrepareDirectoryRow(DirectoryRoom driver){
            if(driver.ViewInitial!=null)return;
            driver.ViewInitial=driver.Host.Substring(0,1).ToUpperInvariant();
            driver.ViewMeta="Cruiser  •  Stage "+(driver.Stage+1).ToString("00",System.Globalization.CultureInfo.InvariantCulture);
            driver.ViewCount=driver.Count+"/"+driver.Capacity+"  "+(driver.Driving?"Driving":"In menu");
        }
        DirectoryRoom DrawDirectory(Rect area,RoomMetrics m){
            HudSkin.DrawCard(area);Rect box=Inset(area,m.Pad);
            float headerH=Mathf.Min(box.height,m.Hit);
            Rect header=Top(box,headerH);
            float refreshW=Mathf.Min(header.width*.46f,Mathf.Max(96,132*m.U));
            GUI.Label(new Rect(header.x,header.y,Mathf.Max(1,header.width-refreshW-m.Gap),header.height),"Live drivers",sectionTitle);
            bool enabled=GUI.enabled,busy=phase==Phase.Connecting||shutdownPending;
            bool canRefresh=!browseBusy&&Time.realtimeSinceStartup>=nextBrowse;
            GUI.enabled=enabled&&!busy&&canRefresh;
            if(GUI.Button(new Rect(header.xMax-refreshW,header.y,refreshW,Mathf.Max(1,header.height)),browseBusy?"SEARCHING":browseEnabled?"REFRESH":"FIND ONLINE",roomButton)){
                browseEnabled=true;_ = BrowseDirectory();
            }
            GUI.enabled=enabled;
            float lineH=Mathf.Min(m.Line,Mathf.Max(0,box.height-headerH));
            Rect desc=new Rect(box.x,header.yMax,box.width,lineH);
            GUI.Label(desc,browseBusy?"Refreshing the public directory":browseEnabled?"Updates every 8 seconds while browsing":"Find drivers who have chosen public visibility.",roomSmall);
            Rect viewport=new Rect(box.x,desc.yMax+m.Gap,box.width,Mathf.Max(1,box.yMax-desc.yMax-m.Gap));
            if(directoryRooms.Count==0){
                HudSkin.DrawCard(viewport);
                float titleH=Mathf.Min(m.Line*1.5f,viewport.height*.35f);
                bool unavailable=directoryStatus.StartsWith("Public list unavailable",StringComparison.Ordinal);
                if(unavailable)DrawAccent(viewport,Amber,m.U);
                GUI.Label(new Rect(viewport.x+6,viewport.y+5,Mathf.Max(1,viewport.width-12),titleH),browseBusy?"CONNECTING":unavailable?"DIRECTORY UNAVAILABLE":browseEnabled?"NO ACTIVE ROOMS":"PUBLIC ROOM FINDER",slotTitle);
                GUI.Label(new Rect(viewport.x+8,viewport.y+titleH+6,Mathf.Max(1,viewport.width-16),Mathf.Max(1,viewport.height-titleH-12)),directoryStatus,label);
                if(browseBusy)DrawProgress(viewport,m);
                return null;
            }
            float rowH=Mathf.Max(68,82*m.U),total=directoryRooms.Count*(rowH+m.Gap)-m.Gap;
            bool scroll=total>viewport.height;
            float rowW=Mathf.Max(1,viewport.width-(scroll?18:0));
            DirectoryRoom picked=null;
            directoryScroll=GUI.BeginScrollView(viewport,directoryScroll,new Rect(0,0,rowW,Mathf.Max(viewport.height,total)),false,scroll);
            for(int i=0;i<directoryRooms.Count;i++){
                DirectoryRoom driver=directoryRooms[i];PrepareDirectoryRow(driver);
                bool full=driver.Count>=driver.Capacity;
                Rect row=new Rect(0,i*(rowH+m.Gap),rowW-1,rowH);HudSkin.DrawCard(row);
                float icon=Mathf.Min(Mathf.Max(28,38*m.U),row.height*.62f);
                Rect avatar=new Rect(row.x+m.Gap,row.center.y-icon*.5f,icon,icon);HudSkin.DrawCard(avatar);
                GUI.Label(avatar,driver.ViewInitial,slotTitle);
                DrawAccent(row,full?Rose:driver.Driving?Jade:Amber,m.U);
                float actionW=Mathf.Min(row.width*.30f,Mathf.Max(68,88*m.U));
                Rect go=new Rect(row.xMax-actionW-m.Gap,row.center.y-m.Hit*.5f,actionW,Mathf.Min(row.height,m.Hit));
                float left=avatar.xMax+Mathf.Max(4,6*m.U),textW=Mathf.Max(1,go.x-left-4);
                float line=row.height*.28f;
                GUI.Label(new Rect(left,row.y+3,textW,line),driver.Host,driverNameLabel);
                GUI.Label(new Rect(left,row.y+line+2,textW,line),driver.ViewMeta,compactLabel);
                GUI.Label(new Rect(left,row.y+line*2+2,textW,line),driver.ViewCount,compactLabel);
                Rect meter=new Rect(left,row.yMax-Mathf.Max(4,5*m.U),textW,Mathf.Max(2,2*m.U));
                HudSkin.Meter(meter,driver.Count/(float)driver.Capacity,full?Rose:Jade);
                GUI.enabled=enabled&&!busy&&!full;
                if(GUI.Button(go,full?"FULL":"JOIN",full?roomButton:roomSelected))picked=driver;
            }
            GUI.EndScrollView();GUI.enabled=enabled;
            return picked;
        }
        string HostDisclosure()=>publicHostChoice?"PUBLIC: nickname, vehicle, stage, count and code are visible. Use a nickname, not personal info.":"PRIVATE: only people you share the code with can join.";
        bool DrawControls(Rect area,RoomMetrics m,bool showTabs){
            HudSkin.DrawCard(area);Rect box=Inset(area,m.Pad);
            bool enabled=GUI.enabled,busy=phase==Phase.Connecting||shutdownPending;
            GUI.enabled=enabled&&!busy;
            if(showTabs){
                Rect tabs=Top(box,Mathf.Min(m.Hit,box.height*.25f));float w=(tabs.width-m.Gap)*.5f;
                if(GUI.Button(new Rect(tabs.x,tabs.y,w,tabs.height),"HOST ROOM",roomPane==0?tabSelected:tabButton))roomPane=0;
                if(GUI.Button(new Rect(tabs.x+w+m.Gap,tabs.y,w,tabs.height),"JOIN CODE",roomPane==1?tabSelected:tabButton))roomPane=1;
                box=new Rect(box.x,tabs.yMax+m.Gap,box.width,Mathf.Max(1,box.yMax-tabs.yMax-m.Gap));
            }
            Rect primary=Bottom(box,Mathf.Min(m.Hit,box.height*.42f));
            // Ultra-short displays put the disclosure in the fixed footer so
            // a full touch target and the editable field can both stay visible.
            bool compactNotice=box.height<Mathf.Max(140,m.Hit*3.12f);
            float noticeH=compactNotice?0:Mathf.Min(Mathf.Max(42,46*m.U),Mathf.Max(0,(box.height-primary.height-m.Gap)*.42f));
            Rect notice=new Rect(box.x,primary.y-noticeH-m.Gap,box.width,noticeH);
            float viewEnd=compactNotice?primary.y-m.Gap:notice.y-m.Gap;
            Rect view=new Rect(box.x,box.y,box.width,Mathf.Max(1,viewEnd-box.y));
            if(roomPane==0){
                DrawHostFields(view,m);
                if(!compactNotice){
                    HudSkin.DrawCard(notice);DrawAccent(notice,publicHostChoice?Amber:Jade,m.U);
                    GUI.Label(new Rect(notice.x+10,notice.y+1,Mathf.Max(1,notice.width-16),Mathf.Max(1,notice.height-2)),HostDisclosure(),roomSmall);
                }
                if(GUI.Button(primary,publicHostChoice?"CREATE PUBLIC ROOM":"CREATE PRIVATE ROOM",roomSelected)){
                    SaveNickname();_ = Connect(true,capacity,"",publicHostChoice);
                }
            }else{
                DrawJoinField(view,m);
                if(!compactNotice){
                    HudSkin.DrawCard(notice);DrawAccent(notice,Jade,m.U);
                    GUI.Label(new Rect(notice.x+10,notice.y+1,Mathf.Max(1,notice.width-16),Mathf.Max(1,notice.height-2)),"Use the invite code your friend shared. No public listing is created.",roomSmall);
                }
                GUI.enabled=enabled&&!busy&&ValidRoomCode(joinInput);
                if(GUI.Button(primary,"JOIN WITH CODE",roomSelected)){SaveNickname();_ = Connect(false,capacity,joinInput);}
            }
            GUI.enabled=enabled;return compactNotice&&roomPane==0;
        }
        void DrawHostFields(Rect view,RoomMetrics m){
            float fieldLine=Mathf.Max(14,m.Line-m.Gap*.20f),fieldH=fieldLine+m.Hit+m.Gap*.35f;
            float candidateWidth=Mathf.Max(1,view.width-18);
            bool horizontal=view.width>=Mathf.Max(460,530*m.U)&&((candidateWidth-2*m.Gap)*.30f-m.Gap*2)/3>=m.Hit;
            bool paired=!horizontal&&candidateWidth>=5*m.Hit+5*m.Gap;
            float total=horizontal?fieldH:paired?fieldH*2:fieldH*3;
            bool scroll=total>view.height;float w=Mathf.Max(1,view.width-(scroll?18:0));
            hostScroll=GUI.BeginScrollView(view,hostScroll,new Rect(0,0,w,Mathf.Max(view.height,total)),false,scroll);
            Rect name,seats,visibility;
            if(horizontal){
                float first=(w-2*m.Gap)*.34f,next=(w-2*m.Gap)*.30f;
                name=new Rect(0,0,first,fieldH);
                seats=new Rect(name.xMax+m.Gap,0,next,fieldH);
                visibility=new Rect(seats.xMax+m.Gap,0,Mathf.Max(1,w-seats.xMax-m.Gap),fieldH);
            }else if(paired){
                name=new Rect(0,0,w,fieldH);float sw=(w-m.Gap)*.59f;
                seats=new Rect(0,fieldH,sw,fieldH);
                visibility=new Rect(sw+m.Gap,fieldH,Mathf.Max(1,w-sw-m.Gap),fieldH);
            }else{
                name=new Rect(0,0,w,fieldH);seats=new Rect(0,fieldH,w,fieldH);visibility=new Rect(0,2*fieldH,w,fieldH);
            }
            GUI.Label(Top(name,fieldLine),"DISPLAY NICKNAME",caption);
            Rect nameLine=new Rect(name.x,name.y+fieldLine,name.width,m.Hit);
#if UNITY_ANDROID && !UNITY_EDITOR
            if(GUI.Button(nameLine,string.IsNullOrWhiteSpace(nickname)?"ENTER NICKNAME":nickname,roomButton)){keyboardForName=true;keyboard=TouchScreenKeyboard.Open(nickname,TouchScreenKeyboardType.Default,false,false,false,false,"Nickname (not personal information)",16);}
#else
            string enteredName=GUI.TextField(nameLine,nickname,16,field);if(enteredName!=nickname)nickname=CleanName(enteredName,false);
#endif
            GUI.Label(Top(seats,fieldLine),"ROOM SEATS  /  INCLUDES YOU",caption);
            float seatW=(seats.width-m.Gap*2)/3;
            for(int i=0;i<SizeLabels.Length;i++){
                Rect b=new Rect(seats.x+i*(seatW+m.Gap),seats.y+fieldLine,seatW,m.Hit);
                if(GUI.Button(b,SizeLabels[i],capacity==i+2?tabSelected:tabButton))capacity=i+2;
            }
            GUI.Label(Top(visibility,fieldLine),publicHostChoice?"PUBLIC VISIBILITY":"PRIVATE VISIBILITY",caption);
            float visW=(visibility.width-m.Gap)*.5f;
            if(GUI.Button(new Rect(visibility.x,visibility.y+fieldLine,visW,m.Hit),"PRIVATE",!publicHostChoice?tabSelected:tabButton))publicHostChoice=false;
            if(GUI.Button(new Rect(visibility.x+visW+m.Gap,visibility.y+fieldLine,visW,m.Hit),"PUBLIC",publicHostChoice?tabSelected:tabButton)){publicHostChoice=true;publicChoiceGeneration=generation;}
            GUI.EndScrollView();
        }
        void DrawJoinField(Rect view,RoomMetrics m){
            float lineH=m.Line+m.Hit+m.Gap,detailH=Mathf.Max(30,m.Line*2);
            bool horizontal=view.width>=Mathf.Max(440,500*m.U);
            float total=horizontal?Mathf.Max(lineH,detailH):lineH+detailH;
            bool scroll=total>view.height;float w=Mathf.Max(1,view.width-(scroll?18:0));
            joinScroll=GUI.BeginScrollView(view,joinScroll,new Rect(0,0,w,Mathf.Max(view.height,total)),false,scroll);
            float inputW=horizontal?(w-m.Gap)*.58f:w;
            GUI.Label(new Rect(0,0,inputW,m.Line),"INVITE CODE",caption);
            Rect codeLine=new Rect(0,m.Line,inputW,m.Hit);
#if UNITY_ANDROID && !UNITY_EDITOR
            if(GUI.Button(codeLine,string.IsNullOrEmpty(joinInput)?"ENTER CODE":joinInput,roomButton)){keyboardForName=false;keyboard=TouchScreenKeyboard.Open(joinInput,TouchScreenKeyboardType.ASCIICapable,false,false,false,false,"Invite code",12);}
#else
            string enteredCode=GUI.TextField(codeLine,joinInput,12,field);if(enteredCode!=joinInput)joinInput=enteredCode.ToUpperInvariant();
#endif
            Rect help=horizontal?new Rect(inputW+m.Gap,0,Mathf.Max(1,w-inputW-m.Gap),lineH):new Rect(2,lineH,Mathf.Max(1,w-4),detailH);
            GUI.Label(help,"Use 4–12 letters or numbers. Ask the host to copy their room code.",roomSmall);
            GUI.EndScrollView();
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
        static GUIStyle TextStyle(TextAnchor align,FontStyle weight,Color color,bool wrap){
            return new GUIStyle(GUI.skin.label){alignment=align,fontStyle=weight,wordWrap=wrap,richText=false,clipping=TextClipping.Clip,normal={textColor=color}};
        }
        static GUIStyle ButtonStyle(bool selected,bool wrap){
            return new GUIStyle(HudSkin.Button(selected)){alignment=TextAnchor.MiddleCenter,fontStyle=FontStyle.Bold,wordWrap=wrap,richText=false,clipping=TextClipping.Clip};
        }
        void Styles(RoomMetrics m){
            if(heading==null){
                heading=TextStyle(TextAnchor.MiddleLeft,FontStyle.Bold,HudSkin.Text,false);
                eyebrow=TextStyle(TextAnchor.MiddleLeft,FontStyle.Bold,HudSkin.Muted,false);
                sectionTitle=TextStyle(TextAnchor.MiddleLeft,FontStyle.Bold,HudSkin.Text,false);
                caption=TextStyle(TextAnchor.MiddleLeft,FontStyle.Bold,HudSkin.Muted,false);
                label=TextStyle(TextAnchor.MiddleCenter,FontStyle.Normal,HudSkin.Text,true);
                roomSmall=TextStyle(TextAnchor.MiddleLeft,FontStyle.Normal,HudSkin.Muted,true);
                compactLabel=TextStyle(TextAnchor.MiddleLeft,FontStyle.Normal,HudSkin.Muted,false);
                driverNameLabel=TextStyle(TextAnchor.MiddleLeft,FontStyle.Bold,HudSkin.Text,false);
                slotTitle=TextStyle(TextAnchor.MiddleCenter,FontStyle.Bold,HudSkin.Text,false);
                slotCaption=TextStyle(TextAnchor.MiddleCenter,FontStyle.Normal,HudSkin.Muted,false);
                codeValue=TextStyle(TextAnchor.MiddleLeft,FontStyle.Bold,HudSkin.Text,false);
                hudTitle=TextStyle(TextAnchor.MiddleLeft,FontStyle.Bold,HudSkin.Text,false);
                hudDetail=TextStyle(TextAnchor.MiddleLeft,FontStyle.Normal,HudSkin.Muted,false);
                roomButton=ButtonStyle(false,true);roomSelected=ButtonStyle(true,true);
                tabButton=ButtonStyle(false,false);tabSelected=ButtonStyle(true,false);
                field=new GUIStyle(GUI.skin.textField){alignment=TextAnchor.MiddleCenter,fontStyle=FontStyle.Bold,richText=false,wordWrap=false,clipping=TextClipping.Clip};
                // Consistent ceramic field surfaces, but preserve Unity's
                // normal text editing, text selection and cursor behavior.
                GUIStyle ceramic=HudSkin.Button(),focus=HudSkin.Button(true);
                field.normal.background=ceramic.normal.background;field.hover.background=ceramic.hover.background;
                field.focused.background=focus.normal.background;field.active.background=focus.active.background;
                field.normal.textColor=field.hover.textColor=field.focused.textColor=field.active.textColor=HudSkin.Text;
                field.border=new RectOffset(ceramic.border.left,ceramic.border.right,ceramic.border.top,ceramic.border.bottom);
                field.padding=new RectOffset(10,10,4,4);
            }
            int density=Mathf.RoundToInt(m.U*100);
            if(styleDensity==density)return;styleDensity=density;
            heading.fontSize=Mathf.Clamp(Mathf.RoundToInt(27*m.U),18,54);
            sectionTitle.fontSize=Mathf.Clamp(Mathf.RoundToInt(20*m.U),15,39);
            roomButton.fontSize=roomSelected.fontSize=Mathf.Clamp(Mathf.RoundToInt(16*m.U),13,34);
            tabButton.fontSize=tabSelected.fontSize=Mathf.Clamp(Mathf.RoundToInt(14*m.U),12,29);
            field.fontSize=Mathf.Clamp(Mathf.RoundToInt(19*m.U),15,38);
            driverNameLabel.fontSize=slotTitle.fontSize=Mathf.Clamp(Mathf.RoundToInt(17*m.U),13,35);
            label.fontSize=roomSmall.fontSize=compactLabel.fontSize=Mathf.Clamp(Mathf.RoundToInt(13*m.U),11,27);
            eyebrow.fontSize=caption.fontSize=slotCaption.fontSize=Mathf.Clamp(Mathf.RoundToInt(12*m.U),10,25);
            codeValue.fontSize=Mathf.Clamp(Mathf.RoundToInt(25*m.U),18,46);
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
