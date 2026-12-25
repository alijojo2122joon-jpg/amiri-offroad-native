using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace AmiriOffroad.Native {
    // Original HTML fauna: sheep, goat, deer, horse, camel and brown bear.
    // Its referenced CC-BY GLBs are no longer present in the source checkout.
    // These are new procedural silhouettes: no third-party animal geometry,
    // textures, audio, or animation is copied. The old herd scale, habitat
    // selection, diagonal leg gait, grazing and car-avoidance are the reference.
    // One dynamic vertex-colour mesh per streamed island, no game objects per
    // animal/limb, no physics shapes, no extra texture or flock.
    public sealed class SkyWildlife : MonoBehaviour {
        const int MaxAnimals=8,MaxVertices=6500;
        enum Species { Sheep, Goat, Deer, Doe, Horse, Camel, Bear }
        sealed class Template {
            public Vector3[] V,N,Pivots;
            public Color32[] C;
            public byte[] Bone;
            public int[] T;
            public float Length,Walk,Run,Graze;
        }
        sealed class Animal {
            public Species Kind;public Template Shape;public Vector2 Position,Home,Goal;
            public float Y,Yaw,Speed,Phase,Timer,Scale,Tone,HeadPitch;
            public Vector3 GroundUp=Vector3.up;
            public int Offset;public bool Walking,Fleeing;
            public readonly Quaternion[] Bones=new Quaternion[7];
        }
        readonly List<Animal> animals=new List<Animal>(MaxAnimals);
        static readonly Dictionary<Species,Template> prototypes=new Dictionary<Species,Template>();
        static Material wildlifeMaterial;static int wildlifeUsers;bool ownsWildlifeMaterial;
        Mesh mesh;MeshRenderer render;Vector3[] vertices,normals;SkyAdventureWorld world;
        VehicleMotor player;Transform viewer;Vector3 center;float radius,at,lastTick,nextPlayerLookup;
        uint randomState;int stage;
        float Rand(){unchecked{randomState=1664525u*randomState+1013904223u;return (randomState>>8)/16777216f;}}
        float Range(float a,float b)=>Mathf.Lerp(a,b,Rand());
        public static void Populate(Transform parent,int stage,Vector3 center,float radius,Material terrain,Func<float,float,bool> onIsland,Func<float,float,float> topHeight){
            if(!parent||!terrain||onIsland==null||topHeight==null)return;
            var world=parent.GetComponentInParent<SkyAdventureWorld>();if(!world)return;
            var go=new GameObject("Native roaming wildlife");go.transform.SetParent(parent,false);
            var w=go.AddComponent<SkyWildlife>();w.world=world;w.center=center;w.radius=radius;w.stage=stage;w.randomState=unchecked((uint)(77299+stage*9319));
            w.Spawn(onIsland,topHeight,terrain);
            if(w.animals.Count==0){go.SetActive(false);Destroy(go);}
        }
        static Species Primary(int i){
            if(SkyAdventureWorld.IsRedCanyon(i))return i%2==0?Species.Camel:Species.Goat;
            var weather=SkyAdventureWorld.WeatherForStage(i);
            if(weather==IslandEnvironment.Weather.Snow)return Species.Goat;
            if(weather==IslandEnvironment.Weather.Sand)return Species.Camel;
            if(i==0||i==2||weather==IslandEnvironment.Weather.Fog)return Species.Deer;
            return i%3==0?Species.Horse:Species.Sheep;
        }
        static Species Secondary(int i,Species primary){
            if(SkyAdventureWorld.IsRedCanyon(i)||SkyAdventureWorld.WeatherForStage(i)==IslandEnvironment.Weather.Sand)return primary==Species.Camel?Species.Goat:Species.Camel;
            if(SkyAdventureWorld.WeatherForStage(i)==IslandEnvironment.Weather.Snow||primary==Species.Deer)return Species.Bear;
            return primary==Species.Sheep?Species.Horse:Species.Sheep;
        }
        static float Slope(Species k)=>k==Species.Goat?.72f:k==Species.Camel||k==Species.Horse?.84f:.79f;
        int HerdCount(Species k)=>k==Species.Bear?1:(k==Species.Camel||k==Species.Horse)?2+(int)(Rand()*2):3+(int)(Rand()*3);
        bool RoadCenter(float z,out float x){
            float zz=z-center.z;
            // Added islands have an exact shared route specification; the
            // six authored ones use the same bend/window formula as the world.
            if(SkyStageLayout.Added(stage))x=SkyStageLayout.RoadX(stage,zz);
            else{
                float t=Mathf.Clamp01((zz+70f)/140f),win=Mathf.Sin(Mathf.PI*t);
                float bend=stage==0?13f:stage==1?63f:stage==2?21f:stage==3?-48f:stage==4?25f:34f;
                x=stage==1||stage==3?bend*win*win:bend*Mathf.Sin(t*Mathf.PI*(stage==0||stage==4?4f:stage==5?3f:2f))*win*win;
            }
            if(world.IsRoad(x,z))return true;
            x=0;int n=0;float limit=radius*.83f;
            for(float q=-limit;q<=limit;q+=2.8f)if(world.IsRoad(q,z)){x+=q;n++;}
            if(n==0)return false;x/=n;return true;
        }
        // A habitat must be on actual triangles, not on water, on a driveway,
        // at a bridge/gate, or on a near-vertical face. The radial road
        // samples leave the visible animal envelope well outside the route.
        bool Surface(Vector2 p,float clearance,float slope,out float h,bool ring){
            h=0;if(!world||Mathf.Abs(p.y-center.z)>61f||Mathf.Abs(p.x-center.x)>radius*.79f)return false;
            if(!world.Sample(p.x,p.y,out h,out Vector3 normal)||!float.IsFinite(h)||normal.y<slope||world.IsRoad(p.x,p.y))return false;
            if(world.TryWater(p.x,p.y,out _,out float depth)&&depth>.05f)return false;
            // Query existing scenic contacts only; do not add or modify physics.
            // At spawn and while roaming, prefer an open patch between trees.
            if(Physics.CheckSphere(new Vector3(p.x,h+.65f,p.y),.48f,1<<2,QueryTriggerInteraction.Ignore))return false;
            if(!ring)return true;
            for(int k=0;k<8;k++){
                float a=k*Mathf.PI*.25f;Vector2 q=p+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*clearance;
                if(world.IsRoad(q.x,q.y)||!world.Sample(q.x,q.y,out float hh,out Vector3 n)||n.y<slope-.10f||Mathf.Abs(hh-h)>clearance*.85f)return false;
                if(world.TryWater(q.x,q.y,out _,out float d)&&d>.05f)return false;
            }
            return true;
        }
        bool FindHome(Species kind,int group,Func<float,float,bool> onIsland,Func<float,float,float> topHeight,out Vector2 result){
            result=Vector2.zero;float slope=Slope(kind);
            // Route-centred search rather than random huge island placement.
            // Try the forest/shelf shoulder at multiple Z bands and either side.
            for(int attempt=0;attempt<56;attempt++){
                float z=center.z+Range(group==0?-56f:-28f,group==0?28f:55f);
                if(!RoadCenter(z,out float roadX))continue;
                float sign=(attempt+group+stage)%2==0?1:-1,x=roadX+sign*Range(10.5f,attempt<30?29f:42f);
                var p=new Vector2(x,z);if(!onIsland(x,z)||!float.IsFinite(topHeight(x,z)))continue;
                if(!Surface(p,4f,slope,out _,true))continue;
                bool separate=true;foreach(var a in animals)if(Vector2.Distance(a.Home,p)<10f){separate=false;break;}
                if(!separate)continue;result=p;return true;
            }
            return false;
        }
        bool ClearAnimal(Vector2 p,float candidateLength,Animal except=null){
            foreach(var a in animals){if(a==except)continue;float minGap=.52f*(candidateLength+a.Shape.Length)+.12f;if((a.Position-p).sqrMagnitude<minGap*minGap)return false;}
            return true;
        }
        void Spawn(Func<float,float,bool> onIsland,Func<float,float,float> topHeight,Material terrain){
            int budget=0;
            var primary=Primary(stage);var secondary=Secondary(stage,primary);
            for(int group=0;group<2;group++){
                var kind=group==0?primary:secondary;
                if(!FindHome(kind,group,onIsland,topHeight,out Vector2 home))continue;
                int count=Mathf.Min(HerdCount(kind),MaxAnimals-animals.Count);
                for(int k=0;k<count;k++){
                    Species type=kind==Species.Deer&&k%2==1?Species.Doe:kind;
                    Template t=GetTemplate(type);
                    if(budget+t.V.Length>MaxVertices)break;
                    bool found=false;Vector2 p=home;float h=0,slope=Slope(kind);
                    for(int attempt=0;attempt<16;attempt++){
                        float spin=(k+attempt*.49f)*2.399963f+Range(-.2f,.2f),spread=k==0&&attempt==0?0:Range(1.5f,5.5f);
                        p=home+new Vector2(Mathf.Cos(spin),Mathf.Sin(spin))*spread;
                        if(!Surface(p,3.2f,slope,out h,true)||!ClearAnimal(p,t.Length))continue;
                        found=true;break;
                    }
                    if(!found)continue;
                    var a=new Animal{Kind=type,Shape=t,Position=p,Home=p,Goal=p,Y=h,Yaw=Range(0,360),Phase=Range(0,6.28f),Timer=Range(1.5f,8f),Scale=Range(.87f,1.10f),Tone=Range(.91f,1.065f),Offset=budget};
                    if(world.Sample(p.x,p.y,out _,out Vector3 ground))a.GroundUp=ground;
                    animals.Add(a);budget+=t.V.Length;
                }
            }
            if(animals.Count==0)return;
            vertices=new Vector3[budget];normals=new Vector3[budget];var colors=new Color32[budget];
            var indices=new List<int>(budget*4);Bounds b=default;bool first=true;
            foreach(var a in animals){
                for(int j=0;j<a.Shape.C.Length;j++){Color32 c=a.Shape.C[j];colors[a.Offset+j]=new Color32((byte)Mathf.Clamp(c.r*a.Tone,0,255),(byte)Mathf.Clamp(c.g*a.Tone,0,255),(byte)Mathf.Clamp(c.b*a.Tone,0,255),0);}
                foreach(int n in a.Shape.T)indices.Add(n+a.Offset);
                Vector3 p=transform.InverseTransformPoint(new Vector3(a.Home.x,a.Y+1.2f,a.Home.y));
                if(first){b=new Bounds(p,Vector3.one);first=false;}else b.Encapsulate(p);
            }
            // The movement radius is strictly 5.5m from the safe home.
            b.Expand(new Vector3(17f,14f,17f));
            mesh=new Mesh{name="Batched procedural wildlife"};mesh.MarkDynamic();
            Pose();
            mesh.vertices=vertices;mesh.normals=normals;mesh.colors32=colors;mesh.SetTriangles(indices,0);mesh.bounds=b;
            gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;render=gameObject.AddComponent<MeshRenderer>();
            render.sharedMaterial=AcquireWildlifeMaterial(terrain,out ownsWildlifeMaterial);
            render.shadowCastingMode=ShadowCastingMode.Off;render.receiveShadows=false;
            lastTick=Time.time;
        }
        bool Goal(Animal a,Vector2 away,bool fleeing){
            float slope=Slope(a.Kind);
            for(int i=0;i<9;i++){
                float ang=fleeing?Mathf.Atan2(away.y,away.x)+Range(-.95f,.95f):Range(0,Mathf.PI*2);
                Vector2 p=a.Home+new Vector2(Mathf.Cos(ang),Mathf.Sin(ang))*Range(2f,5.5f);
                if((p-a.Position).sqrMagnitude<1.4f||fleeing&&Vector2.Dot(p-a.Position,away.normalized)<.25f)continue;
                if(Surface(p,3.2f,slope,out _,true)&&ClearAnimal(p,a.Shape.Length,a)){a.Goal=p;return true;}
            }
            return false;
        }
        void Tick(Animal a,float dt,Vector2 carPos,bool haveCar,float carSpeed){
            Vector2 delta=a.Position-carPos;
            bool fright=haveCar&&a.Kind!=Species.Bear&&delta.sqrMagnitude<(carSpeed>3f?26f*26f:9f*9f);
            a.Timer-=dt;
            if(fright&&(!a.Fleeing||a.Timer<=0)){
                a.Fleeing=true;a.Walking=Goal(a,delta,true);a.Timer=Range(2.1f,3.5f);
            }else if(a.Timer<=0){
                a.Fleeing=false;
                a.Walking=!a.Walking&&Goal(a,Vector2.zero,false);a.Timer=a.Walking?Range(2.5f,6f):Range(4f,9f);
            }
            float wanted=a.Walking?(a.Fleeing?a.Shape.Run:a.Shape.Walk):0f;
            a.Speed=Mathf.MoveTowards(a.Speed,wanted,dt*(a.Fleeing?4.5f:2f));
            Vector2 diff=a.Goal-a.Position;
            if(a.Speed>.03f&&diff.sqrMagnitude>.12f){
                float desired=Mathf.Atan2(diff.x,diff.y)*Mathf.Rad2Deg;
                a.Yaw=Mathf.MoveTowardsAngle(a.Yaw,desired,dt*(a.Fleeing?160f:105f));
                float h=a.Yaw*Mathf.Deg2Rad,turn=Mathf.Clamp01((Mathf.Cos(Mathf.DeltaAngle(a.Yaw,desired)*Mathf.Deg2Rad)+.20f)/1.20f);
                float step=Mathf.Min(diff.magnitude,a.Speed*dt)*turn;
                Vector2 next=a.Position+new Vector2(Mathf.Sin(h),Mathf.Cos(h))*step;
                float slope=Slope(a.Kind);
                // Check exact current surface and clearance as they move, no
                // invisible route barriers or animal colliders. Actual terrain
                // and water are authoritative even on newly streamed islands.
                if(step<.001f){a.Phase+=dt;return;}
                if((next-a.Home).sqrMagnitude<=31f&&ClearAnimal(next,a.Shape.Length,a)&&Surface(next,2.8f,slope,out float y,true)){
                    a.Position=next;a.Y=y;
                    if(world.Sample(next.x,next.y,out _,out Vector3 ground))a.GroundUp=Vector3.Slerp(a.GroundUp,ground,Mathf.Min(1,dt*5f));
                }else{a.Walking=false;a.Speed=0;a.Timer=1.5f+Rand();}
            }else if(a.Walking){a.Walking=false;a.Timer=Range(3.5f,7f);}
            a.Phase+=dt*(1.5f+a.Speed*2.2f);
            if(a.Phase>1000f)a.Phase-=Mathf.PI*2f*150f;
            float graze=a.Walking||a.Fleeing?0:a.Shape.Graze*(.87f+.13f*Mathf.Sin(a.Phase*.35f));
            a.HeadPitch=Mathf.Lerp(a.HeadPitch,graze,Mathf.Min(1,dt*3.5f));
        }
        void Pose(){
            Quaternion inverse=Quaternion.Inverse(transform.rotation);
            foreach(var a in animals){
                var t=a.Shape;
                a.Bones[0]=Quaternion.identity;
                float amp=Mathf.Min(a.Fleeing?.58f:.42f,a.Speed*(a.Fleeing?.085f:.30f))*Mathf.Rad2Deg;
                for(int k=1;k<=4;k++)a.Bones[k]=Quaternion.AngleAxis(Mathf.Sin(a.Phase+(k==1||k==4?0:Mathf.PI))*amp,Vector3.right);
                a.Bones[5]=Quaternion.AngleAxis(a.HeadPitch,Vector3.right);
                a.Bones[6]=Quaternion.AngleAxis(Mathf.Sin(a.Phase*.52f)*10f,Vector3.up);
                float bob=Mathf.Abs(Mathf.Sin(a.Phase))*Mathf.Min(1,a.Speed)*.038f*a.Scale;
                Vector3 at=transform.InverseTransformPoint(new Vector3(a.Position.x,a.Y+bob,a.Position.y));
                Vector3 lean=Vector3.RotateTowards(Vector3.up,a.GroundUp,20f*Mathf.Deg2Rad,0f);
                Quaternion yaw=inverse*Quaternion.FromToRotation(Vector3.up,lean)*Quaternion.Euler(0,a.Yaw,Mathf.Sin(a.Phase*2)*Mathf.Min(1,a.Speed)*1.2f);
                for(int j=0;j<t.V.Length;j++){
                    int k=t.Bone[j];Vector3 p=t.V[j],n=t.N[j];
                    if(k!=0){p=t.Pivots[k]+a.Bones[k]*(p-t.Pivots[k]);n=a.Bones[k]*n;}
                    vertices[a.Offset+j]=at+yaw*(p*a.Scale);normals[a.Offset+j]=yaw*n;
                }
            }
        }
        void Update(){
            if(!render||!world)return;
            float now=Time.time;if(now<at)return;
            if(!player&&now>=nextPlayerLookup){
                player=FindFirstObjectByType<VehicleMotor>();nextPlayerLookup=now+1f;
                if(player&&player.Sky!=world)player=null;
            }
            if(!viewer&&Camera.main)viewer=Camera.main.transform;
            Vector3 focus=player?player.transform.position:viewer?viewer.position:center;
            float closest=float.MaxValue;
            foreach(var a in animals){float dx=focus.x-a.Position.x,dz=focus.z-a.Position.y;closest=Mathf.Min(closest,dx*dx+dz*dz);}
            if(closest>145f*145f){render.enabled=false;lastTick=now;at=now+.40f;return;}
            render.enabled=true;
            int quality=world.VisualQuality;float interval=closest<35f*35f?(quality>=1?.05f:.0833f):closest<75f*75f?(quality>=1?.10f:.16f):.25f;
            float dt=Mathf.Clamp(now-lastTick,0,.25f);lastTick=now;at=now+interval;
            var cp=new Vector2(focus.x,focus.z);float speed=player?Mathf.Abs(player.Speed):0;
            foreach(var a in animals)Tick(a,dt,cp,player!=null,speed);
            Pose();mesh.vertices=vertices;mesh.normals=normals;
        }
        // Resources retains this shader in editor and Android builds. All
        // active islands share one material; the last streamed island releases
        // it. If the dedicated shader cannot load/compile, preserve terrain.
        static Material AcquireWildlifeMaterial(Material fallback,out bool acquired){
            acquired=false;
            if(!wildlifeMaterial){
                Shader shader=Resources.Load<Shader>("Shaders/SkyWildlife");
                if(!shader||!shader.isSupported)return fallback;
                wildlifeMaterial=new Material(shader){name="Shared diffuse wildlife fur"};
                wildlifeUsers=0;
            }
            wildlifeUsers++;acquired=true;return wildlifeMaterial;
        }
        void OnDestroy(){
            if(mesh)Destroy(mesh);
            if(!ownsWildlifeMaterial)return;
            ownsWildlifeMaterial=false;wildlifeUsers=Mathf.Max(0,wildlifeUsers-1);
            if(wildlifeUsers==0&&wildlifeMaterial){Destroy(wildlifeMaterial);wildlifeMaterial=null;}
        }
        static Color32 RGB(int r,int g,int b)=>new Color32((byte)r,(byte)g,(byte)b,0);
        static Template GetTemplate(Species s){
            if(prototypes.TryGetValue(s,out Template t))return t;
            var b=new Builder();float l,walk,run,graze;
            Color32 hoof=RGB(49,43,39),nose=RGB(43,36,32),eye=RGB(20,22,20),horn=RGB(137,120,94);
            if(s==Species.Sheep){
                l=1.30f;walk=.60f;run=4f;graze=43f;
                Color32 wool=RGB(232,227,210),light=RGB(246,242,229),skin=RGB(98,86,71);
                b.Oval(new Vector3(0,.65f,-.12f),new Vector3(.30f,.34f,.49f),wool,0,6,10);
                // Wool curls remain geometric silhouettes; no procedural noise shader.
                for(int k=0;k<8;k++){float a=k*Mathf.PI*.25f;b.Oval(new Vector3(Mathf.Sin(a)*.19f,.80f+Mathf.Cos(a)*.10f,-.12f+(k%2==0?.20f:-.20f)),new Vector3(.19f,.19f,.25f),k%3==0?light:wool,0,4,6);}
                b.Pivots[5]=new Vector3(0,.73f,.23f);
                b.Oval(new Vector3(0,.83f,.40f),new Vector3(.15f,.22f,.22f),skin,5);
                b.Oval(new Vector3(0,.78f,.59f),new Vector3(.125f,.13f,.15f),skin,5);
                b.Oval(new Vector3(0,.79f,.72f),new Vector3(.095f,.052f,.045f),nose,5,3,8);
                b.Oval(new Vector3(0,1.02f,.37f),new Vector3(.19f,.10f,.17f),light,5,4,8);
                EyesEars(b,new Vector3(0,.90f,.47f),.145f,.16f,.03f,skin,eye,5,false);
                Legs(b,.22f,.58f,.28f,-.42f,.105f,.055f,.07f,skin,hoof);
                b.Pivots[6]=new Vector3(0,.66f,-.53f);b.Oval(new Vector3(0,.59f,-.57f),new Vector3(.09f,.15f,.12f),wool,6,4,6);
            }else if(s==Species.Goat){
                l=1.35f;walk=.90f;run=6f;graze=42f;Color32 fur=RGB(161,142,117),dark=RGB(98,80,63),beard=RGB(184,167,137);
                b.Oval(new Vector3(0,.70f,-.08f),new Vector3(.24f,.28f,.48f),fur);
                b.Oval(new Vector3(0,.74f,.28f),new Vector3(.23f,.28f,.28f),fur);
                b.Pivots[5]=new Vector3(0,.74f,.33f);
                b.Tube(new Vector3(0,.75f,.31f),new Vector3(0,.99f,.48f),.17f,.12f,fur,5);
                b.Oval(new Vector3(0,1.02f,.50f),new Vector3(.145f,.17f,.18f),fur,5);
                b.Oval(new Vector3(0,.96f,.65f),new Vector3(.12f,.10f,.13f),beard,5);
                b.Oval(new Vector3(0,.97f,.77f),new Vector3(.075f,.045f,.035f),nose,5,3,8);
                b.Tube(new Vector3(0,.89f,.63f),new Vector3(0,.72f,.57f),.063f,.013f,beard,5,6);
                EyesEars(b,new Vector3(0,1.06f,.53f),.14f,.16f,.04f,fur,eye,5,false);
                foreach(float side in new[]{-1f,1f}){var a=new Vector3(side*.092f,1.15f,.46f);var q=new Vector3(side*.12f,1.32f,.37f);b.Tube(a,q,.063f,.043f,horn,5);b.Tube(q,new Vector3(side*.15f,1.44f,.19f),.043f,.008f,horn,5);}
                Legs(b,.17f,.64f,.26f,-.38f,.078f,.035f,.065f,dark,hoof);
                b.Pivots[6]=new Vector3(0,.75f,-.52f);b.Tube(b.Pivots[6],new Vector3(0,.87f,-.68f),.058f,.036f,fur,6);
            }else if(s==Species.Deer||s==Species.Doe){
                l=1.90f;walk=1.1f;run=9f;graze=60f;Color32 fur=RGB(155,111,70),pale=RGB(216,185,136),dark=RGB(94,60,40);
                b.Oval(new Vector3(0,.94f,-.12f),new Vector3(.26f,.32f,.61f),fur);
                b.Oval(new Vector3(0,1.01f,.33f),new Vector3(.25f,.32f,.33f),fur);
                b.Oval(new Vector3(0,.94f,-.58f),new Vector3(.22f,.24f,.20f),pale,0,4,8);
                b.Pivots[5]=new Vector3(0,1.03f,.36f);
                b.Tube(new Vector3(0,1.01f,.31f),new Vector3(0,1.42f,.62f),.18f,.105f,fur,5);
                b.Oval(new Vector3(0,1.28f,.57f),new Vector3(.13f,.26f,.17f),pale,5);
                b.Oval(new Vector3(0,1.48f,.72f),new Vector3(.14f,.16f,.19f),fur,5);
                b.Oval(new Vector3(0,1.42f,.91f),new Vector3(.105f,.10f,.15f),pale,5);
                b.Oval(new Vector3(0,1.43f,1.04f),new Vector3(.075f,.047f,.04f),nose,5,3,8);
                EyesEars(b,new Vector3(0,1.53f,.76f),.13f,.17f,.09f,fur,eye,5,true);
                if(s==Species.Deer)foreach(float side in new[]{-1f,1f}){
                    var a=new Vector3(side*.08f,1.62f,.67f);var q=new Vector3(side*.18f,1.82f,.58f);var z=new Vector3(side*.27f,2.04f,.46f);
                    b.Tube(a,q,.037f,.025f,horn,5);b.Tube(q,z,.025f,.009f,horn,5);
                    b.Tube(q,new Vector3(side*.24f,1.98f,.73f),.022f,.008f,horn,5);
                    b.Tube(Vector3.Lerp(q,z,.60f),new Vector3(side*.32f,2.08f,.59f),.015f,.006f,horn,5);
                }
                Legs(b,.19f,.87f,.33f,-.51f,.071f,.034f,.06f,dark,hoof);
                b.Pivots[6]=new Vector3(0,1.02f,-.70f);b.Oval(new Vector3(0,.99f,-.80f),new Vector3(.08f,.08f,.13f),pale,6,4,6);
            }else if(s==Species.Horse){
                l=2.50f;walk=1.2f;run=9f;graze=62f;Color32 coat=RGB(125,73,44),chest=RGB(151,88,51),mane=RGB(57,41,33),sock=RGB(185,160,129);
                b.Oval(new Vector3(0,1.16f,-.14f),new Vector3(.36f,.39f,.79f),coat,0,6,10);
                b.Oval(new Vector3(0,1.20f,.48f),new Vector3(.33f,.42f,.39f),chest);
                b.Oval(new Vector3(0,1.13f,-.66f),new Vector3(.37f,.36f,.39f),coat);
                b.Pivots[5]=new Vector3(0,1.25f,.48f);
                b.Tube(new Vector3(0,1.20f,.48f),new Vector3(0,1.73f,.85f),.27f,.145f,chest,5,9);
                b.Tube(new Vector3(0,1.40f,.32f),new Vector3(0,1.85f,.73f),.105f,.083f,mane,5,7);
                b.Oval(new Vector3(0,1.73f,1.00f),new Vector3(.17f,.21f,.26f),coat,5);
                b.Oval(new Vector3(0,1.58f,1.20f),new Vector3(.15f,.15f,.21f),sock,5);
                b.Oval(new Vector3(0,1.58f,1.35f),new Vector3(.13f,.069f,.063f),nose,5,4,8);
                EyesEars(b,new Vector3(0,1.80f,1.00f),.165f,.08f,.20f,coat,eye,5,true);
                Legs(b,.24f,1.08f,.50f,-.65f,.105f,.055f,.09f,coat,hoof);
                b.Pivots[6]=new Vector3(0,1.18f,-1.01f);b.Tube(b.Pivots[6],new Vector3(0,.86f,-1.15f),.10f,.085f,mane,6);b.Tube(new Vector3(0,.86f,-1.15f),new Vector3(0,.46f,-1.30f),.085f,.065f,mane,6);
            }else if(s==Species.Camel){
                l=3.20f;walk=.8f;run=5f;graze=38f;Color32 fur=RGB(194,134,75),tan=RGB(211,161,98),dark=RGB(129,83,50);
                b.Oval(new Vector3(0,1.37f,-.29f),new Vector3(.40f,.38f,.89f),fur,0,6,10);
                b.Oval(new Vector3(0,1.44f,.38f),new Vector3(.36f,.39f,.35f),fur);
                b.Oval(new Vector3(0,1.84f,-.28f),new Vector3(.34f,.58f,.51f),tan,0,6,9);
                b.Pivots[5]=new Vector3(0,1.47f,.53f);
                b.Tube(new Vector3(0,1.43f,.53f),new Vector3(0,2.04f,.82f),.23f,.14f,fur,5,9);
                b.Tube(new Vector3(0,2.04f,.82f),new Vector3(0,2.37f,1.14f),.14f,.10f,tan,5);
                b.Oval(new Vector3(0,2.38f,1.29f),new Vector3(.16f,.17f,.25f),tan,5);
                b.Oval(new Vector3(0,2.32f,1.51f),new Vector3(.15f,.12f,.20f),fur,5);
                b.Oval(new Vector3(0,2.32f,1.69f),new Vector3(.115f,.058f,.047f),dark,5,4,8);
                EyesEars(b,new Vector3(0,2.44f,1.31f),.155f,.13f,.09f,fur,eye,5,false);
                Legs(b,.25f,1.29f,.44f,-.81f,.10f,.053f,.09f,fur,dark);
                b.Pivots[6]=new Vector3(0,1.47f,-1.10f);b.Tube(b.Pivots[6],new Vector3(0,1.06f,-1.35f),.065f,.026f,dark,6);b.Oval(new Vector3(0,1.02f,-1.39f),new Vector3(.062f,.12f,.08f),dark,6,4,6);
            }else{
                l=2.10f;walk=1f;run=6f;graze=8f;Color32 fur=RGB(107,72,48),light=RGB(139,95,58),dark=RGB(73,48,36);
                b.Oval(new Vector3(0,.80f,-.18f),new Vector3(.42f,.40f,.67f),fur,0,6,10);
                b.Oval(new Vector3(0,.93f,.35f),new Vector3(.42f,.45f,.43f),fur);
                b.Oval(new Vector3(0,.76f,-.56f),new Vector3(.39f,.36f,.37f),dark);
                b.Pivots[5]=new Vector3(0,.98f,.53f);
                b.Oval(new Vector3(0,1.06f,.73f),new Vector3(.285f,.25f,.28f),light,5);
                b.Oval(new Vector3(0,.98f,.98f),new Vector3(.205f,.145f,.205f),dark,5);
                b.Oval(new Vector3(0,1.015f,1.14f),new Vector3(.105f,.072f,.053f),nose,5,4,8);
                foreach(float side in new[]{-1f,1f}){
                    b.Oval(new Vector3(side*.19f,1.29f,.67f),new Vector3(.11f,.10f,.07f),fur,5,4,8);
                    b.Oval(new Vector3(side*.20f,1.29f,.721f),new Vector3(.067f,.063f,.03f),dark,5,3,7);
                    b.Oval(new Vector3(side*.24f,1.12f,.85f),new Vector3(.044f,.034f,.039f),eye,5,3,7);
                }
                Legs(b,.27f,.68f,.40f,-.54f,.15f,.105f,.125f,dark,hoof);
                b.Pivots[6]=new Vector3(0,.85f,-.81f);b.Oval(new Vector3(0,.82f,-.89f),new Vector3(.10f,.09f,.10f),fur,6,4,6);
            }
            t=b.Finish(l,walk,run,graze);prototypes.Add(s,t);return t;
        }
        static void EyesEars(Builder b,Vector3 face,float width,float earX,float earY,Color32 fur,Color32 eye,int bone,bool upright){
            foreach(float side in new[]{-1f,1f}){
                b.Oval(face+new Vector3(side*width,0,.022f),new Vector3(.030f,.030f,.032f),eye,bone,3,7);
                b.Oval(face+new Vector3(side*(width+.008f),.010f,.031f),new Vector3(.009f,.011f,.010f),RGB(176,169,149),bone,3,5);
                Vector3 a=face+new Vector3(side*width*.80f,.075f,-.055f),z=a+new Vector3(side*earX,earY+(upright?.075f:.025f),-.035f);
                b.Tube(a,z,.066f,.017f,fur,bone,6);
            }
        }
        static void Legs(Builder b,float halfX,float hipY,float frontZ,float rearZ,float upperR,float lowerR,float hoofR,Color32 fur,Color32 hoof){
            for(int k=1;k<=4;k++){
                bool front=k<=2;float side=k%2==1?-1f:1f;float z=front?frontZ:rearZ,x=side*halfX;
                Vector3 hip=new Vector3(x,hipY,z),knee=new Vector3(x,hipY*.47f,z+(front?.045f:-.065f)),ankle=new Vector3(x,.095f,z+(front?0:-.025f));
                b.Pivots[k]=hip;b.Tube(hip,knee,upperR,upperR*.62f,fur,k,7);b.Tube(knee,ankle,upperR*.62f,lowerR,fur,k,7);
                b.Oval(new Vector3(x,.065f,ankle.z+.032f),new Vector3(hoofR,.065f,hoofR*1.20f),hoof,k,4,8);
            }
        }
        sealed class Builder {
            readonly List<Vector3> v=new List<Vector3>(),n=new List<Vector3>();
            readonly List<Color32> c=new List<Color32>();readonly List<byte> bones=new List<byte>();readonly List<int> t=new List<int>();
            public readonly Vector3[] Pivots=new Vector3[7];
            int V(Vector3 p,Vector3 normal,Color32 col,int bone,float shade=1f){
                int i=v.Count;v.Add(p);n.Add(normal.normalized);c.Add(new Color32((byte)Mathf.Clamp(col.r*shade,0,255),(byte)Mathf.Clamp(col.g*shade,0,255),(byte)Mathf.Clamp(col.b*shade,0,255),0));bones.Add((byte)bone);return i;
            }
            void Tri(int a,int b,int c0){t.Add(a);t.Add(b);t.Add(c0);}
            // Smooth low-poly ellipsoid with deliberately few rings and
            // subtle colour variation by height and side.
            public void Oval(Vector3 p,Vector3 r,Color32 col,int bone=0,int rings=5,int sides=8){
                int top=V(p+Vector3.up*r.y,Vector3.up,col,bone,1.06f);
                int start=v.Count;
                for(int j=1;j<rings;j++){
                    float polar=j*Mathf.PI/rings,sn=Mathf.Sin(polar),cy=Mathf.Cos(polar);
                    for(int k=0;k<sides;k++){
                        float a=k*2*Mathf.PI/sides+(j%2==0?Mathf.PI/sides*.35f:0),cx=Mathf.Cos(a),cz=Mathf.Sin(a);
                        Vector3 unit=new Vector3(sn*cx,cy,sn*cz),normal=new Vector3(unit.x/r.x,unit.y/r.y,unit.z/r.z);
                        float shade=.92f+.11f*cy+.025f*Mathf.Sin(k*2.31f+j*3.21f);
                        V(p+Vector3.Scale(unit,r),normal,col,bone,shade);
                    }
                }
                int bottom=V(p-Vector3.up*r.y,Vector3.down,col,bone,.81f);
                for(int k=0;k<sides;k++){
                    int m=(k+1)%sides;Tri(top,start+m,start+k);
                    for(int j=0;j<rings-2;j++){int a=start+j*sides+k,b=start+j*sides+m,z=a+sides,w=b+sides;Tri(a,b,z);Tri(b,w,z);}
                    int a0=start+(rings-2)*sides+k,b0=start+(rings-2)*sides+m;Tri(bottom,a0,b0);
                }
            }
            public void Tube(Vector3 a,Vector3 b,float r0,float r1,Color32 col,int bone=0,int sides=7){
                Vector3 axis=(b-a).normalized,u=Vector3.Cross(axis,Mathf.Abs(axis.y)>.92f?Vector3.right:Vector3.up).normalized,w=Vector3.Cross(axis,u);
                int start=v.Count;float tilt=(r0-r1)/Mathf.Max(.001f,(b-a).magnitude);
                for(int j=0;j<2;j++)for(int k=0;k<sides;k++){
                    float angle=k*2*Mathf.PI/sides;Vector3 d=u*Mathf.Cos(angle)+w*Mathf.Sin(angle);
                    V((j==0?a:b)+d*(j==0?r0:r1),d+axis*tilt,col,bone,.88f+.08f*j+.035f*d.y);
                }
                for(int k=0;k<sides;k++){int q=(k+1)%sides;Tri(start+k,start+q,start+sides+k);Tri(start+q,start+sides+q,start+sides+k);}
                int ca=V(a,-axis,col,bone,.83f),cb=V(b,axis,col,bone,1f);
                for(int k=0;k<sides;k++){int q=(k+1)%sides;Tri(ca,start+q,start+k);Tri(cb,start+sides+k,start+sides+q);}
            }
            public Template Finish(float length,float walk,float run,float graze){
                // Make winding and normals agree regardless of primitive
                // orientation. No invisible back faces when viewed from close.
                for(int k=0;k<t.Count;k+=3){
                    int a=t[k],b=t[k+1],z=t[k+2];Vector3 f=Vector3.Cross(v[b]-v[a],v[z]-v[a]);
                    if(Vector3.Dot(f,n[a]+n[b]+n[z])<0){t[k+1]=z;t[k+2]=b;}
                }
                // Match the old game's exact nominal length and ground the
                // actual model feet, like aniProto in the original HTML.
                float zMin=float.MaxValue,zMax=float.MinValue,yMin=float.MaxValue;
                foreach(var p in v){zMin=Mathf.Min(zMin,p.z);zMax=Mathf.Max(zMax,p.z);yMin=Mathf.Min(yMin,p.y);}
                float scale=length/Mathf.Max(.1f,zMax-zMin);Vector3 offset=new Vector3(0,yMin,(zMin+zMax)*.5f);
                for(int i=0;i<v.Count;i++)v[i]=(v[i]-offset)*scale;
                for(int i=1;i<Pivots.Length;i++)Pivots[i]=(Pivots[i]-offset)*scale;
                return new Template{V=v.ToArray(),N=n.ToArray(),C=c.ToArray(),Bone=bones.ToArray(),T=t.ToArray(),Pivots=Pivots,Length=length,Walk=walk,Run=run,Graze=graze};
            }
        }
    }
}
