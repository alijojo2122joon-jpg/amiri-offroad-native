using System.Collections.Generic;
using UnityEngine;
namespace AmiriOffroad.Native {
    // Measured scenic formations at the existing Palm Beach coast. They are
    // seascape geometry only: entirely in water, no new traversable land/road.
    public sealed class CoastalLandmarks : MonoBehaviour {
        static readonly Vector2 Arch = new(1490,-1890);
        static readonly Vector2 Stack = new(1440,-1915);
        static readonly Vector3 Axis = new(.961524f,0,.274721f);
        static readonly Vector3 Out = new(.274721f,0,-.961524f);
        const int Sides=18,ArchRings=23,StackRings=10;
        readonly List<Vector3> verts=new(640);
        readonly List<Color> color=new(640);
        readonly List<int> tris=new(3800);
        Mesh mesh;MeshRenderer renderer;Transform observer;IslandEnvironment environment;float nextCheck;
        public void Init(Transform player,IslandEnvironment weather) {
            observer=player;environment=weather;
            var material=Resources.Load<Material>("Materials/CoastalLimestone");
            if(!observer||!material){enabled=false;return;}
            transform.position=new Vector3(Arch.x,0,Arch.y);
            BuildArch();
            BuildStack();
            mesh=new Mesh{name="Palm Beach sea arch and stack"};mesh.SetVertices(verts);mesh.SetColors(color);mesh.SetTriangles(tris,0);
            mesh.RecalculateNormals();mesh.RecalculateBounds();
            gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;renderer=gameObject.AddComponent<MeshRenderer>();renderer.sharedMaterial=material;
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;renderer.receiveShadows=false;renderer.enabled=false;
            mesh.UploadMeshData(true);
        }
        float R(float x,float y,float k){
            // Deterministic layered erosion: retain large facets, avoid random
            // per-triangle chaos and sharp cracks between connected rings.
            return .55f*Mathf.Sin(3.21f*x+1.23f*y+k)+.30f*Mathf.Sin(7.5f*x-.73f*y+2*k)+.15f*Mathf.Cos(13.2f*x+1.11f*y-k);
        }
        void V(Vector3 p,float cap,float signal,float variety){
            verts.Add(p);color.Add(new Color(Mathf.Clamp01(.5f+.45f*signal),Mathf.Clamp01(cap),Mathf.Clamp01(variety),1));
        }
        void Strips(int start,int rings){
            for(int i=0;i<rings-1;i++)for(int j=0;j<Sides;j++){
                int a=start+i*Sides+j,b=start+(i+1)*Sides+j,c=start+i*Sides+(j+1)%Sides,d=start+(i+1)*Sides+(j+1)%Sides;
                tris.Add(a);tris.Add(b);tris.Add(c);tris.Add(c);tris.Add(b);tris.Add(d);
            }
        }
        void Fan(int ring,Vector3 center,bool outwardAlong,float cap){
            int q=verts.Count;V(center,cap,0,.48f);
            for(int j=0;j<Sides;j++){
                int a=ring+j,b=ring+(j+1)%Sides;tris.Add(q);
                // Ring angle advances in the clockwise direction seen from the
                // downstream end, so forward fan needs reversed ring order.
                tris.Add(outwardAlong?b:a);tris.Add(outwardAlong?a:b);
            }
        }
        void BuildArch(){
            int start=verts.Count;Vector3 first=default,last=default;
            for(int i=0;i<ArchRings;i++){
                float u=i/(ArchRings-1f),theta=Mathf.PI*(1-u),sn=Mathf.Sin(theta),cs=Mathf.Cos(theta);
                float y=-18+44*sn + Mathf.Sin(u*Mathf.PI*3)*1.5f;
                Vector3 center=Axis*(23*cs+Mathf.Sin(u*Mathf.PI*2)*2.1f)+Vector3.up*y+Out*(Mathf.Sin(u*Mathf.PI*2.7f)*1.6f);
                if(i==0)first=center;if(i==ArchRings-1)last=center;
                Vector3 radial=Axis*cs+Vector3.up*sn;
                float basal=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.08f,.53f,sn));
                float rx=6.9f+3.0f*basal+Mathf.Sin(u*21)*.62f, rz=6.1f+2.55f*basal+Mathf.Cos(u*18)*.75f;
                for(int j=0;j<Sides;j++){
                    float a=2*Mathf.PI*j/Sides,noise=R(a,u*4,.42f);
                    float jag=1+.13f*noise;
                    Vector3 p=center+radial*Mathf.Cos(a)*rx*jag+Out*Mathf.Sin(a)*rz*(1+.10f*R(a,u*5,4));
                    float cap=Mathf.SmoothStep(0,1,Mathf.InverseLerp(15,26,p.y))*Mathf.Clamp01(.65f+.46f*R(a,u*3,11));
                    V(p,cap,noise,.5f+noise*.36f);
                }
            }
            Strips(start,ArchRings);Fan(start,first,false,0);Fan(start+(ArchRings-1)*Sides,last,true,0);
        }
        void BuildStack(){
            int start=verts.Count;Vector3 local=new(Stack.x-Arch.x,0,Stack.y-Arch.y);
            // Broad wave-cut foot, narrowing eroded walls, rounded turf crown.
            float[] height={-18,-4,1.2f,4.5f,11,18,24,28,30.7f,31.9f};
            float[] radius={14.5f,13.8f,10.8f,9.1f,9.9f,8.4f,7.8f,6.6f,4.8f,1.9f};
            Vector3 bottom=default,top=default;
            for(int i=0;i<StackRings;i++){
                float u=i/(StackRings-1f), y=height[i];
                Vector3 center=local+Vector3.up*y+Axis*(u*2.6f+Mathf.Sin(u*6)*.8f)+Out*(Mathf.Sin(u*4)*1.7f);
                if(i==0)bottom=center;if(i==StackRings-1)top=center;
                for(int j=0;j<Sides;j++){
                    float a=2*Mathf.PI*j/Sides, noise=R(a,u*5,13.4f);
                    float r=radius[i]*(1+.12f*noise);
                    Vector3 p=center+new Vector3(Mathf.Cos(a)*r*.91f,Mathf.Sin(a*3+u*5)*(i>7?.48f:1.05f),Mathf.Sin(a)*r);
                    float cap=Mathf.SmoothStep(0,1,Mathf.InverseLerp(22,28,p.y))*Mathf.Clamp01(.84f+.32f*R(a,u*3,11));
                    V(p,cap,noise,.52f+noise*.39f);
                }
            }
            Strips(start,StackRings);Fan(start,bottom,false,0);Fan(start+(StackRings-1)*Sides,top+Vector3.up*.4f,true,1);
        }
        void LateUpdate(){
            if(!renderer||!observer||Time.unscaledTime<nextCheck)return;
            nextCheck=Time.unscaledTime+.30f;
            Vector3 p=observer.position;float dx=p.x-Arch.x,dz=p.z-Arch.y;
            int quality=environment?environment.Quality:1;
            float limit=quality==2?700:quality==1?520:350;
            renderer.enabled=dx*dx+dz*dz<limit*limit;
        }
        void OnDestroy(){if(mesh)Destroy(mesh);}
    }
}
