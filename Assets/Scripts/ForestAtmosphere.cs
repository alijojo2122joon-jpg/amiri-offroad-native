using System;
using System.Collections.Generic;
using UnityEngine;
namespace AmiriOffroad.Native {
    // Localized three-dimensional mist: bounded world-space sheets following
    // terrain, plus crossed tapered shafts directed from canopy toward sunlight.
    // No camera depth texture, render feature, fullscreen target or colliders.
    public sealed class ForestAtmosphere : MonoBehaviour {
        const float Cell=34f;
        const int BankColumns=5;
        MapData map;TerrainStream stream;Transform viewer;Camera view;IslandEnvironment environment;
        Mesh mesh;MeshRenderer display;Material material;
        readonly List<Vector3> vertices=new List<Vector3>(640);
        readonly List<Vector2> uv=new List<Vector2>(640),meta=new List<Vector2>(640);
        readonly List<Color> colors=new List<Color>(640);
        readonly List<int> triangles=new List<int>(1200);
        readonly List<Patch> patches=new List<Patch>(144);
        readonly float[] bankGround=new float[BankColumns];
        Vector3 lastCenter=new Vector3(float.MaxValue,0,0),lastSun=Vector3.up;
        int previousQuality=-1;float nextBake,nextIdleRefresh;
        struct Patch {public Vector3 center;public float density,seed,score;}
        static float Smooth(float a,float b,float x){float t=Mathf.Clamp01((x-a)/(b-a));return t*t*(3-2*t);}
        static float Hash(int i,int j){unchecked{uint h=(uint)(i*374761393+j*668265263+1337);h=(h^(h>>13))*1274126177;h^=h>>16;return h/4294967296f;}}
        static float Noise(float x,float z){int i=Mathf.FloorToInt(x),j=Mathf.FloorToInt(z);float u=Smooth(0,1,x-i),v=Smooth(0,1,z-j);return Mathf.Lerp(Mathf.Lerp(Hash(i,j),Hash(i+1,j),u),Mathf.Lerp(Hash(i,j+1),Hash(i+1,j+1),u),v);}
        static bool InLake(float x,float z,float cx,float cz,float a,float b,float angle){
            float dx=x-cx,dz=z-cz,c=Mathf.Cos(angle),s=Mathf.Sin(angle),u=(dx*c-dz*s)/a,v=(dx*s+dz*c)/b;return u*u+v*v<1.10f*1.10f;
        }
        static bool Dry(float x,float z,float h)=>h>5&&h<216&&!InLake(x,z,-900,-500,175,110,.4f)&&!InLake(x,z,-1560,720,135,90,-.3f)&&!InLake(x,z,1040,1270,85,62,.7f);
        // Same deterministic broadleaf patch field as IslandVegetation.Grove;
        // the named Dark Forest and cascade form a consistent wetter corridor.
        static float Density(float x,float z,float h){
            float grove=Smooth(.34f,.75f,Noise(x*.0024f+73,z*.0024f-37))*Smooth(.12f,.58f,Noise(x*.009f+11,z*.009f+61));
            // Bright low beach/camp terrain retains the coastal atmosphere, not blanket forest fog.
            grove*=Smooth(20,56,h);
            float dark=1-Smooth(185,560,Vector2.Distance(new Vector2(x,z),new Vector2(-330,760)));
            return Mathf.Max(grove,dark*.94f)*(1-Smooth(156,216,h));
        }
        public void Init(MapData source,TerrainStream terrain,Transform player,Camera camera,IslandEnvironment weather){
            map=source;stream=terrain;viewer=player;view=camera;environment=weather;
            var template=Resources.Load<Material>("Materials/ForestAtmosphere");
            if(!template)return;
            material=new Material(template){name="Local forest mist"};
            mesh=new Mesh{name="Streamed forest mist and sunlight shafts"};mesh.MarkDynamic();
            var filter=gameObject.AddComponent<MeshFilter>();filter.sharedMesh=mesh;
            display=gameObject.AddComponent<MeshRenderer>();display.sharedMaterial=material;display.receiveShadows=false;display.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;display.enabled=false;
        }
        float Ground(float x,float z)=>stream?stream.PhysicalHeight(x,z):map.Ground(x,z);
        void LateUpdate(){
            if(!mesh||!display||!viewer||!environment)return;
            int quality=Mathf.Clamp(environment.Quality,0,2);
            if(quality==0||NativeUpdateGate.IsBlocked){display.enabled=false;previousQuality=-1;return;}
            Vector3 p=viewer.position;var light=RenderSettings.sun;
            Vector3 solar=light?-light.transform.forward:Vector3.up;
            float day=Smooth(5.65f,6.6f,environment.Hour)*(1-Smooth(17.4f,18.3f,environment.Hour));
            float wet=environment.Amount;
            bool moist=environment.Current==IslandEnvironment.Weather.Rain||environment.Current==IslandEnvironment.Weather.Fog;
            bool dryWeather=environment.Current==IslandEnvironment.Weather.Snow||environment.Current==IslandEnvironment.Weather.Sand;
            float golden=(1-Smooth(.22f,.70f,Mathf.Max(0,solar.y)))*day;
            float fogGain=Mathf.Lerp(.48f,.78f,golden)+ (moist?wet*.35f:0);
            if(dryWeather)fogGain*=1-wet*.65f;
            fogGain*=Mathf.Lerp(.53f,1,day);
            float shaftGain=day*(light?Mathf.Clamp01(light.intensity):0)*Smooth(.055f,.16f,solar.y);
            shaftGain*=1-wet*(moist?.8f:dryWeather?.92f:0);
            float radius=quality==2?140f:112f;
            material.SetFloat("_MistGain",Mathf.Clamp01(fogGain));
            material.SetFloat("_ShaftGain",Mathf.Clamp01(shaftGain));
            material.SetFloat("_MistRange",radius);
            bool qualityChanged=quality!=previousQuality;
            bool motion=(new Vector2(p.x-lastCenter.x,p.z-lastCenter.z)).sqrMagnitude>22f*22f;
            bool movedSun=Vector3.Angle(lastSun,solar)>4f;
            bool daylightChanged=(lastSun.y>.06f)!=(solar.y>.06f);
            if(qualityChanged||Time.unscaledTime>=nextBake&&(motion||movedSun||daylightChanged||Time.unscaledTime>=nextIdleRefresh)){
                lastCenter=p;lastSun=solar;previousQuality=quality;nextBake=Time.unscaledTime+.42f;nextIdleRefresh=Time.unscaledTime+2.7f;
                Bake(p,solar,day,quality,radius);
            }
            display.enabled=vertices.Count>0;
        }
        void AddVertex(Vector3 p,float u,float v,float type,float seed,float alpha){
            vertices.Add(p);uv.Add(new Vector2(u,v));meta.Add(new Vector2(type,seed));colors.Add(new Color(1,1,1,alpha));
        }
        void Quad(int a,int b,int c,int d){triangles.Add(a);triangles.Add(b);triangles.Add(c);triangles.Add(c);triangles.Add(b);triangles.Add(d);}
        void Bank(Patch patch,int planes){
            float seed=patch.seed,width=Mathf.Lerp(32,54,seed),height=Mathf.Lerp(5.8f,10.8f,Hash(Mathf.FloorToInt(seed*1000),719));
            for(int plane=0;plane<planes;plane++){
                float angle=seed*6.283185f+plane*Mathf.PI/planes;
                Vector3 side=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
                float minGround=float.MaxValue,maxGround=float.MinValue;
                for(int col=0;col<BankColumns;col++){
                    float u=col/(BankColumns-1f);Vector3 at=patch.center+side*((u-.5f)*width);
                    float g=Ground(at.x,at.z);bankGround[col]=g;minGround=Mathf.Min(minGround,g);maxGround=Mathf.Max(maxGround,g);
                }
                // A steep cliff would distort a plane into a wall; leave it fog-free.
                if(maxGround-minGround>20f)continue;
                int begin=vertices.Count;
                for(int col=0;col<BankColumns;col++){
                    float u=col/(BankColumns-1f);
                    Vector3 pos=patch.center+side*((u-.5f)*width);
                    float g=bankGround[col];
                    float top=height*(.84f+.16f*Mathf.Sin(u*Mathf.PI));
                    // Terrain conformity is sampled at five columns; the bottom
                    // soft edge lies directly over the rendered triangles.
                    pos.y=Mathf.Max(.18f,g+.14f);
                    float alpha=(.19f+.10f*patch.density)*(planes==3?.77f:1f);
                    AddVertex(pos,u,0,0,seed,alpha);
                    AddVertex(pos+Vector3.up*top,u,1,0,seed,alpha);
                }
                for(int col=0;col<BankColumns-1;col++){int a=begin+col*2;Quad(a,a+1,a+2,a+3);}
            }
        }
        bool Shaft(Patch patch,Vector3 sun){
            if(sun.y<.075f)return false;
            float seed=patch.seed;
            Vector3 foot=patch.center+new Vector3(Mathf.Cos(seed*43)*8,0,Mathf.Sin(seed*29)*8);
            float h=Ground(foot.x,foot.z);if(!map.Contains(foot.x,foot.z)||!Dry(foot.x,foot.z,h))return false;
            foot.y=h+.4f;
            float targetHeight=Mathf.Lerp(12,21,seed);
            float length=Mathf.Clamp(targetHeight/Mathf.Max(.16f,sun.y),16,45);
            Vector3 top=foot+sun.normalized*length;
            // Do not place a light column across an intervening hillside.
            for(int i=1;i<=5;i++){
                Vector3 at=Vector3.Lerp(foot,top,i/5f);
                if(!map.Contains(at.x,at.z)||at.y<Ground(at.x,at.z)+.30f)return false;
            }
            Vector3 a=Vector3.Cross(sun,Vector3.up);
            if(a.sqrMagnitude<.01f)a=Vector3.right;else a.Normalize();
            Vector3 b=Vector3.Cross(sun,a).normalized;
            float bottom=Mathf.Lerp(1.7f,3.8f,seed),upper=Mathf.Lerp(.65f,1.3f,seed);
            for(int i=0;i<2;i++){
                Vector3 side=i==0?a:b;
                int first=vertices.Count;
                float alpha=.22f+.11f*patch.density;
                AddVertex(foot-side*bottom,0,0,1,seed,alpha);
                AddVertex(foot+side*bottom,1,0,1,seed,alpha);
                AddVertex(top-side*upper,0,1,1,seed,alpha);
                AddVertex(top+side*upper,1,1,1,seed,alpha);
                Quad(first,first+2,first+1,first+3);
            }
            return true;
        }
        void Bake(Vector3 center,Vector3 sun,float day,int quality,float range){
            vertices.Clear();uv.Clear();meta.Clear();colors.Clear();triangles.Clear();patches.Clear();
            int minX=Mathf.FloorToInt((center.x-range)/Cell),maxX=Mathf.FloorToInt((center.x+range)/Cell),minZ=Mathf.FloorToInt((center.z-range)/Cell),maxZ=Mathf.FloorToInt((center.z+range)/Cell);
            for(int j=minZ;j<=maxZ;j++)for(int i=minX;i<=maxX;i++){
                float seed=Hash(i*17+831,j*19+337);
                float x=(i+.5f)*Cell+(Hash(i+113,j-59)-.5f)*Cell*.46f;
                float z=(j+.5f)*Cell+(Hash(i-28,j+173)-.5f)*Cell*.46f;
                float dist=Vector2.Distance(new Vector2(center.x,center.z),new Vector2(x,z));
                if(dist>range||!map.Contains(x,z)||stream&&!stream.ReadyAt(new Vector3(x,0,z)))continue;
                float h=Ground(x,z);
                if(!Dry(x,z,h))continue;
                float density=Density(x,z,h);
                if(density<.20f||seed>density*.95f||map.GroundNormal(x,z).y<.72f)continue;
                patches.Add(new Patch{center=new Vector3(x,h,z),density=density,seed=seed,score=dist-density*23});
            }
            patches.Sort((a,b)=>a.score.CompareTo(b.score));
            int banks=Mathf.Min(patches.Count,quality==2?14:8),shafts=0,shaftLimit=quality==2?6:3;
            for(int i=0;i<banks;i++){
                Patch patch=patches[i];
                Bank(patch,quality==2?3:2);
                // Deterministic broken canopy: some banks have beams, some are shadowed.
                if(day>.05f&&shafts<shaftLimit&&patch.seed>.23f&&Shaft(patch,sun))shafts++;
            }
            mesh.Clear(false);mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.SetUVs(1,meta);mesh.SetColors(colors);mesh.SetTriangles(triangles,0,false);mesh.RecalculateBounds();
        }
        void OnDestroy(){if(mesh)Destroy(mesh);if(material)Destroy(material);}
    }
}
