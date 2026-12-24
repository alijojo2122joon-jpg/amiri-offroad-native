using UnityEngine;
namespace AmiriOffroad.Native {
    // Original game's 30cm snow layer and 88% tire compaction, adapted to one
    // bounded local mesh for mobile. Base terrain remains authoritative.
    public sealed class VolumeSnow:MonoBehaviour{
        const int N=113,Cache=256;const float Cell=.35f,Half=(N-1)*Cell*.5f;
        readonly int[] keysX=new int[Cache*Cache],keysZ=new int[Cache*Cache];readonly float[] ruts=new float[Cache*Cache],pressedAt=new float[Cache*Cache];
        readonly Vector3[] verts=new Vector3[N*N],normals=new Vector3[N*N];
        readonly float[] baseHeight=new float[N*N],slopeFactor=new float[N*N],heights=new float[N*N],rutView=new float[N*N];
        readonly Color[] colors=new Color[N*N];readonly int[] tris=new int[(N-1)*(N-1)*6];
        readonly Vector2[] previous=new Vector2[4];readonly bool[] prior=new bool[4];
        Mesh mesh;MeshRenderer display;MapData map;TerrainStream stream;Transform car;Rigidbody carBody;IslandEnvironment env;
        int gx=int.MaxValue,gz=int.MaxValue;float depth,visualDepth,uploadAt,rebuildAt,refillRate;bool dirty,built;
        public float Depth=>display&&display.enabled&&built?visualDepth:0;
        public void Init(MapData source,TerrainStream terrain,Transform player,IslandEnvironment weather,Material mat){
            map=source;stream=terrain;car=player;carBody=car.GetComponent<Rigidbody>();env=weather;if(!mat)return;
            for(int i=0;i<keysX.Length;i++)keysX[i]=int.MinValue;
            int q=0;for(int z=0;z<N-1;z++)for(int x=0;x<N-1;x++){int a=z*N+x,b=a+N;tris[q++]=a;tris[q++]=b;tris[q++]=a+1;tris[q++]=a+1;tris[q++]=b;tris[q++]=b+1;}
            mesh=new Mesh{name="Local compactable snow volume"};mesh.MarkDynamic();mesh.vertices=verts;mesh.colors=colors;mesh.normals=normals;mesh.triangles=tris;GetComponent<MeshFilter>().sharedMesh=mesh;
            display=GetComponent<MeshRenderer>();display.sharedMaterial=mat;display.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;display.receiveShadows=false;display.enabled=false;
        }
        static int Mod(int x)=>((x%Cache)+Cache)%Cache;
        int Slot(int x,int z,bool create){
            int i=Mod(x)*Cache+Mod(z);if(keysX[i]!=x||keysZ[i]!=z){if(!create)return -1;keysX[i]=x;keysZ[i]=z;ruts[i]=0;pressedAt[i]=Time.time;}return i;
        }
        float Rut(int x,int z){int i=Slot(x,z,false);return i<0?0:Mathf.Max(0,ruts[i]-(Time.time-pressedAt[i])*refillRate);}
        public void ResetTracks(){for(int i=0;i<4;i++)prior[i]=false;}
        public void Press(int wheel,float x,float z){
            if(Depth<.018f||wheel<0||wheel>=4)return;
            Vector2 to=new(x,z),from=prior[wheel]?previous[wheel]:to;float distance=Vector2.Distance(from,to);if(prior[wheel]&&distance<.12f)return;previous[wheel]=to;prior[wheel]=true;
            if(distance>4)from=to;int steps=Mathf.Max(1,Mathf.CeilToInt(Mathf.Min(distance,4)/(.5f*Cell)));
            const float radius=.34f;int r=Mathf.CeilToInt(radius/Cell);
            for(int k=0;k<=steps;k++){var p=Vector2.Lerp(from,to,k/(float)steps);int cx=Mathf.RoundToInt(p.x/Cell),cz=Mathf.RoundToInt(p.y/Cell);
                for(int j=-r;j<=r;j++)for(int i=-r;i<=r;i++){float d=Vector2.Distance(p,new Vector2((cx+i)*Cell,(cz+j)*Cell));if(d>radius)continue;float value=1-.35f*d/radius;
                    int slot=Slot(cx+i,cz+j,true);ruts[slot]=Mathf.Max(value,Rut(cx+i,cz+j));pressedAt[slot]=Time.time;dirty=true;}
            }
        }
        public void ReleaseWheel(int index){if(index>=0&&index<4)prior[index]=false;}
        float Factor(float x,float z){
            if(!built)return 0;float fx=(x-gx*Cell)/Cell,fz=(z-gz*Cell)/Cell;
            if(fx<0||fz<0||fx>=N-1||fz>=N-1)return 0;
            int i=Mathf.FloorToInt(fx),j=Mathf.FloorToInt(fz);float u=fx-i,v=fz-j;int a=j*N+i;
            return Mathf.Lerp(Mathf.Lerp(slopeFactor[a],slopeFactor[a+1],u),Mathf.Lerp(slopeFactor[a+N],slopeFactor[a+N+1],u),v);
        }
        public float UncompressedDepth(float x,float z)=>Depth*Factor(x,z);
        public float CompressedDepth(float x,float z)=>UncompressedDepth(x,z)*.12f;
        // The exact triangles of the latest uploaded visible snow mesh, for decals only.
        public bool TryVisibleHeight(float x,float z,out float h){
            h=0;if(!built||!display||!display.enabled||Depth<.018f)return false;
            float fx=(x-gx*Cell)/Cell,fz=(z-gz*Cell)/Cell;
            if(fx<0||fz<0||fx>=N-1||fz>=N-1)return false;
            int i=Mathf.FloorToInt(fx),j=Mathf.FloorToInt(fz);float u=fx-i,v=fz-j;int a=j*N+i;
            float weight=Mathf.Lerp(Mathf.Lerp(slopeFactor[a],slopeFactor[a+1],u),Mathf.Lerp(slopeFactor[a+N],slopeFactor[a+N+1],u),v);
            if(weight<.075f)return false;
            float v0=heights[a],v1=heights[a+N],v2=heights[a+1],v3=heights[a+N+1];
            h=u+v<=1?v0+(v2-v0)*u+(v1-v0)*v:v3+(v1-v3)*(1-u)+(v2-v3)*(1-v);return true;
        }

        void CacheGround(int x,int z){
            gx=x;gz=z;transform.position=new Vector3(gx*Cell,0,gz*Cell);
            for(int j=0;j<N;j++)for(int i=0;i<N;i++){
                int q=j*N+i;float xx=(gx+i)*Cell,zz=(gz+j)*Cell;float h=stream.PhysicalHeight(xx,zz);
                baseHeight[q]=h;
            }
            for(int j=0;j<N;j++)for(int i=0;i<N;i++){
                int q=j*N+i,l=i>0?q-1:q,r=i<N-1?q+1:q,u=j>0?q-N:q,d=j<N-1?q+N:q;float h=baseHeight[q];
                float dx=(baseHeight[r]-baseHeight[l])/Mathf.Max(Cell,(r-l)*Cell),dz=(baseHeight[d]-baseHeight[u])/Mathf.Max(Cell,(d-u)/N*Cell);
                float sl=Mathf.Max(Mathf.Abs(dx),Mathf.Abs(dz));float f=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.75f,1.2f,sl));
                float edge=Mathf.Min(Mathf.Min(i,N-1-i),Mathf.Min(j,N-1-j));f*=Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,8,edge));if(h<.2f)f=0;slopeFactor[q]=f;
            }
            dirty=true;built=true;
        }
        void Rebuild(){
            visualDepth=depth;
            for(int j=0;j<N;j++)for(int i=0;i<N;i++){int q=j*N+i;rutView[q]=Rut(gx+i,gz+j);}
            for(int j=0;j<N;j++)for(int i=0;i<N;i++){
                int q=j*N+i;float r=rutView[q],f=slopeFactor[q],berm=0;
                if(i>1&&i<N-2&&j>1&&j<N-2)berm=Mathf.Max(0,Mathf.Max(Mathf.Max(rutView[q-2],rutView[q+2]),Mathf.Max(rutView[q-2*N],rutView[q+2*N]))-r);
                heights[q]=baseHeight[q]+visualDepth*f*(1-.88f*r+.30f*berm)+.012f;verts[q]=new Vector3(i*Cell,heights[q],j*Cell);
                colors[q]=new Color(Mathf.Lerp(.96f,.65f,r),Mathf.Lerp(.98f,.72f,r),Mathf.Lerp(1,.82f,r),Mathf.Clamp01(f*2));
            }
            for(int j=0;j<N;j++)for(int i=0;i<N;i++){int q=j*N+i,l=i>0?q-1:q,r=i<N-1?q+1:q,u=j>0?q-N:q,d=j<N-1?q+N:q;normals[q]=new Vector3((heights[l]-heights[r])/Mathf.Max(Cell,(r-l)*Cell),1,(heights[u]-heights[d])/Mathf.Max(Cell,(d-u)/N*Cell)).normalized;}
            mesh.vertices=verts;mesh.normals=normals;mesh.colors=colors;mesh.RecalculateBounds();dirty=false;
        }
        void LateUpdate(){
            if(!mesh||!car||!env||!stream)return;float dt=Time.unscaledDeltaTime;Vector3 p=car.position;
            float permanent=p.z>850&&p.y>230?.12f*Mathf.InverseLerp(230,285,p.y):0;
            float target=Mathf.Max(permanent,.30f*Mathf.Clamp01((env.SnowCover-.15f)/.70f));
            depth=Mathf.MoveTowards(depth,target,dt*.05f);refillRate=env.Current==IslandEnvironment.Weather.Snow?env.Amount*.024f:0;
            if(depth<.018f||!stream.ReadyAt(p)){display.enabled=false;if(depth<.018f)ResetTracks();return;}
            int nx=Mathf.RoundToInt(p.x/Cell)-(N-1)/2,nz=Mathf.RoundToInt(p.z/Cell)-(N-1)/2;
            float clock=Time.unscaledTime,interval=env.Quality==0?.33f:.2f;
            // Keep the car well inside the faded patch boundary and rebuild at
            // the normal upload rate; a 6m look-ahead prevents 15Hz recentering
            // when the car has more power. Teleports / edge proximity bypass
            // the timer, guaranteeing a usable ground patch for all four wheels.
            int delta=built?Mathf.Max(Mathf.Abs(nx-gx),Mathf.Abs(nz-gz)):int.MaxValue;
            if(!built||delta>=42||(delta>=18&&clock>=uploadAt)){
                Vector3 travel=carBody?carBody.linearVelocity:Vector3.zero;travel.y=0;travel=Vector3.ClampMagnitude(travel*.065f,6f);
                int aheadX=Mathf.RoundToInt(travel.x/Cell),aheadZ=Mathf.RoundToInt(travel.z/Cell);
                CacheGround(nx+aheadX,nz+aheadZ);Rebuild();uploadAt=clock+interval;
            }
            if(Mathf.Abs(depth-visualDepth)>.004f)dirty=true;if(refillRate>0&&Time.unscaledTime>=rebuildAt){dirty=true;rebuildAt=Time.unscaledTime+1;}
            if(dirty&&Time.unscaledTime>=uploadAt){Rebuild();uploadAt=Time.unscaledTime+(env.Quality==0?.33f:.2f);}
            display.enabled=built&&visualDepth>.018f&&!NativeUpdateGate.IsBlocked;
        }
        void OnDestroy(){if(mesh)Destroy(mesh);}
    }
}
