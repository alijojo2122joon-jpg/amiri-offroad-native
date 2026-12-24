using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
namespace AmiriOffroad.Native {
    // Streamed, depth-tested light volumes made from crossed tapered sheets.
    // All candidate openings are attached to real forest geometry. No screen
    // effect, depth texture, shadow map, physics collider or extra world.
    public sealed class SkyCanopyShafts : MonoBehaviour {
        public readonly struct Tree {
            public readonly Vector3 Base;
            public readonly float Scale;
            public readonly int Species;
            public Tree(Vector3 pos,float scale,int species){Base=pos;Scale=scale;Species=species;}
        }
        struct Beam {public Vector3 Foot,Top;public float Seed,Score;}
        List<Tree> trees;
        Func<float,float,float> sample;
        Func<int> qualityProvider;
        Camera view;
        Mesh mesh;Material material;MeshRenderer display;
        readonly List<Beam> candidates=new List<Beam>(90),chosen=new List<Beam>(10);
        readonly List<Vector3> vertices=new List<Vector3>(256);
        readonly List<Vector2> uv=new List<Vector2>(180),meta=new List<Vector2>(180);
        readonly List<Color> colors=new List<Color>(180);
        readonly List<int> triangles=new List<int>(300);
        Vector3 lastCamera=new Vector3(float.MaxValue,0,0),lastSun;
        int lastQuality=-1;float nextUpdate;
        public void Init(List<Tree> canopy,Func<float,float,float> height,Func<int> quality){
            trees=canopy;sample=height;qualityProvider=quality;
            var template=Resources.Load<Material>("Materials/ForestAtmosphere");
            if(!template)return;
            material=new Material(template){name="Sky canopy atmospheric light"};
            material.SetFloat("_SkyCanopyMode",1);material.SetFloat("_MistGain",0);material.SetFloat("_ShaftGain",1);
            mesh=new Mesh{name="Sky canopy light volumes"};mesh.MarkDynamic();
            gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            display=gameObject.AddComponent<MeshRenderer>();display.sharedMaterial=material;
            display.shadowCastingMode=ShadowCastingMode.Off;display.receiveShadows=false;display.enabled=false;
        }
        static float Smooth(float a,float b,float x){float t=Mathf.Clamp01((x-a)/(b-a));return t*t*(3-2*t);}
        void LateUpdate(){
            if(!mesh||!display||trees==null||sample==null)return;
            if(!view||!view.isActiveAndEnabled)view=Camera.main;
            if(!view||NativeUpdateGate.IsBlocked){display.enabled=false;lastQuality=-1;return;}
            Vector4 light=Shader.GetGlobalVector("_AmiriSunDirection");
            Vector3 sun=new Vector3(light.x,light.y,light.z).normalized;
            int quality=Mathf.Clamp(qualityProvider(),0,2);
            if(light.w<.025f||sun.y<.20f){display.enabled=false;lastQuality=-1;return;}
            float limit=quality==0?64:quality==1?98:125;
            material.SetFloat("_MistRange",limit);
            material.SetFloat("_ShaftGain",quality==0?.78f:.96f);
            Vector3 p=view.transform.position;
            bool changed=lastQuality!=quality||(p-lastCamera).sqrMagnitude>12*12||Vector3.Angle(lastSun,sun)>3.0f;
            if(changed&&Time.unscaledTime>=nextUpdate){
                lastQuality=quality;lastCamera=p;lastSun=sun;nextUpdate=Time.unscaledTime+.65f;
                Bake(p,sun,quality,limit);
            }
            display.enabled=vertices.Count>0;
        }
        bool TryBeam(Tree tree,int index,Vector3 lateral,Vector3 sun,Vector3 camera,float range,out Beam beam){
            beam=default;
            float seed=Mathf.Repeat(index*.61803399f+tree.Base.z*.013f,1);
            // Light enters near the side of a real canopy lobe, not at a random
            // position in the sky. Alternate offsets break repeated patterns.
            float sign=(index%2==0?1f:-1f);
            float crown=tree.Species==7?8.9f:tree.Species==6?7.5f:6.1f;
            Vector3 top=tree.Base+Vector3.up*(tree.Scale*crown)+lateral*(sign*tree.Scale*(1.65f+seed*.80f));
            if((top-camera).sqrMagnitude>range*range||float.IsNaN(top.y)||float.IsInfinity(top.y))return false;
            // March the short geometrical centerline downward until it reaches
            // real terrain. The beam cannot pass through an intervening ridge.
            Vector3 prev=top,foot=top;bool hit=false;
            for(int step=1;step<=22;step++){
                Vector3 at=top-sun*(step*2.6f);
                float y=sample(at.x,at.z);
                if(float.IsNaN(y)||float.IsInfinity(y))return false;
                if(at.y<=y+.28f){
                    Vector3 lo=at,hi=prev;
                    for(int refine=0;refine<6;refine++){
                        Vector3 mid=(lo+hi)*.5f;float h=sample(mid.x,mid.z);
                        if(float.IsNaN(h)||float.IsInfinity(h))return false;
                        if(mid.y>h+.28f)hi=mid;else lo=mid;
                    }
                    foot=hi;hit=true;break;
                }
                prev=at;
            }
            if(!hit||(top-foot).sqrMagnitude<64f||(top-foot).sqrMagnitude>57*57)return false;
            // Reject obvious trunk intersections. Foliage is cutout geometry,
            // so canopy apertures are approximated, not ray-traced shadows.
            foreach(Tree other in trees){
                Vector3 horizontal=Vector3.ProjectOnPlane(top-foot,Vector3.up);
                Vector3 offset=Vector3.ProjectOnPlane(other.Base-foot,Vector3.up);
                float t=Mathf.Clamp01(Vector3.Dot(offset,horizontal)/Mathf.Max(.001f,horizontal.sqrMagnitude));
                Vector3 nearest=Vector3.Lerp(foot,top,t);float hh=nearest.y-other.Base.y;
                float d2=(new Vector2(nearest.x-other.Base.x,nearest.z-other.Base.z)).sqrMagnitude;
                if(hh>0&&hh<other.Scale*5.1f&&d2<other.Scale*other.Scale*.45f)return false;
            }
            float rangeScore=Vector3.Distance((foot+top)*.5f,camera);
            beam=new Beam{Foot=foot,Top=top,Seed=seed,Score=rangeScore+(seed-.5f)*7};
            return true;
        }
        void AddVertex(Vector3 p,float u,float v,float seed,float alpha,float type=1){
            vertices.Add(transform.InverseTransformPoint(p));uv.Add(new Vector2(u,v));meta.Add(new Vector2(type,seed));colors.Add(new Color(1,1,1,alpha));
        }
        void Emit(Beam beam,Vector3 a,Vector3 b,int quality){
            float lower=Mathf.Lerp(1.35f,3.0f,beam.Seed),upper=Mathf.Lerp(.34f,1.0f,beam.Seed);
            int planes=quality==0?1:2;
            for(int i=0;i<planes;i++){
                Vector3 side=i==0?a:b;
                if(planes==1){
                    Vector3 eye=view.transform.position-(beam.Foot+beam.Top)*.5f;
                    Vector3 axis=(beam.Top-beam.Foot).normalized;
                    Vector3 facing=Vector3.Cross(axis,eye);
                    if(facing.sqrMagnitude>.01f)side=facing.normalized;
                }
                int k=vertices.Count;float alpha=planes==1?.62f:.48f;
                AddVertex(beam.Foot-side*lower,0,0,beam.Seed,alpha);
                AddVertex(beam.Foot+side*lower,1,0,beam.Seed,alpha);
                AddVertex(beam.Top-side*upper,0,1,beam.Seed,alpha);
                AddVertex(beam.Top+side*upper,1,1,beam.Seed,alpha);
                triangles.Add(k);triangles.Add(k+2);triangles.Add(k+1);
                triangles.Add(k+1);triangles.Add(k+2);triangles.Add(k+3);
            }
        }
        void LightPool(Beam beam){
            // Soft ground footprint on the actual sampled terrain. Avoid
            // projected decals floating over a cliff or steep ridge.
            const int sides=10;
            float radius=Mathf.Lerp(2.1f,3.3f,beam.Seed);
            float h=sample(beam.Foot.x,beam.Foot.z);
            if(float.IsNaN(h)||float.IsInfinity(h))return;
            Vector3 center=new Vector3(beam.Foot.x,h+.065f,beam.Foot.z);
            for(int k=0;k<sides;k++){
                float angle=k*6.283185f/sides;
                float y=sample(center.x+Mathf.Cos(angle)*radius,center.z+Mathf.Sin(angle)*radius);
                if(float.IsNaN(y)||float.IsInfinity(y)||Mathf.Abs(y-h)>1.3f)return;
            }
            int start=vertices.Count;
            AddVertex(center,.5f,.5f,beam.Seed,.26f,2);
            for(int k=0;k<sides;k++){
                float angle=k*6.283185f/sides,cs=Mathf.Cos(angle),sn=Mathf.Sin(angle);
                float x=center.x+cs*radius,z=center.z+sn*radius;
                AddVertex(new Vector3(x,sample(x,z)+.065f,z),.5f+.5f*cs,.5f+.5f*sn,beam.Seed,.26f,2);
                triangles.Add(start);triangles.Add(start+1+(k+1)%sides);triangles.Add(start+1+k);
            }
        }
        void Bake(Vector3 camera,Vector3 sun,int quality,float range){
            vertices.Clear();uv.Clear();meta.Clear();colors.Clear();triangles.Clear();candidates.Clear();chosen.Clear();
            Vector3 side=Vector3.Cross(sun,Vector3.up);
            if(side.sqrMagnitude<.001f)side=Vector3.right;else side.Normalize();
            Vector3 other=Vector3.Cross(sun,side).normalized;
            for(int i=0;i<trees.Count;i++)if(TryBeam(trees[i],i,side,sun,camera,range,out Beam beam))candidates.Add(beam);
            candidates.Sort((x,y)=>x.Score.CompareTo(y.Score));
            int count=quality==0?2:quality==1?5:8;
            foreach(Beam beam in candidates){
                bool overlap=false;
                foreach(Beam prior in chosen)if((prior.Foot-beam.Foot).sqrMagnitude<36){overlap=true;break;}
                if(overlap)continue;
                chosen.Add(beam);Emit(beam,side,other,quality);if(quality>0)LightPool(beam);if(chosen.Count>=count)break;
            }
            mesh.Clear(false);mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.SetUVs(1,meta);mesh.SetColors(colors);mesh.SetTriangles(triangles,0,false);mesh.RecalculateBounds();
        }
        void OnDestroy(){if(mesh)Destroy(mesh);if(material)Destroy(material);}
    }
}
