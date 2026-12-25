using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace AmiriOffroad.Native {
    // Adapted from the compactable VolumeSnow layer: one bounded height mesh,
    // swept tire-pressure ruts, persistent compaction and displaced berms.
    // Cohesive mud is shallower/stickier than snow, with real embedded stones.
    public sealed class SkyMudField : MonoBehaviour {
        const float Cell=.28f;
        SkyAdventureWorld world;Func<float,float> roadCenter,roadHalfWidth;
        float minX,minZ,begin,end,halfWidth;int nx,nz;
        float[] bed,baseDepth,rut,height;Vector3[] vertices,normals;Color[] colors;
        readonly Vector2[] previous=new Vector2[4];readonly bool[] prior=new bool[4];
        Mesh mudMesh,stoneMesh;Material mudMaterial;float uploadAt;bool dirty,built;
        readonly List<Stone> stones=new List<Stone>();
        sealed class Stone {
            public Vector3 center;
            public Vector3[] ring;
            public float reach;
            // Exact top triangle fan used by both the visible rock and suspension.
            public bool Sample(float x,float z,out float h){
                h=0;float dx=x-center.x,dz=z-center.z;
                if(dx*dx+dz*dz>reach*reach)return false;
                for(int i=0;i<ring.Length;i++){
                    Vector3 a=ring[i]-center,b=ring[(i+1)%ring.Length]-center;
                    float det=a.x*b.z-a.z*b.x;if(Mathf.Abs(det)<.000001f)continue;
                    float u=(dx*b.z-dz*b.x)/det,v=(a.x*dz-a.z*dx)/det;
                    if(u>=-.0001f&&v>=-.0001f&&u+v<=1.0001f){h=center.y+u*a.y+v*b.y;return true;}
                }
                return false;
            }
        }
        static float S(float a,float b,float x)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,x));
        static float Rand(ref uint s){unchecked{s=s*1664525u+1013904223u;return (s>>8)/16777216f;}}
        public void Init(SkyAdventureWorld owner,Material terrain,float start,float finish,float width,Func<float,float> center,int seed,Func<float,float> projectedHalfWidth=null){
            world=owner;roadCenter=center;roadHalfWidth=projectedHalfWidth;begin=start;end=finish;halfWidth=width;
            var template=Resources.Load<Material>("Materials/VolumeSnow");if(!template||!terrain)return;
            mudMaterial=new Material(template){name="Wet compacted brown mud"};
            mudMaterial.SetFloat("_MudMode",1);
            foreach(var pair in new[]{"_Soil","_Gravel","_NSoil"}){
                if(terrain.HasProperty(pair)){
                    var texture=terrain.GetTexture(pair);
                    if(texture)mudMaterial.SetTexture(pair=="_Soil"?"_MudSoil":pair=="_Gravel"?"_MudGravel":"_MudNormal",texture);
                }
            }
            float lo=float.PositiveInfinity,hi=float.NegativeInfinity;
            for(float z=begin;z<=end+.1f;z+=.5f){float x=roadCenter(z),w=WidthAt(z);lo=Mathf.Min(lo,x-w);hi=Mathf.Max(hi,x+w);}
            // Each sampled width is tangent-projected, and margins cover the
            // maximum curve movement between bounds samples.
            minX=Mathf.Floor((lo-1)/Cell)*Cell;minZ=Mathf.Floor((begin-.6f)/Cell)*Cell;
            nx=Mathf.CeilToInt((hi+1-minX)/Cell)+1;nz=Mathf.CeilToInt((end+.6f-minZ)/Cell)+1;
            int count=nx*nz;bed=new float[count];baseDepth=new float[count];rut=new float[count];height=new float[count];
            vertices=new Vector3[count];normals=new Vector3[count];colors=new Color[count];
            var indices=new List<int>((nx-1)*(nz-1)*6);
            var valid=new bool[count];
            for(int j=0;j<nz;j++)for(int i=0;i<nx;i++){
                int k=j*nx+i;float x=minX+i*Cell,z=minZ+j*Cell;
                bool found=world.Sample(x,z,out float h,out Vector3 normal);valid[k]=found;bed[k]=found?h:0;
                float lateral=Mathf.Abs(x-roadCenter(z)),localWidth=WidthAt(z);
                float shape=S(begin,begin+1.7f,z)*(1-S(end-1.7f,end,z))*(1-S(localWidth-.65f,localWidth,lateral));
                if(!found||normal.y<.77f||world.TryWater(x,z,out _,out _))shape=0;
                float texture=.87f+.09f*Mathf.Sin(x*1.15f+z*.71f)+.09f*Mathf.Cos(z*.49f-x*.88f);
                baseDepth[k]=Mathf.Clamp(.32f*shape*texture,0,.35f);
            }
            for(int j=0;j<nz-1;j++)for(int i=0;i<nx-1;i++){
                int a=j*nx+i,b=a+nx,c=a+1,d=b+1;
                if(valid[a]&&valid[b]&&valid[c]&&Mathf.Max(baseDepth[a],Mathf.Max(baseDepth[b],baseDepth[c]))>.003f)indices.AddRange(new[]{a,b,c});
                if(valid[c]&&valid[b]&&valid[d]&&Mathf.Max(baseDepth[c],Mathf.Max(baseDepth[b],baseDepth[d]))>.003f)indices.AddRange(new[]{c,b,d});
            }
            mudMesh=new Mesh{name="Real deep mud with retained tire ruts"};mudMesh.MarkDynamic();
            mudMesh.vertices=vertices;mudMesh.triangles=indices.ToArray();mudMesh.colors=colors;mudMesh.normals=normals;
            gameObject.AddComponent<MeshFilter>().sharedMesh=mudMesh;var renderer=gameObject.AddComponent<MeshRenderer>();renderer.sharedMaterial=mudMaterial;
            renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
            built=true;Rebuild();CreateStones(terrain,unchecked((uint)seed));
        }
        float WidthAt(float z)=>roadHalfWidth!=null?Mathf.Max(halfWidth,roadHalfWidth(z)):halfWidth;
        bool Locate(float x,float z,out int k,out float u,out float v){
            k=0;u=v=0;if(!built)return false;float gx=(x-minX)/Cell,gz=(z-minZ)/Cell;
            if(gx<0||gz<0||gx>=nx-1||gz>=nz-1)return false;
            int i=Mathf.FloorToInt(gx),j=Mathf.FloorToInt(gz);k=j*nx+i;u=gx-i;v=gz-j;return true;
        }
        float Interp(float[] a,int k,float u,float v)=>u+v<=1?a[k]+(a[k+1]-a[k])*u+(a[k+nx]-a[k])*v:a[k+nx+1]+(a[k+nx]-a[k+nx+1])*(1-u)+(a[k+1]-a[k+nx+1])*(1-v);
        // Challenge evidence only needs the exact depth triangle, not a
        // second stone-support search for every swept contact point.
        public bool SampleDepth(float x,float z,out float depth){
            depth=0;if(!Locate(x,z,out int k,out float u,out float v))return false;
            depth=Interp(baseDepth,k,u,v);return depth>=.012f;
        }
        // Mud is soft: contact settles below the visible uncompressed top.
        // The protruding stone support is sampled from exact rock triangles.
        public bool Sample(float x,float z,out float depth,out float support,out float stoneMix){
            depth=support=stoneMix=0;if(!Locate(x,z,out int k,out float u,out float v))return false;
            depth=Interp(baseDepth,k,u,v);if(depth<.012f)return false;
            float ground=Interp(bed,k,u,v),compression=Interp(rut,k,u,v);
            support=ground+depth*Mathf.Lerp(.37f,.18f,compression);
            foreach(var stone in stones)if(stone.Sample(x,z,out float h)&&h>support){support=h;stoneMix=.65f;}
            return true;
        }
        public void Release(int index){if(index>=0&&index<4)prior[index]=false;}
        public void Press(int wheel,float x,float z,float loadFraction,float dt){
            if(wheel<0||wheel>=4||!Sample(x,z,out _,out _,out _)){Release(wheel);return;}
            Vector2 to=new Vector2(x,z),from=prior[wheel]?previous[wheel]:to;
            float distance=Vector2.Distance(from,to);if(distance>3f){from=to;distance=0;}
            previous[wheel]=to;prior[wheel]=true;
            // Stationary tires slowly sink as well. At speed, sweep all the
            // pressure cells so the tracks cannot skip between frames.
            int steps=Mathf.Clamp(Mathf.CeilToInt(distance/(Cell*.48f)),1,22);float pressure=Mathf.Clamp(loadFraction,.15f,2f);
            float radius=.32f;
            for(int m=0;m<=steps;m++){
                Vector2 p=Vector2.Lerp(from,to,m/(float)steps);
                int cx=Mathf.RoundToInt((p.x-minX)/Cell),cz=Mathf.RoundToInt((p.y-minZ)/Cell);
                for(int j=Mathf.Max(0,cz-2);j<=Mathf.Min(nz-1,cz+2);j++)for(int i=Mathf.Max(0,cx-2);i<=Mathf.Min(nx-1,cx+2);i++){
                    int k=j*nx+i;if(baseDepth[k]<.015f)continue;
                    float d=Vector2.Distance(p,new Vector2(minX+i*Cell,minZ+j*Cell));if(d>radius)continue;
                    float w=(1-d/radius);float want=Mathf.Clamp01(.58f+.22f*pressure)*(.70f+.30f*w);
                    float gain=1-Mathf.Exp(-(dt/(steps+1)+distance*.28f/(steps+1))*pressure*12);
                    float value=Mathf.Lerp(rut[k],Mathf.Max(rut[k],want),gain);
                    if(value>rut[k]+.0001f){rut[k]=value;dirty=true;}
                }
            }
        }
        void Rebuild(){
            for(int j=0;j<nz;j++)for(int i=0;i<nx;i++){
                int k=j*nx+i;float r=rut[k],berm=0;
                if(i>1&&i<nx-2&&j>1&&j<nz-2)berm=Mathf.Max(0,Mathf.Max(Mathf.Max(rut[k-2],rut[k+2]),Mathf.Max(rut[k-2*nx],rut[k+2*nx]))-r);
                float depth=baseDepth[k];height[k]=bed[k]+depth*(1-.79f*r+.23f*berm)+.009f;
                vertices[k]=new Vector3(minX+i*Cell,height[k],minZ+j*Cell);
                float tint=.89f+.08f*Mathf.Sin(i*.75f+j*1.11f);
                Color raw=Color.Lerp(new Color(.31f,.205f,.123f,1),new Color(.15f,.093f,.055f,1),r);
                colors[k]=new Color(raw.r*tint,raw.g*tint,raw.b*tint,Mathf.Clamp01(depth/.045f));
            }
            for(int j=0;j<nz;j++)for(int i=0;i<nx;i++){
                int k=j*nx+i,l=i>0?k-1:k,r=i<nx-1?k+1:k,b=j>0?k-nx:k,f=j<nz-1?k+nx:k;
                normals[k]=new Vector3((height[l]-height[r])/Mathf.Max(Cell,(r-l)*Cell),1,(height[b]-height[f])/Mathf.Max(Cell,(f-b)/nx*Cell)).normalized;
            }
            mudMesh.vertices=vertices;mudMesh.normals=normals;mudMesh.colors=colors;mudMesh.RecalculateBounds();dirty=false;
        }
        void CreateStones(Material terrain,uint seed){
            var p=new List<Vector3>();var tris=new List<int>();var col=new List<Color>();
            // A few dozen real irregular stones, mostly embedded, with some
            // tread-sized rocks across the two wheel paths and the center.
            for(int n=0;n<65;n++){
                float z=Mathf.Lerp(begin+1.6f,end-1.6f,Rand(ref seed));
                float w=WidthAt(z),x=roadCenter(z)+Mathf.Lerp(-w*.76f,w*.76f,Rand(ref seed));
                if(!Locate(x,z,out int k,out float u,out float v))continue;
                float d=Interp(baseDepth,k,u,v);if(d<.11f)continue;
                float radius=Mathf.Lerp(.055f,.16f,Rand(ref seed)),baseY=Interp(bed,k,u,v);
                float exposed=Mathf.Lerp(.37f,.73f,Rand(ref seed))*d;
                var rock=new Stone{center=new Vector3(x,baseY+exposed+radius*.46f,z),ring=new Vector3[7],reach=radius*1.23f};
                float phase=Rand(ref seed)*Mathf.PI*2;int first=p.Count;Color gray=Color.Lerp(new Color(.27f,.245f,.21f,1),new Color(.49f,.45f,.39f,1),Rand(ref seed));
                p.Add(rock.center);col.Add(gray);
                for(int m=0;m<rock.ring.Length;m++){
                    float angle=phase+m*Mathf.PI*2/rock.ring.Length,rr=radius*Mathf.Lerp(.72f,1.15f,Rand(ref seed));
                    rock.ring[m]=new Vector3(x+Mathf.Cos(angle)*rr,rock.center.y-radius*Mathf.Lerp(.37f,.78f,Rand(ref seed)),z+Mathf.Sin(angle)*rr);
                    p.Add(rock.ring[m]);col.Add(gray*.90f);
                }
                for(int m=0;m<rock.ring.Length;m++){
                    tris.Add(first);tris.Add(first+1+(m+1)%rock.ring.Length);tris.Add(first+1+m);
                    // Downward side skirts are embedded in the actual mud bed.
                    int j=p.Count;Vector3 a=rock.ring[m],b=rock.ring[(m+1)%rock.ring.Length];
                    p.Add(a);p.Add(b);p.Add(new Vector3(a.x,baseY,a.z));p.Add(new Vector3(b.x,baseY,b.z));
                    for(int c=0;c<4;c++)col.Add(gray*.78f);
                    tris.AddRange(new[]{j,j+2,j+1,j+1,j+2,j+3});
                }
                stones.Add(rock);
            }
            if(p.Count==0)return;
            stoneMesh=new Mesh{name="Embedded tactile gravel stones"};stoneMesh.SetVertices(p);stoneMesh.SetColors(col);stoneMesh.SetTriangles(tris,0);stoneMesh.RecalculateNormals();stoneMesh.RecalculateBounds();stoneMesh.UploadMeshData(true);
            GameObject go=new GameObject("Actual protruding rock triangles");go.transform.SetParent(transform,false);
            go.AddComponent<MeshFilter>().sharedMesh=stoneMesh;var r=go.AddComponent<MeshRenderer>();r.sharedMaterial=terrain;r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;
        }
        void LateUpdate(){if(dirty&&Time.unscaledTime>=uploadAt){Rebuild();uploadAt=Time.unscaledTime+.085f;}}
        void OnDestroy(){if(mudMesh)Destroy(mudMesh);if(stoneMesh)Destroy(stoneMesh);if(mudMaterial)Destroy(mudMaterial);}
    }
}
