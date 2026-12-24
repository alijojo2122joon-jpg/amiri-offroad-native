using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace AmiriOffroad.Native {
    // Separate floating-world campaign. All driving height samples are taken
    // from the exact triangles visible on the island tops and bridge decks.
    // The hanging cliffs, vegetation and cloud ocean never act as solid ground.
    public sealed class SkyAdventureWorld : MonoBehaviour {
        const int Count=3;
        const float Grid=2.5f,Gate=84f;
        static readonly float[] Y={180f,196f,212f};
        static readonly float[] RX={88f,98f,104f},RZ={94f,96f,92f};
        static readonly float[] RoadWidth={3.8f,3.3f,2.85f};
        static readonly float[] RoadBend={13f,63f,21f},RoadHump={3f,5.5f,8f};
        static readonly string[] AppearanceKeys={"_PhotoQuality","_Wet","_SnowAmount"};
        readonly Island[] islands=new Island[Count];
        readonly Bridge[] bridges=new Bridge[Count-1];
        Material terrainSource,roadSource,landMaterial,deckMaterial;
        bool initialized;
        int bridgePhase,checkpointPhase;
        public int StageCount=>Count;
        // Zero-based index. UI may show CurrentStage+1.
        public int CurrentStage{get;private set;}
        public bool Completed{get;private set;}
        public Vector3 Spawn {
            get {
                float z=CenterZ(CurrentStage)-64f;
                return Point(CurrentStage,z);
            }
        }
        public Vector3 Forward {
            get {
                float z=CenterZ(CurrentStage)-64f;
                return (Point(CurrentStage,z+1)-Point(CurrentStage,z-1)).normalized;
            }
        }
        public Vector3 Exit {
            get {
                if(checkpointPhase<2)return Point(CurrentStage,CheckpointZ(CurrentStage,checkpointPhase));
                if(CurrentStage<Count-1)return Point(CurrentStage+1,CenterZ(CurrentStage+1)-Gate+7f);
                return Point(CurrentStage,CenterZ(CurrentStage)+68f);
            }
        }
        static float CenterZ(int i)=>i*300f;
        static float CheckpointZ(int i,int gate)=>CenterZ(i)+(i==1?(gate==0?-12f:24f):(gate==0?-28f:28f));
        static Vector3 Center(int i)=>new Vector3(0,Y[i],CenterZ(i));
        static float S(float a,float b,float x){float t=Mathf.Clamp01((x-a)/(b-a));return t*t*(3-2*t);}
        static float RoadX(int i,float z){
            float d=z-CenterZ(i);
            if(Mathf.Abs(d)>=70f)return 0;
            float t=(d+70f)/140f,window=Mathf.Sin(Mathf.PI*t);
            if(i==1)return RoadBend[i]*window*window;
            return RoadBend[i]*Mathf.Sin(t*Mathf.PI*(i==0?4f:2f))*window*window;
        }
        static float RoadY(int i,float z){
            // Destination cap overlaps the incoming deck. Blend its south gate
            // to the same ramp rather than introduce a step at the cap's first triangle.
            if(i>0&&z<CenterZ(i)-Gate){
                float rampT=Mathf.Clamp01((z-(CenterZ(i-1)+Gate))/(300f-2f*Gate));
                float si=Mathf.Sin(Mathf.PI*rampT);
                return Mathf.Lerp(Y[i-1],Y[i],rampT)+1.4f*si*si;
            }
            if(i==2)return Y[i]+18f*S(-25f,40f,z-CenterZ(i));
            float u=Mathf.Clamp01((z-CenterZ(i)+70f)/140f);
            float hump=Mathf.Sin(u*Mathf.PI);
            return Y[i]+RoadHump[i]*hump*hump;
        }
        static float RadiusFactor(int i,float x,float z){
            float zz=z-CenterZ(i),nx=x/RX[i],nz=zz/RZ[i];
            float angle=Mathf.Atan2(nz,nx),r=Mathf.Sqrt(nx*nx+nz*nz);
            float edge=1f+.055f*Mathf.Sin(angle*3f+i*.91f)+.035f*Mathf.Cos(angle*7f+i*.8f);
            // A genuine cliff shelf on the second island: pinch its east rim
            // so the curved route runs close to the visible abyss.
            if(i==1&&x>0)edge*=1-.22f*S(.35f,.97f,Mathf.Cos(angle));
            // Gate regions keep a clean full-width platform extending past the bridge.
            if(Mathf.Abs(x)<14f&&Mathf.Abs(zz)>72f)edge=Mathf.Max(edge,1.005f);
            return r/edge;
        }
        static float TopHeight(int i,float x,float z){
            float zz=z-CenterZ(i),phase=i*1.35f;
            float wave=4.8f*Mathf.Sin(x*.060f+phase)*Mathf.Cos(zz*.056f-.5f*phase)
                      +2.6f*Mathf.Sin(x*.135f+zz*.112f+phase);
            float hillA=Mathf.Exp(-((x+RX[i]*.54f)*(x+RX[i]*.54f)/760f+(zz-12f)*(zz-12f)/2600f));
            float hillB=Mathf.Exp(-((x-RX[i]*.55f)*(x-RX[i]*.55f)/650f+(zz+22f)*(zz+22f)/1800f));
            float scenic=Y[i]+wave+hillA*(12f+4f*i)+hillB*(9f+3f*i)-4.5f*S(.76f,1f,RadiusFactor(i,x,z));
            // An unbroken narrow graded road through sculpted high/low surroundings.
            float side=S(RoadWidth[i]+2.9f,RoadWidth[i]+17f,Mathf.Abs(x-RoadX(i,z)));
            return Mathf.Lerp(RoadY(i,z),scenic,side);
        }
        public void Init(Material terrain,Material road){
            if(initialized)return;
            terrainSource=terrain;roadSource=road;
            if(terrain)landMaterial=new Material(terrain);
            else if(road)landMaterial=new Material(road);
            if(terrain)deckMaterial=new Material(terrain);
            else if(road)deckMaterial=new Material(road);
            initialized=true;
            ResetStage(0);
        }
        Vector3 Point(int i,float z){
            float x=RoadX(i,z),height=RoadY(i,z);
            if(islands[i]!=null&&islands[i].Sample(x,z,out float h,out _))height=h;
            return new Vector3(x,height,z);
        }
        public bool Sample(float x,float z,out float height,out Vector3 normal){
            height=0;normal=Vector3.up;bool found=false;
            for(int i=0;i<Count;i++){
                Island a=islands[i];
                if(a!=null&&a.Sample(x,z,out float h,out Vector3 n)&&(!found||h>height)){
                    found=true;height=h;normal=n;
                }
            }
            for(int i=0;i<Count-1;i++){
                Bridge b=bridges[i];
                if(b!=null&&b.Sample(x,z,out float h,out Vector3 n)&&(!found||h>height)){
                    found=true;height=h;normal=n;
                }
            }
            return found;
        }
        public bool IsRoad(float x,float z){
            for(int i=0;i<Count-1;i++)if(bridges[i]!=null&&bridges[i].Sample(x,z,out _,out _))return true;
            for(int i=0;i<Count;i++)
                if(islands[i]!=null&&islands[i].Sample(x,z,out _,out _)&&Mathf.Abs(x-RoadX(i,z))<=RoadWidth[i]+.7f)return true;
            return false;
        }
        // Keep only current and one destination island and a single connector.
        // On normal progression, the following world is prepared on approach.
        public void ResetStage(int index){
            if(!initialized)return;
            CurrentStage=Mathf.Clamp(index,0,Count-1);bridgePhase=0;checkpointPhase=0;Completed=false;
            EnsureIsland(CurrentStage);
            // Reset begins with exactly one playable island. Destination/deck
            // appear only after entering the second half of the current island.
            RetireUnused(false);
        }
        void RetireUnused(bool keepNext=true){
            for(int i=0;i<Count;i++)
                if(islands[i]!=null&&i!=CurrentStage&&(!keepNext||i!=CurrentStage+1)){islands[i].Dispose();islands[i]=null;}
            for(int i=0;i<Count-1;i++)
                if(bridges[i]!=null&&(!keepNext||i!=CurrentStage)){bridges[i].Dispose();bridges[i]=null;}
        }
        public void Tick(Vector3 player){
            if(!initialized)return;
            SyncAppearance();
            if(Completed)return;
            if(checkpointPhase<2){
                Vector3 cp=Point(CurrentStage,CheckpointZ(CurrentStage,checkpointPhase));
                if(Mathf.Abs(player.z-cp.z)<6.5f&&Mathf.Abs(player.x-cp.x)<RoadWidth[CurrentStage]+1.25f
                    &&islands[CurrentStage].Sample(player.x,player.z,out float ch,out _)&&Mathf.Abs(player.y-ch)<6f)checkpointPhase++;
            }
            if(CurrentStage==Count-1){
                if(checkpointPhase<2)return;
                Vector3 goal=Exit;
                if(Mathf.Abs(player.z-goal.z)<7f&&Mathf.Abs(player.x-goal.x)<RoadWidth[CurrentStage]+1.5f
                    &&islands[CurrentStage].Sample(player.x,player.z,out float h,out _)&&Mathf.Abs(player.y-h)<6f)Completed=true;
                return;
            }
            int i=CurrentStage;
            if(player.z>CenterZ(i)){EnsureBridge(i);EnsureIsland(i+1);}
            Bridge b=bridges[i];
            if(b==null||checkpointPhase<2)return;
            float mid=(b.Start+b.End)*.5f;
            bool onDeck=b.Sample(player.x,player.z,out float dh,out _)&&Mathf.Abs(player.y-dh)<7f;
            if(player.z<b.Start-5f)bridgePhase=0;
            if(onDeck){
                // Need to traverse the whole bridge at consecutive gate regions:
                // teleporting to a new island or falling beneath the deck cannot advance.
                if(bridgePhase==0&&player.z<b.Start+18f)bridgePhase=1;
                if(bridgePhase==1&&player.z>=mid-7f&&player.z<=mid+12f)bridgePhase=2;
                if(bridgePhase==2&&player.z>=b.End-14f)bridgePhase=3;
            }
            if(bridgePhase==3&&player.z>=b.End+4f&&player.z<=b.End+24f
                &&Mathf.Abs(player.x-RoadX(i+1,player.z))<RoadWidth[i+1]+1.6f
                &&islands[i+1]!=null&&islands[i+1].Sample(player.x,player.z,out float ah,out _)
                &&Mathf.Abs(player.y-ah)<7f){
                CurrentStage=i+1;bridgePhase=0;checkpointPhase=0;RetireUnused();
            }
        }
        void SyncAppearance(){
            if(!terrainSource||!landMaterial)return;
            foreach(string k in AppearanceKeys){
                if(terrainSource.HasProperty(k)){
                    float value=terrainSource.GetFloat(k);
                    if(landMaterial.HasProperty(k))landMaterial.SetFloat(k,value);
                    if(deckMaterial&&deckMaterial.HasProperty(k))deckMaterial.SetFloat(k,value);
                }
            }
        }
        sealed class Island {
            public int Index,NX,NZ;
            public float MinX,MinZ;
            public float[] H;
            public bool[] V;
            public GameObject Root;
            public Texture2D Mask;
            public readonly List<Mesh> Meshes=new List<Mesh>();
            public bool Sample(float x,float z,out float height,out Vector3 normal){
                height=0;normal=Vector3.up;
                float fx=(x-MinX)/Grid,fz=(z-MinZ)/Grid;
                if(fx<0||fz<0||fx>NX-1||fz>NZ-1)return false;
                int ix=Mathf.Min(NX-2,Mathf.FloorToInt(fx)),iz=Mathf.Min(NZ-2,Mathf.FloorToInt(fz));
                float u=fx-ix,v=fz-iz;int a=iz*NX+ix,b=a+NX,c=a+1,d=b+1;
                if(u+v<=1f){
                    if(!V[a]||!V[b]||!V[c])return false;
                    height=H[a]+(H[c]-H[a])*u+(H[b]-H[a])*v;
                    normal=new Vector3(-(H[c]-H[a])/Grid,1,-(H[b]-H[a])/Grid).normalized;
                }else{
                    if(!V[c]||!V[b]||!V[d])return false;
                    height=H[d]+(H[b]-H[d])*(1-u)+(H[c]-H[d])*(1-v);
                    normal=new Vector3(-(H[d]-H[b])/Grid,1,-(H[d]-H[c])/Grid).normalized;
                }
                return true;
            }
            public void Dispose(){
                if(Root){Root.SetActive(false);UnityEngine.Object.Destroy(Root);}
                foreach(Mesh m in Meshes)if(m)UnityEngine.Object.Destroy(m);
                if(Mask)UnityEngine.Object.Destroy(Mask);
            }
        }
        sealed class Bridge {
            public int Index;
            public float Start,End,Step,HalfWidth;
            public float[] X,H;
            public GameObject Root;
            public readonly List<Mesh> Meshes=new List<Mesh>();
            public bool Sample(float x,float z,out float height,out Vector3 normal){
                height=0;normal=Vector3.up;
                if(z<Start||z>End)return false;
                float f=(z-Start)/Step;int j=Mathf.Min(H.Length-2,Mathf.FloorToInt(f));float u=Mathf.Clamp01(f-j);
                float center=Mathf.Lerp(X[j],X[j+1],u);
                if(Mathf.Abs(x-center)>HalfWidth)return false;
                height=Mathf.Lerp(H[j],H[j+1],u);normal=new Vector3(0,1,-(H[j+1]-H[j])/Step).normalized;
                return true;
            }
            public void Dispose(){
                if(Root){Root.SetActive(false);UnityEngine.Object.Destroy(Root);}
                foreach(Mesh m in Meshes)if(m)UnityEngine.Object.Destroy(m);
            }
        }
        static uint RandNext(ref uint s){unchecked{s=s*1664525u+1013904223u;return s;}}
        static float Rand(ref uint s)=>RandNext(ref s)/4294967296f;
        static MeshRenderer MakeMesh(Transform parent,string label,Material mat,List<Vector3> pos,List<int> indices,List<Color> colors,List<Vector2> uv,List<Mesh> owned,List<Vector3> normals=null){
            var go=new GameObject(label);go.transform.SetParent(parent,false);
            var mesh=new Mesh{name=label};
            if(pos.Count>65535)mesh.indexFormat=IndexFormat.UInt32;
            mesh.SetVertices(pos);mesh.SetTriangles(indices,0);
            if(colors!=null&&colors.Count==pos.Count)mesh.SetColors(colors);
            if(uv!=null&&uv.Count==pos.Count)mesh.SetUVs(0,uv);
            if(normals!=null&&normals.Count==pos.Count)mesh.SetNormals(normals);else mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=go.AddComponent<MeshRenderer>();renderer.sharedMaterial=mat;
            renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
            owned.Add(mesh);
            return renderer;
        }
        struct BoundaryEdge {public int A,B,Count;}
        static void UseEdge(Dictionary<ulong,BoundaryEdge> data,int a,int b){
            uint lo=(uint)Mathf.Min(a,b),hi=(uint)Mathf.Max(a,b);
            ulong key=((ulong)lo<<32)|hi;
            if(data.TryGetValue(key,out var e)){e.Count++;data[key]=e;}
            else data.Add(key,new BoundaryEdge{A=a,B=b,Count=1});
        }
        static void AddTri(List<int> t,Dictionary<ulong,BoundaryEdge> edge,int a,int b,int c){
            t.Add(a);t.Add(b);t.Add(c);UseEdge(edge,a,b);UseEdge(edge,b,c);UseEdge(edge,c,a);
        }
        void EnsureIsland(int i){
            if(i<0||i>=Count||islands[i]!=null)return;
            Island a=new Island();a.Index=i;
            var root=new GameObject("Sky island "+(i+1));root.transform.SetParent(transform,false);a.Root=root;
            float ex=Mathf.Ceil(RX[i]*1.12f/Grid)*Grid,ez=Mathf.Ceil(RZ[i]*1.12f/Grid)*Grid;
            a.MinX=-ex;a.MinZ=CenterZ(i)-ez;a.NX=Mathf.RoundToInt(ex*2/Grid)+1;a.NZ=Mathf.RoundToInt(ez*2/Grid)+1;
            int vertices=a.NX*a.NZ;a.H=new float[vertices];a.V=new bool[vertices];islands[i]=a;
            var p=new List<Vector3>(vertices);var col=new List<Color>(vertices);var uv=new List<Vector2>(vertices);var t=new List<int>();
            var boundary=new Dictionary<ulong,BoundaryEdge>();
            for(int j=0;j<a.NZ;j++)for(int k=0;k<a.NX;k++){
                float x=a.MinX+k*Grid,z=a.MinZ+j*Grid,h=TopHeight(i,x,z),r=RadiusFactor(i,x,z);
                int ix=j*a.NX+k;a.H[ix]=h;a.V[ix]=r<=1;
                p.Add(new Vector3(x,h,z));uv.Add(new Vector2(k/(a.NX-1f),j/(a.NZ-1f)));
                float patch=.5f+.5f*Mathf.Sin(x*.11f+z*.073f+i);
                Color lush=Color.Lerp(new Color(.115f,.245f,.085f,1),new Color(.31f,.50f,.18f,1),patch);
                Color stone=new Color(.40f,.38f,.30f,1);float rock=S(.88f,1f,r)*.42f;
                if(i==2)rock=Mathf.Max(rock,S(Y[i]+5f,Y[i]+19f,h)*.70f);
                col.Add(Color.Lerp(lush,stone,rock));
            }
            for(int j=0;j<a.NZ-1;j++)for(int k=0;k<a.NX-1;k++){
                int m=j*a.NX+k,b=m+a.NX,c=m+1,d=b+1;
                if(a.V[m]&&a.V[b]&&a.V[c])AddTri(t,boundary,m,b,c);
                if(a.V[c]&&a.V[b]&&a.V[d])AddTri(t,boundary,c,b,d);
            }
            var rend=MakeMesh(root.transform,"Grassy sculpted canopy cap",landMaterial,p,t,col,uv,a.Meshes);
            // Same terrain triangles carry the dirt path; no raised ribbon to clip wheels.
            const int M=194;
            a.Mask=new Texture2D(M,M,TextureFormat.RGBA32,false,true){name="Sky trail mask "+i,wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};
            var px=new Color32[M*M];
            for(int j=0;j<M;j++)for(int k=0;k<M;k++){
                float u=(k+.5f-1f)/192f,vv=(j+.5f-1f)/192f;
                float x=a.MinX+(a.NX-1)*Grid*u,z=a.MinZ+(a.NZ-1)*Grid*vv;
                byte m=(byte)Mathf.RoundToInt(255*(1-S(RoadWidth[i]-.4f,RoadWidth[i]+1.3f,Mathf.Abs(x-RoadX(i,z)))));
                px[j*M+k]=new Color32(m,m,m,255);
            }
            a.Mask.SetPixels32(px);a.Mask.Apply(false,true);
            var block=new MaterialPropertyBlock();block.SetTexture("_RoadMask",a.Mask);rend.SetPropertyBlock(block);
            CreateCliff(a,p,boundary);
            CreateForest(a);
            CreateCheckpoints(a);
            SkyIslandDecor.Populate(root.transform,i,Center(i),RX[i],
                landMaterial,(x,z)=>a.Sample(x,z,out _,out _),
                (x,z)=>a.Sample(x,z,out float h,out _)?h:float.NaN);
        }
        static Vector3 CliffPoint(int i,Vector3 top,float t){
            Vector3 center=Center(i);
            float x=top.x-center.x,z=top.z-center.z;
            float a=Mathf.Atan2(z,x);
            float factor=Mathf.Pow(1-t,1.22f)*(1+.045f*Mathf.Sin(a*5+i)*Mathf.Sin(t*Mathf.PI));
            float baseTip=Y[i]-96f-2f*i;
            float yy=Mathf.Lerp(top.y,baseTip,t)+5.2f*Mathf.Sin(a*7+i*.4f)*Mathf.Sin(t*Mathf.PI);
            return new Vector3(center.x+x*factor,yy,center.z+z*factor);
        }
        void CreateCliff(Island a,List<Vector3> top,Dictionary<ulong,BoundaryEdge> edges){
            var p=new List<Vector3>();var t=new List<int>();var c=new List<Color>();
            float[] levels={0,.18f,.39f,.66f,.88f,1};
            foreach(var pair in edges){
                BoundaryEdge e=pair.Value;if(e.Count!=1)continue;
                for(int j=0;j<levels.Length-1;j++){
                    int k=p.Count;float u=levels[j],v=levels[j+1];
                    p.Add(CliffPoint(a.Index,top[e.A],u));p.Add(CliffPoint(a.Index,top[e.B],u));
                    p.Add(CliffPoint(a.Index,top[e.A],v));p.Add(CliffPoint(a.Index,top[e.B],v));
                    Color moss=new Color(.21f,.31f,.13f,1),rock=new Color(.32f,.31f,.29f,1),dark=new Color(.18f,.20f,.22f,1);
                    Color color=Color.Lerp(Color.Lerp(moss,rock,S(0,.35f,u)),dark,S(.48f,1,u));
                    Color color2=Color.Lerp(Color.Lerp(moss,rock,S(0,.35f,v)),dark,S(.48f,1,v));
                    c.Add(color);c.Add(color);c.Add(color2);c.Add(color2);
                    // Opposite winding to the cap boundary: outside-facing rock.
                    t.Add(k);t.Add(k+2);t.Add(k+1);
                    if(v<.999f){t.Add(k+1);t.Add(k+2);t.Add(k+3);}
                }
            }
            if(p.Count>0)MakeMesh(a.Root.transform,"Hanging rock taper",landMaterial,p,t,c,null,a.Meshes);
        }
        void CreateForest(Island a){
            Material woodland=Resources.Load<Material>("Materials/OriginalWoodland");
            if(!woodland)return;
            var cards=new WoodlandCards();uint seed=unchecked((uint)(44291+a.Index*731));
            int trees=0,under=0;
            float cz=CenterZ(a.Index);
            // Deterministic grouped native branches and fern cards, no extra textures
            // and no per-tree GameObjects. The route and bridge entrances remain open.
            for(float zz=cz-84;zz<=cz+84;zz+=12.5f)
            for(float xx=-RX[a.Index];xx<=RX[a.Index];xx+=12.5f){
                if(trees>=(a.Index==0?90:a.Index==1?66:48))break;
                float x=xx+(Rand(ref seed)-.5f)*5f,z=zz+(Rand(ref seed)-.5f)*5f;
                float r=RadiusFactor(a.Index,x,z),dx=Mathf.Abs(x-RoadX(a.Index,z));
                if(r>.93f||dx<RoadWidth[a.Index]+5.6f||Mathf.Abs(z-cz)>76f&&Mathf.Abs(x)<20f)continue;
                if(!a.Sample(x,z,out float h,out Vector3 n)||n.y<.69f)continue;
                if(Rand(ref seed)<.10f+S(.75f,.93f,r)*.5f)continue;
                float s=Mathf.Lerp(1.55f,2.65f,Rand(ref seed)),yaw=Rand(ref seed)*Mathf.PI*2f,tint=Rand(ref seed);
                int species=dx<16f?7:Rand(ref seed)<.72f?6:1;
                if(species==7){
                    if(h-.16f+3.8f*s<RoadY(a.Index,z)+5.8f)continue;
                    yaw=Mathf.Atan2(0,RoadX(a.Index,z)-x);
                }
                cards.Add(new Vector3(x,h-.16f,z),species,s,yaw,tint);trees++;
                if(under<45&&Rand(ref seed)<.68f){
                    float fx=x+Mathf.Cos(yaw)*2.8f,fz=z+Mathf.Sin(yaw)*2.8f;
                    if(Mathf.Abs(fx-RoadX(a.Index,fz))>RoadWidth[a.Index]+2.8f&&a.Sample(fx,fz,out float fh,out _)){
                        cards.AddUnderstory(new Vector3(fx,fh-.02f,fz),yaw,tint,.95f);under++;
                    }
                }
            }
            if(cards.Vertices.Count>0)MakeMesh(a.Root.transform,"Lush floating canopy and ferns",woodland,
                cards.Vertices,cards.Indices,cards.Colors,cards.UV,a.Meshes,cards.Normals);
        }
        void CreateCheckpoints(Island a){
            var p=new List<Vector3>();var t=new List<int>();var c=new List<Color>();
            for(int gate=0;gate<2;gate++){
                float z=CheckpointZ(a.Index,gate),x=RoadX(a.Index,z);
                for(int side=-1;side<=1;side+=2){
                    float px=x+side*(RoadWidth[a.Index]+.9f);
                    if(!a.Sample(px,z,out float h,out _))continue;
                    float h0=h-.04f,h1=h+3.4f,half=.13f;
                    int k=p.Count;
                    p.Add(new Vector3(px-half,h0,z-half));p.Add(new Vector3(px+half,h0,z-half));p.Add(new Vector3(px+half,h0,z+half));p.Add(new Vector3(px-half,h0,z+half));
                    p.Add(new Vector3(px-half,h1,z-half));p.Add(new Vector3(px+half,h1,z-half));p.Add(new Vector3(px+half,h1,z+half));p.Add(new Vector3(px-half,h1,z+half));
                    Color marker=new Color(.35f,.22f,.13f,0);for(int m=0;m<8;m++)c.Add(marker);
                    t.AddRange(new[]{k,k+4,k+1,k+1,k+4,k+5,k+1,k+5,k+2,k+2,k+5,k+6,k+2,k+6,k+3,k+3,k+6,k+7,k+3,k+7,k,k,k+7,k+4,k+4,k+7,k+5,k+5,k+7,k+6});
                    // Brass/cyan pennants flank the gate, never spanning the road.
                    int f=p.Count;float endX=px+side*.92f;
                    p.Add(new Vector3(px,h1-.12f,z));p.Add(new Vector3(endX,h1-.62f,z));p.Add(new Vector3(px,h1-1.10f,z));
                    p.Add(new Vector3(px,h1-.12f,z-.035f));p.Add(new Vector3(endX,h1-.62f,z-.035f));p.Add(new Vector3(px,h1-1.10f,z-.035f));
                    Color flag=gate==0?new Color(.98f,.73f,.16f,0):new Color(.22f,.76f,.76f,0);
                    for(int m=0;m<6;m++)c.Add(flag);
                    t.AddRange(new[]{f,f+1,f+2,f+3,f+5,f+4});
                }
            }
            if(p.Count>0)MakeMesh(a.Root.transform,"Sequential trail gate flags",deckMaterial,p,t,c,null,a.Meshes);
        }
        void EnsureBridge(int i){
            if(i<0||i>=Count-1||bridges[i]!=null)return;
            Bridge b=new Bridge();b.Index=i;b.Start=CenterZ(i)+Gate;b.End=CenterZ(i+1)-Gate;
            b.HalfWidth=i==0?2.75f:2.45f;
            int rows=Mathf.CeilToInt((b.End-b.Start)/1.8f)+1;b.Step=(b.End-b.Start)/(rows-1);
            b.X=new float[rows];b.H=new float[rows];
            b.Root=new GameObject("Driveable suspended bridge "+(i+1));b.Root.transform.SetParent(transform,false);bridges[i]=b;
            for(int j=0;j<rows;j++){
                float u=j/(rows-1f),sin=Mathf.Sin(Mathf.PI*u);
                b.X[j]=(i==0?1.9f:-2.3f)*sin*sin;
                b.H[j]=Mathf.Lerp(Y[i],Y[i+1],u)+1.4f*sin*sin;
            }
            var p=new List<Vector3>();var t=new List<int>();var c=new List<Color>();
            for(int j=0;j<rows-1;j++){
                int k=p.Count;float z0=b.Start+j*b.Step,z1=b.Start+(j+1)*b.Step,x0=b.X[j],x1=b.X[j+1],h0=b.H[j],h1=b.H[j+1],w=b.HalfWidth;
                p.Add(new Vector3(x0-w,h0,z0));p.Add(new Vector3(x0+w,h0,z0));
                p.Add(new Vector3(x1-w,h1,z1));p.Add(new Vector3(x1+w,h1,z1));
                float tone=j%3==0?.91f:j%3==1?1:.96f;
                Color deck=new Color(.52f*tone,.36f*tone,.23f*tone,0);
                c.Add(deck);c.Add(deck);c.Add(deck);c.Add(deck);
                t.AddRange(new[]{k,k+2,k+1,k+1,k+2,k+3});
                // Thin hanging deck body and cable supports, not invisible ground.
                for(int side=-1;side<=1;side+=2){
                    int q=p.Count;float s=side*w;
                    p.Add(new Vector3(x0+s,h0,z0));p.Add(new Vector3(x1+s,h1,z1));
                    p.Add(new Vector3(x0+s,h0-.65f,z0));p.Add(new Vector3(x1+s,h1-.65f,z1));
                    Color edge=new Color(.26f,.20f,.13f,0);for(int m=0;m<4;m++)c.Add(edge);
                    if(side<0)t.AddRange(new[]{q,q+2,q+1,q+1,q+2,q+3});
                    else t.AddRange(new[]{q,q+1,q+2,q+1,q+3,q+2});
                }
            }
            // Twin suspended cables and hangers below the real driveable
            // surface. Sparse segmented geometry keeps the void visible.
            Color rope=new Color(.19f,.17f,.13f,0);
            for(int side=-1;side<=1;side+=2){
                for(int j=0;j<rows-1;j+=3){
                    int next=Mathf.Min(rows-1,j+3);
                    Vector3 a=CablePoint(b,j,side),z=CablePoint(b,next,side);
                    CableBeam(p,t,c,a,z,.085f,rope);
                    if(j%6==0){
                        Vector3 deck=new Vector3(b.X[j]+side*(b.HalfWidth+.06f),b.H[j]-.15f,b.Start+j*b.Step);
                        CableBeam(p,t,c,a,deck,.045f,rope);
                    }
                }
            }
            MakeMesh(b.Root.transform,"Weathered narrow plank deck",deckMaterial,p,t,c,null,b.Meshes);
        }
        static Vector3 CablePoint(Bridge b,int row,int side){
            float u=row/(b.H.Length-1f),sag=Mathf.Sin(Mathf.PI*u);
            return new Vector3(b.X[row]+side*(b.HalfWidth+.24f),b.H[row]-.75f-6.5f*sag,b.Start+row*b.Step);
        }
        static void CableBeam(List<Vector3> p,List<int> t,List<Color> c,Vector3 a,Vector3 b,float radius,Color color){
            Vector3 axis=(b-a).normalized;if(axis.sqrMagnitude<.01f)return;
            Vector3 right=Vector3.Cross(axis,Vector3.up);
            if(right.sqrMagnitude<.01f)right=Vector3.Cross(axis,Vector3.right);
            right=right.normalized*radius;Vector3 top=Vector3.Cross(right,axis).normalized*radius;
            int k=p.Count;
            p.Add(a+right);p.Add(a+top);p.Add(a-right);p.Add(a-top);
            p.Add(b+right);p.Add(b+top);p.Add(b-right);p.Add(b-top);
            for(int j=0;j<8;j++)c.Add(color);
            for(int j=0;j<4;j++){int n=(j+1)%4;t.AddRange(new[]{k+j,k+j+4,k+n,k+n,k+j+4,k+n+4});}
        }
        void OnDestroy(){
            foreach(var a in islands)if(a!=null)a.Dispose();
            foreach(var b in bridges)if(b!=null)b.Dispose();
            if(landMaterial)Destroy(landMaterial);
            if(deckMaterial)Destroy(deckMaterial);
        }
    }
}
