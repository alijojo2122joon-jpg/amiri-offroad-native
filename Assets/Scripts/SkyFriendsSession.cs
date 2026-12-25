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
using UnityEngine;

namespace AmiriOffroad.Native {
    // Invite-only Internet co-drive. Relay allocates 1–3 clients; NGO provides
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
        string code="",joinInput="",status="Create a private room or enter a friend's code.";
        bool isHost,driving,handlersReady,closeRequested;
        float deadline,nextSnapshot,nextHello;
        VehicleMotor motor;
        SkyAdventureWorld world;
        uint sequence,relaySequence;
        readonly Dictionary<ulong,Peer> peers=new Dictionary<ulong,Peer>(MaxRoom);
        readonly Dictionary<ulong,int> roster=new Dictionary<ulong,int>(MaxRoom);
        readonly Dictionary<ulong,Ghost> ghosts=new Dictionary<ulong,Ghost>(MaxRoom);
        readonly List<ulong> removed=new List<ulong>(MaxRoom);
        GUIStyle label,heading,field;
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
        public static void DrawHud(Rect rect){
            if(!Driving)return;var s=instance;s.Styles(rect.height*14);
            HudSkin.DrawCard(rect);
            string msg=s.phase==Phase.Ready?$"FRIENDS  {s.rosterCount}/{s.capacity}  •  {s.code}":"ROOM DISCONNECTED • SOLO TEST";
            // Copy is a local clipboard action; no automatic posting or sharing.
            if(GUI.Button(rect,msg,HudSkin.Button())){if(s.phase==Phase.Ready)GUIUtility.systemCopyBuffer=s.code;}
        }
        public void DrawRoom(Action start,Action back){
            Rect safe=DrivingUI.SafeRect();float h=safe.height,w=safe.width,pw=Mathf.Min(w*.76f,h*1.38f),x=safe.center.x-pw*.5f,y=safe.y;
            Styles(h);
            Rect Row(float at,float height=.075f)=>new Rect(x+pw*.08f,y+h*at,pw*.84f,h*height);
            HudSkin.DrawCard(new Rect(x,y+h*.055f,pw,h*.89f));
            GUI.Label(Row(.09f,.105f),"PLAY WITH FRIENDS",heading);
            GUI.Label(Row(.197f,.08f),"Private invite room  •  2–4 players",label);
            bool ready=phase==Phase.Ready,busy=phase==Phase.Connecting;
            if(ready){
                GUI.Label(Row(.30f,.09f),isHost?$"ROOM CODE: {code}":"JOINED "+code,heading);
                if(GUI.Button(Row(.40f,.085f),"COPY ROOM CODE",HudSkin.Button()))GUIUtility.systemCopyBuffer=code;
                GUI.Label(Row(.505f,.075f),$"{rosterCount} / {capacity} connected  •  Stage {Mathf.Max(0,startStage)+1}",label);
                if(GUI.Button(Row(.60f,.11f),"DRIVE TOGETHER",HudSkin.Button(true))){
                    driving=true;start();return;
                }
            }else{
                GUI.Label(Row(.28f,.06f),"ROOM SIZE (including host)",label);
                bool e=GUI.enabled;GUI.enabled=e&&!busy;
                for(int i=2;i<=4;i++){
                    float width=pw*.25f;
                    if(GUI.Button(new Rect(x+pw*.09f+(i-2)*pw*.28f,y+h*.35f,width,h*.075f),i.ToString(),HudSkin.Button(capacity==i)))capacity=i;
                }
                if(GUI.Button(Row(.44f,.09f),"CREATE INVITE ROOM",HudSkin.Button(true)))_ = Connect(true,capacity,"");
#if UNITY_ANDROID && !UNITY_EDITOR
                if(GUI.Button(Row(.56f,.075f),string.IsNullOrEmpty(joinInput)?"ENTER FRIEND'S CODE":joinInput,HudSkin.Button())){
                    keyboard=TouchScreenKeyboard.Open(joinInput,TouchScreenKeyboardType.ASCIICapable,false,false,false,false,"Invite code",12);
                }
#else
                joinInput=GUI.TextField(Row(.56f,.075f),joinInput,12,field).ToUpperInvariant();
#endif
                if(GUI.Button(Row(.65f,.09f),"JOIN WITH CODE",HudSkin.Button()))_ = Connect(false,capacity,joinInput);
                GUI.enabled=e;
            }
            GUI.Label(Row(.75f,.075f),status,label);
            if(GUI.Button(Row(.84f,.075f),ready?"LEAVE ROOM":busy?"CANCEL / BACK":"BACK",HudSkin.Button())){Close();back();}
        }
        void Styles(float h){
            if(heading==null){
                heading=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter,fontStyle=FontStyle.Bold,wordWrap=true,normal={textColor=HudSkin.Text}};
                label=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter,wordWrap=true,normal={textColor=HudSkin.Muted}};
                field=new GUIStyle(GUI.skin.textField){alignment=TextAnchor.MiddleCenter,fontStyle=FontStyle.Bold};
            }
            heading.fontSize=Mathf.Max(15,Mathf.RoundToInt(h*.045f));label.fontSize=Mathf.Max(11,Mathf.RoundToInt(h*.027f));field.fontSize=Mathf.Max(15,Mathf.RoundToInt(h*.042f));
        }
        bool Current(int ticket)=>this&&instance==this&&ticket==generation&&!closeRequested;
        async Task Connect(bool host,int size,string digits){
            if(phase==Phase.Connecting||phase==Phase.Ready||shutdownPending)return;
            digits=(digits??"").Trim().ToUpperInvariant();
            if(!host&&(digits.Length<4||digits.Length>12)){status="Enter the room code shared by your friend.";return;}
            if(!host)foreach(char c in digits)if(c<'0'||(c>'9'&&c<'A')||c>'Z'){status="Room code must contain letters or numbers.";return;}
            // No external service calls until the player deliberately selects
            // create/join. Offline mode never initializes or signs in to UGS.
            int ticket=++generation;
            isHost=host;capacity=Mathf.Clamp(size,2,MaxRoom);phase=Phase.Connecting;
            status="Connecting securely to Unity Relay…";deadline=Time.realtimeSinceStartup+35f;
            CloseNetwork();
            try{
                // The previous NGO singleton is destroyed at the frame boundary.
                await Task.Yield();if(!Current(ticket))return;
                if(string.IsNullOrEmpty(Application.cloudProjectId))
                    throw new InvalidOperationException("Project not linked");
                await UnityServices.InitializeAsync();
                if(!Current(ticket))return;
                if(!AuthenticationService.Instance.IsSignedIn)await AuthenticationService.Instance.SignInAnonymouslyAsync();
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
                    rosterCount=1;RegisterHandlers();phase=Phase.Ready;
                    status="Room created. Share the code privately with friends.";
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
            generation++;phase=Phase.Disconnected;status=msg;code="";rosterCount=0;
            // Shutdown on next Unity update, not while NGO is dispatching a callback.
            shutdownPending=true;
        }
        bool shutdownPending;
        void Update(){
            if(shutdownPending){shutdownPending=false;CloseNetwork();}
            if(keyboard!=null){joinInput=(keyboard.text??"").Trim().ToUpperInvariant();if(joinInput.Length>12)joinInput=joinInput.Substring(0,12);if(keyboard.status!=TouchScreenKeyboard.Status.Visible)keyboard=null;}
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
