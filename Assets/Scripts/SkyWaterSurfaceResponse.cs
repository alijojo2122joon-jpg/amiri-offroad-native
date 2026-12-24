using System;
using UnityEngine;
namespace AmiriOffroad.Native {
    // World-anchored damped shallow-water field. Disturbances outlive the car
    // and propagate through the actual clipped water, never across dry terrain.
    // 128² cells, wet-cell-only 40 Hz solver, max 30 Hz texture upload.
    public sealed class SkyWaterSurfaceResponse : IDisposable {
        public const int N=128;
        public const float Cell=.30f,Span=N*Cell,StepTime=.025f;
        const float HRange=.36f,SlopeRange=1.25f;
        static readonly int FieldId=Shader.PropertyToID("_AmiriCarWaterField");
        static readonly int RegionId=Shader.PropertyToID("_AmiriCarWaterRegion");
        readonly float[] height=new float[N*N],velocity=new float[N*N],nextH=new float[N*N],nextV=new float[N*N],depth=new float[N*N],foam=new float[N*N],nextFoam=new float[N*N];
        readonly Color32[] pixels=new Color32[N*N];
        readonly int[] wetCells=new int[N*N];int wetCount;
        readonly SkyAdventureWorld world;
        Texture2D texture;
        Vector2 origin;
        float level,accum,lastContact,nextUpload;
        bool live,dirty;
        public SkyWaterSurfaceResponse(SkyAdventureWorld owner){world=owner;Shader.SetGlobalVector(RegionId,Vector4.zero);}
        public bool Active=>live;
        public void Touch(Vector3 waterPoint,float now){
            Vector2 q=new Vector2(waterPoint.x,waterPoint.z);
            bool outside=!live||Mathf.Abs(level-waterPoint.y)>.75f||q.x<origin.x+3||q.x>origin.x+Span-3||q.y<origin.y+3||q.y>origin.y+Span-3;
            if(outside)Begin(q,waterPoint.y);
            lastContact=now;
        }
        void Begin(Vector2 center,float waterLevel){
            // Anchor at a fixed wet position; no follow-camera scrolling or
            // instantly erased tracks as the vehicle moves away.
            origin=new Vector2(Mathf.Floor((center.x-Span*.5f)/Cell)*Cell,Mathf.Floor((center.y-Span*.5f)/Cell)*Cell);
            level=waterLevel;accum=0;nextUpload=0;live=true;dirty=true;
            Array.Clear(height,0,height.Length);Array.Clear(velocity,0,velocity.Length);Array.Clear(foam,0,foam.Length);
            Array.Clear(nextH,0,nextH.Length);Array.Clear(nextV,0,nextV.Length);Array.Clear(nextFoam,0,nextFoam.Length);wetCount=0;
            for(int z=0;z<N;z++)for(int x=0;x<N;x++){
                float px=origin.x+(x+.5f)*Cell,pz=origin.y+(z+.5f)*Cell;
                depth[z*N+x]=world.TryWater(px,pz,out float wl,out float d)&&Mathf.Abs(wl-level)<.35f?Mathf.Clamp(d,0,3.5f):0;
                if(x>0&&z>0&&x<N-1&&z<N-1&&depth[z*N+x]>.016f)wetCells[wetCount++]=z*N+x;
            }
            if(!texture)texture=new Texture2D(N,N,TextureFormat.RGBA32,false,true){name="Shallow water displacement, gradient and aerated foam",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};
            Shader.SetGlobalTexture(FieldId,texture);Shader.SetGlobalVector(RegionId,new Vector4(origin.x,origin.y,1/Span,level));
            Upload();
        }
        public bool Contains(Vector3 p)=>live&&Mathf.Abs(p.y-level)<.5f&&p.x>=origin.x&&p.x<=origin.x+Span&&p.z>=origin.y&&p.z<=origin.y+Span;
        // Deposit displacement and momentum, not billboard particles. Pressure
        // troughs have a companion displaced crest; shallow cells cannot sink
        // below their bathymetry. No impulse happens without measured water.
        public void Stamp(Vector3 p,float radius,float displacement,float impulse,float bubbles){
            if(!Contains(p))return;
            float fx=(p.x-origin.x)/Cell-.5f,fz=(p.z-origin.y)/Cell-.5f,range=radius/Cell;
            int minX=Mathf.Max(1,Mathf.FloorToInt(fx-range)),maxX=Mathf.Min(N-2,Mathf.CeilToInt(fx+range));
            int minZ=Mathf.Max(1,Mathf.FloorToInt(fz-range)),maxZ=Mathf.Min(N-2,Mathf.CeilToInt(fz+range));
            for(int z=minZ;z<=maxZ;z++)for(int x=minX;x<=maxX;x++){
                int k=z*N+x;float d=depth[k];if(d<.018f)continue;
                float dx=(x-fx)*Cell,dz=(z-fz)*Cell,r2=(dx*dx+dz*dz)/(radius*radius);
                if(r2>=1)continue;
                float w=(1-r2)*(1-r2)*Mathf.SmoothStep(0,1,Mathf.Clamp01(d/.065f));
                float crestRoom=displacement>0?1-.65f*Mathf.Clamp01(height[k]/.28f):1;
                height[k]=Mathf.Clamp(height[k]+displacement*w*crestRoom*.42f,-Mathf.Min(.14f,d*.76f),.28f);
                velocity[k]=Mathf.Clamp(velocity[k]+impulse*w*crestRoom*.47f,-2.6f,2.6f);
                foam[k]=Mathf.Clamp01(foam[k]+bubbles*w*.48f);
            }
            dirty=true;
        }
        // No-flow banks reflect ripples; an outer absorbing band avoids an
        // artificial square reflection around the world-space simulation.
        float Neighbor(int n,int center)=>depth[n]>.016f?height[n]:height[center];
        float Bubble(int n,int center)=>depth[n]>.016f?foam[n]:foam[center];
        void Step(){
            float dt=StepTime,invCell2=1/(Cell*Cell);
            for(int cell=0;cell<wetCount;cell++){
                int k=wetCells[cell],x=k%N,z=k/N;float d=depth[k];
                float h=height[k],v=velocity[k],c2=Mathf.Clamp(9.81f*d,1.5f,8.0f);
                float lap=(Neighbor(k-1,k)+Neighbor(k+1,k)+Neighbor(k-N,k)+Neighbor(k+N,k)-4*h)*invCell2;
                float edge=Mathf.Min(Mathf.Min(x,N-1-x),Mathf.Min(z,N-1-z));
                float damp=1.10f+4.8f*(1-Mathf.Clamp01(edge/7f));
                v=Mathf.Clamp(v+(c2*lap-damp*v-.38f*h)*dt,-2.6f,2.6f);
                float limit=Mathf.Min(.14f,d*.76f);
                float hn=Mathf.Clamp(h+v*dt,-limit,.28f);
                if(hn<=-limit+.0001f&&v<0||hn>=.2799f&&v>0)v*=.15f;
                nextH[k]=hn;nextV[k]=v;
                float f=foam[k];
                float diffuse=(Bubble(k-1,k)+Bubble(k+1,k)+Bubble(k-N,k)+Bubble(k+N,k)-4*f)*.028f;
                // Foam follows pressure away from the crest instead of becoming
                // a static white stamp. Upwind transport stays in wet cells.
                float gradX=(Neighbor(k+1,k)-Neighbor(k-1,k))/(2*Cell);
                float gradZ=(Neighbor(k+N,k)-Neighbor(k-N,k))/(2*Cell);
                float fx=Mathf.Clamp(-gradX*.065f,-.19f,.19f),fz=Mathf.Clamp(-gradZ*.065f,-.19f,.19f);
                float adv=Mathf.Abs(fx)*(Bubble(fx>=0?k-1:k+1,k)-f)+Mathf.Abs(fz)*(Bubble(fz>=0?k-N:k+N,k)-f);
                float breakage=Mathf.Clamp01((Mathf.Abs(v)-.55f)*.28f+Mathf.Max(0,h-.15f)*.45f);
                nextFoam[k]=Mathf.Clamp01((f+diffuse+adv)*.992f+breakage*dt);
            }
            Array.Copy(nextH,height,height.Length);Array.Copy(nextV,velocity,velocity.Length);Array.Copy(nextFoam,foam,foam.Length);
        }
        public void Advance(float dt,float now){
            if(!live)return;
            accum+=Mathf.Min(dt,.10f);int count=0;
            while(accum>=StepTime&&count++<4){Step();accum-=StepTime;dirty=true;}
            if(dirty&&now>=nextUpload){Upload();nextUpload=now+.0333f;}
            // Damping leaves the trough and wake for several seconds after
            // contact ends. Turn off after the energy has dissipated.
            if(now-lastContact>8.5f)Clear();
        }
        static byte Encode(float x,float range)=>(byte)Mathf.RoundToInt(Mathf.Clamp01(.5f+.5f*x/range)*255);
        void Upload(){
            if(!texture)return;
            for(int z=0;z<N;z++)for(int x=0;x<N;x++){
                int k=z*N+x;
                if(depth[k]<.016f){pixels[k]=new Color32(128,128,128,0);continue;}
                int left=x>0?k-1:k,right=x<N-1?k+1:k,back=z>0?k-N:k,front=z<N-1?k+N:k;
                float gx=(Neighbor(right,k)-Neighbor(left,k))/(2*Cell),gz=(Neighbor(front,k)-Neighbor(back,k))/(2*Cell);
                pixels[k]=new Color32(Encode(height[k],HRange),Encode(gx,SlopeRange),Encode(gz,SlopeRange),(byte)Mathf.RoundToInt(255*Mathf.Clamp01(foam[k])));
            }
            texture.SetPixels32(pixels);texture.Apply(false,false);dirty=false;
        }
        public float HeightAt(float x,float z){
            if(!live)return 0;
            float gx=(x-origin.x)/Cell-.5f,gz=(z-origin.y)/Cell-.5f;
            if(gx<0||gz<0||gx>=N-1||gz>=N-1)return 0;
            int ix=Mathf.FloorToInt(gx),iz=Mathf.FloorToInt(gz),k=iz*N+ix;
            return Mathf.Lerp(Mathf.Lerp(height[k],height[k+1],gx-ix),Mathf.Lerp(height[k+N],height[k+N+1],gx-ix),gz-iz);
        }
        public void Clear(){live=false;dirty=false;Shader.SetGlobalVector(RegionId,Vector4.zero);}
        public void Dispose(){Clear();if(texture)UnityEngine.Object.Destroy(texture);texture=null;}
    }
}
