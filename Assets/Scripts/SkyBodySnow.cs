using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace AmiriOffroad.Native {
    // The old HTML vehicle's upper-surface snow slab and shedding behaviour.
    // The original Cruiser FBX is deliberately non-readable in player builds.
    // This 13 x 29 top projection was sampled against its actual triangles in
    // metres, omitting glass, sunroof, steep faces and everything inside.
    public sealed class SkyBodySnow : MonoBehaviour {
        const int NX=12,NZ=28;
        static readonly ushort[] CruiserHeightMM={
            0,0,0,0,0,1825,1831,1825,0,0,0,0,0,
            0,1840,1870,1876,1879,1881,1883,1882,1880,1876,1870,1840,0,
            0,1852,1879,1887,1888,1888,1889,1889,1888,1887,1879,1851,0,
            0,1852,1878,1895,1889,1897,1889,1896,1889,1895,1879,1853,0,
            0,1849,1876,1891,1885,1893,1886,1893,1885,1891,1875,1853,0,
            0,1846,1872,1887,1881,1889,1882,1889,1881,1887,1871,1850,0,
            0,1843,1868,1882,1877,1885,1879,1885,1877,1882,1868,1847,0,
            0,1840,1864,1877,1873,1880,1875,1880,1873,1877,1864,1841,0,
            0,1837,1857,1873,1869,1876,1869,1876,1869,1873,1857,1835,0,
            0,1833,1850,1868,1862,1871,1862,1871,1862,1868,1850,1829,0,
            0,1824,1842,1856,1854,1860,1855,1860,1854,1856,1842,1823,0,
            0,1814,1834,1842,1844,1846,1847,1846,1844,1842,1834,1816,0,
            0,1805,0,0,0,0,0,0,0,0,0,1806,0,
            0,1795,0,0,0,0,0,0,0,0,0,1795,0,
            0,1779,0,0,0,0,0,0,0,0,0,1780,0,
            0,1747,1770,1776,1781,1787,1785,1783,1781,1779,1771,1746,0,
            0,0,0,0,0,0,0,0,0,0,0,0,0,
            0,0,0,0,0,0,0,0,0,0,0,0,0,
            0,0,0,0,0,0,0,0,0,0,0,0,0,
            0,0,0,0,0,0,0,0,0,0,0,0,0,
            0,0,0,0,0,0,0,0,0,0,0,0,0,
            1197,1213,1223,1228,1230,1232,1234,1232,1230,1228,1223,1213,1197,
            1179,1190,1206,1211,1214,1216,1218,1216,1214,1211,1206,1190,1179,
            1161,1170,1187,1194,1197,1199,1201,1199,1197,1194,1187,1170,1161,
            1141,1151,1167,1174,1179,1181,1183,1181,1179,1174,1167,1151,1141,
            1119,1129,1145,1154,1159,1161,1162,1161,1159,1154,1145,1129,1119,
            1095,1105,1119,1130,1135,1138,1139,1138,1135,1130,1119,1105,1095,
            1062,1074,1087,1103,1109,1111,1113,1111,1109,1103,1087,1074,1062,
            0,0,0,1065,1072,1075,1077,1075,1072,1065,0,0,0,
        };
        readonly List<Vector3> baseVerts=new();readonly List<Vector3> deformed=new();
        readonly List<float> lump=new();readonly List<int> triangles=new();
        readonly List<MeshRenderer> overlays=new();readonly List<GameObject> overlayObjects=new();
        VehicleMotor car;Rigidbody body;IslandEnvironment env;VehicleEquipment equipment;
        Material slabMat,coatMat;Mesh layer,chunkMesh;MeshRenderer layerRender;
        ParticleSystem chunks,powder;
        readonly ParticleSystem.Particle[] contactParticles=new ParticleSystem.Particle[14];
        float cover,cooldown,windBudget,priorSpeed,prevVertical,impactPending,fit=1,baseY,centerZ,centerX,lastDepth=-1;
        Vector3 prevPosition,prevPlanar;
        int priorWheels,equipmentBits=-1;bool sampled;
        uint randomState=98341;
        float Random01(){unchecked{randomState=1664525u*randomState+1013904223u;return (randomState>>8)/16777216f;}}
        public void Init(VehicleMotor vehicle,IslandEnvironment weather){
            car=vehicle;env=weather;body=car.GetComponent<Rigidbody>();equipment=car.GetComponentInChildren<VehicleEquipment>();
            if(!body||!env){enabled=false;return;}
            var lit=Resources.Load<Material>("Materials/BMWRuntimeLit");
            var snow=Resources.Load<Material>("Materials/CarSnowOverlay");
            if(lit){
                slabMat=new Material(lit){name="Snow crust and fallen chunks"};
                slabMat.SetColor("_BaseColor",new Color(.91f,.945f,.985f,1));slabMat.SetTexture("_BaseMap",Texture2D.whiteTexture);
                slabMat.SetFloat("_Smoothness",.10f);slabMat.SetFloat("_Metallic",0);slabMat.DisableKeyword("_NORMALMAP");
            }
            if(snow)coatMat=new Material(snow){name="Upper accessory snow crust"};
            MeasureCruiser();
            if(!car.IsBMW&&slabMat)BuildLayer();
            BuildParticles();
            RefreshCoats();
        }
        void MeasureCruiser(){
            var model=transform.Find(car.IsBMW?"BMW imported model":"Cruiser original model");if(!model)return;
            Bounds b=default;bool found=false;
            foreach(var r in model.GetComponentsInChildren<MeshRenderer>(true)){
                if(r.name.ToLowerInvariant().Contains("wheel"))continue;
                Bounds local=r.localBounds;
                for(int k=0;k<8;k++){
                    var p=local.center+Vector3.Scale(local.extents,new Vector3((k&1)==0?-1:1,(k&2)==0?-1:1,(k&4)==0?-1:1));
                    p=transform.InverseTransformPoint(r.transform.TransformPoint(p));
                    if(found)b.Encapsulate(p);else{b=new Bounds(p,Vector3.zero);found=true;}
                }
            }
            if(found){fit=Mathf.Clamp(b.size.z/(car.IsBMW?BMWVehiclePack.Length:4.90f),.75f,1.25f);centerX=b.center.x;centerZ=b.center.z;
                baseY=b.max.y-(car.IsBMW?BMWVehiclePack.Height:1.930f)*fit;}
        }
        static ulong EdgeKey(int a,int b){return ((ulong)(uint)Mathf.Min(a,b)<<32)|(uint)Mathf.Max(a,b);}
        struct Edge{public int A,B,N;}
        void BuildLayer(){
            var edges=new Dictionary<ulong,Edge>();
            int count=CruiserHeightMM.Length;
            int[] map=new int[count];for(int i=0;i<count;i++)map[i]=-1;
            for(int j=0;j<=NZ;j++)for(int i=0;i<=NX;i++){
                int q=j*(NX+1)+i;if(CruiserHeightMM[q]==0)continue;
                map[q]=baseVerts.Count;
                Vector3 p=new Vector3(centerX+(-.79f+1.58f*i/NX)*fit,baseY+CruiserHeightMM[q]*.001f*fit,centerZ+(-2.06f+4.24f*j/NZ)*fit);
                baseVerts.Add(p);lump.Add(.90f+Random01()*.20f);
            }
            void CountEdge(int a,int b){
                ulong key=EdgeKey(a,b);if(edges.TryGetValue(key,out Edge e)){e.N++;edges[key]=e;}else edges[key]=new Edge{A=a,B=b,N=1};
            }
            void AddTri(int a,int b,int c){
                if(map[a]<0||map[b]<0||map[c]<0)return;
                int hi=Mathf.Max(CruiserHeightMM[a],Mathf.Max(CruiserHeightMM[b],CruiserHeightMM[c])),lo=Mathf.Min(CruiserHeightMM[a],Mathf.Min(CruiserHeightMM[b],CruiserHeightMM[c]));
                if(hi-lo>110)return;int x=map[a],y=map[b],z=map[c];triangles.Add(x);triangles.Add(y);triangles.Add(z);
                CountEdge(x,y);CountEdge(y,z);CountEdge(z,x);
            }
            for(int j=0;j<NZ;j++)for(int i=0;i<NX;i++){int a=j*(NX+1)+i,b=a+1,c=a+NX+1,d=c+1;AddTri(a,c,b);AddTri(b,c,d);}
            // Cap exposed margins all the way back down to the actual paint.
            foreach(var pair in edges){
                Edge e=pair.Value;if(e.N!=1)continue;int k=baseVerts.Count;
                baseVerts.Add(baseVerts[e.A]);lump.Add(0);baseVerts.Add(baseVerts[e.B]);lump.Add(0);
                triangles.Add(e.B);triangles.Add(e.A);triangles.Add(k);triangles.Add(e.B);triangles.Add(k);triangles.Add(k+1);
            }
            deformed.AddRange(baseVerts);
            var go=new GameObject("Exterior roof and bonnet accumulated snow");go.transform.SetParent(transform,false);
            layer=new Mesh{name="Sampled Cruiser snow slab"};layer.MarkDynamic();layer.SetVertices(deformed);layer.SetTriangles(triangles,0);layer.RecalculateNormals();layer.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh=layer;layerRender=go.AddComponent<MeshRenderer>();layerRender.sharedMaterial=slabMat;layerRender.shadowCastingMode=ShadowCastingMode.Off;layerRender.receiveShadows=true;layerRender.enabled=false;
        }
        void AddCoat(MeshRenderer source,bool exterior){
            if(!source||!coatMat)return;var f=source.GetComponent<MeshFilter>();if(!f||!f.sharedMesh)return;
            var go=new GameObject("Snow crust on exterior equipment");go.transform.SetParent(source.transform,false);
            go.AddComponent<MeshFilter>().sharedMesh=f.sharedMesh;var r=go.AddComponent<MeshRenderer>();
            var old=source.sharedMaterials;var mats=new Material[f.sharedMesh.subMeshCount];bool any=false;
            // BMW is an optional user-provided local mesh. Use actual exterior
            // body paint slots only, never the opaque interior or glass.
            for(int i=0;i<mats.Length;i++){
                if(exterior){string n=i<old.Length&&old[i]?old[i].name.ToLowerInvariant():"";if(n!="bodyblack"&&!n.StartsWith("bmw_m3_gtr_e46")){Destroy(go);return;}}
                mats[i]=coatMat;any=true;
            }
            if(!any){Destroy(go);return;}r.sharedMaterials=mats;r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;r.enabled=false;overlays.Add(r);overlayObjects.Add(go);
        }
        void RefreshCoats(){
            foreach(var r in overlays)if(r)r.enabled=false;
            foreach(var o in overlayObjects)if(o){o.SetActive(false);Destroy(o);}overlays.Clear();overlayObjects.Clear();
            if(!coatMat)return;
            if(car.IsBMW){
                // Bounds-based local mask above the cabin, plus bonnet forward
                // of the windscreen. Restricts coating to external surfaces.
                coatMat.SetFloat("_ExteriorMask",1);coatMat.SetVector("_ExteriorLimits",new Vector4(baseY+1.20f*fit,baseY+.65f*fit,centerZ+.92f*fit,0));
                var visual=transform.Find("BMW imported model");if(visual)foreach(var r in visual.GetComponentsInChildren<MeshRenderer>(true))if(overlays.Count<4)AddCoat(r,true);
            }
            if(equipment){
                equipmentBits=equipment.Config.Bits;
                foreach(var r in equipment.GetComponentsInChildren<MeshRenderer>(true))if(r.name=="Roof cargo, protection and wheel")AddCoat(r,false);
            }
            lastDepth=-1;
        }
        ParticleSystem MakeParticles(string name,Material material,bool meshMode){
            if(!material)return null;
            var go=new GameObject(name);go.transform.SetParent(transform,false);var ps=go.AddComponent<ParticleSystem>();
            ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var m=ps.main;m.loop=true;m.playOnAwake=false;m.maxParticles=14;m.startLifetime=meshMode?2.5f:1.2f;m.startSpeed=0;m.startSize=1;
            m.simulationSpace=ParticleSystemSimulationSpace.World;m.gravityModifier=meshMode?1f:.15f;
            var emission=ps.emission;emission.enabled=false;var shape=ps.shape;shape.enabled=false;
            var r=go.GetComponent<ParticleSystemRenderer>();r.sharedMaterial=material;r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;
            if(meshMode){r.renderMode=ParticleSystemRenderMode.Mesh;r.mesh=chunkMesh;var spin=ps.rotationOverLifetime;spin.enabled=true;spin.z=new ParticleSystem.MinMaxCurve(-4f,4f);}
            else{
                r.renderMode=ParticleSystemRenderMode.Billboard;var colors=ps.colorOverLifetime;colors.enabled=true;
                var grad=new Gradient();grad.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},new[]{new GradientAlphaKey(.55f,0),new GradientAlphaKey(0,1)});colors.color=new ParticleSystem.MinMaxGradient(grad);
                var sizes=ps.sizeOverLifetime;sizes.enabled=true;sizes.size=new ParticleSystem.MinMaxCurve(1,AnimationCurve.Linear(0,.4f,1,1.6f));
            }
            ps.Play();return ps;
        }
        void BuildParticles(){
            if(slabMat){
                chunkMesh=new Mesh{name="Low-poly irregular falling snow clump"};
                chunkMesh.vertices=new[]{new Vector3(-.49f,0,0),new Vector3(.53f,0,0),new Vector3(0,0,.48f),new Vector3(0,0,-.50f),new Vector3(.05f,.43f,-.04f),new Vector3(-.05f,-.34f,.08f)};
                chunkMesh.triangles=new[]{4,2,1,4,0,2,4,3,0,4,1,3,5,1,2,5,2,0,5,0,3,5,3,1};chunkMesh.RecalculateNormals();chunkMesh.RecalculateBounds();
                chunks=MakeParticles("Falling snow clumps",slabMat,true);
            }
            powder=MakeParticles("Blown roof snow powder",Resources.Load<Material>("Materials/WeatherParticle"),false);
        }
        void Emit(ParticleSystem ps,Vector3 position,Vector3 velocity,float size,float lifetime,Color color){
            if(!ps||ps.particleCount>=14)return;
            var p=new ParticleSystem.EmitParams{position=position,velocity=velocity,startSize=size,startLifetime=lifetime,startColor=color};ps.Emit(p,1);
        }
        void Shed(Vector3 currentVelocity,bool forward){
            if(cover<=.20f||cooldown>0)return;
            cover=Mathf.Max(0,cover-.12f);cooldown=2.5f;
            float y=baseY+(car.IsBMW?1.32f:1.86f)*fit+cover*(car.IsBMW?.05f:.12f);
            float z=centerZ+(forward?(car.IsBMW?.20f:-.32f):-1.62f)*fit;
            Vector3 dir=transform.forward*(forward?1:-1);
            for(int i=0;i<8;i++){
                Vector3 local=new Vector3(centerX+(Random01()-.5f)*1.10f*fit,y+(Random01()-.5f)*.035f,z+(Random01()-.5f)*.30f*fit);
                Emit(chunks,transform.TransformPoint(local),currentVelocity+dir*(2f+Random01()*2f)+transform.up*(.4f+Random01()*.6f)+transform.right*(Random01()-.5f)*.8f,.11f+Random01()*.13f,2.5f,Color.white);
            }
        }
        bool SurfaceHeight(Vector3 local,out float h){
            h=0;if(car.IsBMW)return false;
            float fx=((local.x-centerX)/fit+.79f)*NX/1.58f,fz=((local.z-centerZ)/fit+2.06f)*NZ/4.24f;
            if(fx<0||fz<0||fx>=NX||fz>=NZ)return false;
            int x=Mathf.FloorToInt(fx),z=Mathf.FloorToInt(fz),j=z*(NX+1)+x;
            float a=CruiserHeightMM[j],b=CruiserHeightMM[j+1],c=CruiserHeightMM[j+NX+1],d=CruiserHeightMM[j+NX+2];
            float u=fx-x,v=fz-z;
            if(u+v<=1f){if(a<=0||b<=0||c<=0)return false;h=a+(b-a)*u+(c-a)*v;}
            else{if(b<=0||c<=0||d<=0)return false;h=d+(c-d)*(1-u)+(b-d)*(1-v);}
            h=baseY+h*.001f*fit+cover*.12f*fit+.025f;return true;
        }
        void ConstrainChunks(){
            if(!chunks||chunks.particleCount==0||!car.Sky)return;
            int n=chunks.GetParticles(contactParticles);bool dirty=false;
            for(int i=0;i<n;i++){
                var p=contactParticles[i];Vector3 point=p.position;
                // Chunks slide along actual sampled exterior, then drop to the
                // sampled terrain. No added terrain or vehicle physics colliders.
                Vector3 q=transform.InverseTransformPoint(point);
                if(SurfaceHeight(q,out float top)&&q.y<top&&q.y>top-.20f&&p.velocity.y<=0){
                    q.y=top;point=transform.TransformPoint(q);p.velocity=new Vector3(p.velocity.x,0,p.velocity.z);dirty=true;
                }
                if(car.Sky.Sample(point.x,point.z,out float ground,out _)&&point.y<ground+.05f){
                    point.y=ground+.05f;p.velocity=new Vector3(p.velocity.x*.5f,0,p.velocity.z*.5f);dirty=true;
                }
                p.position=point;contactParticles[i]=p;
            }
            if(dirty)chunks.SetParticles(contactParticles,n);
        }
        void OnCollisionEnter(Collision hit){
            // Only real PhysX contacts; a reset/teleport is filtered in FixedUpdate.
            if(body&&hit!=null&&hit.relativeVelocity.magnitude>5f&&hit.impulse.magnitude/body.mass>1.8f)impactPending=Mathf.Max(impactPending,hit.impulse.magnitude/body.mass);
        }
        void FixedUpdate(){
            if(!car||!body||!env)return;float dt=Time.fixedDeltaTime;Vector3 pos=body.position,vel=body.linearVelocity,planar=Vector3.ProjectOnPlane(vel,Vector3.up);
            float speed=planar.magnitude,vertical=vel.y;int wheels=car.GroundedWheels;
            bool reset=!sampled||Vector3.Distance(pos,prevPosition)>Mathf.Max(4f,(priorSpeed+speed)*dt+2f);
            float a=reset||priorSpeed<1.0f?0:Vector3.Dot(planar-prevPlanar,prevPlanar.normalized)/Mathf.Max(.001f,dt);
            bool landing=!reset&&priorWheels==0&&wheels>=2&&prevVertical<-3.5f&&vertical-prevVertical>2.5f;
            prevPosition=pos;prevPlanar=planar;priorSpeed=speed;prevVertical=vertical;priorWheels=wheels;sampled=true;
            if(reset){impactPending=0;cooldown=Mathf.Max(cooldown,.25f);}
            if(car.InputSuspended||!car.Ready||NativeUpdateGate.IsBlocked){impactPending=0;return;}
            cooldown=Mathf.Max(0,cooldown-dt);
            float snow=env.Current==IslandEnvironment.Weather.Snow?env.Amount:0,rain=env.Current==IslandEnvironment.Weather.Rain?env.Amount:0;
            cover=Mathf.Clamp01(cover+(snow>.3f?dt/110f*snow:-dt/(rain>.3f?90f:50f)));
            bool forward=Vector3.Dot(transform.forward,vel)>=0;
            if(!reset&&(a<-7f||landing||impactPending>0))Shed(vel,forward);
            impactPending=0;
            if(cover>.05f&&speed>14f){
                cover=Mathf.Max(0,cover-dt*(speed-14f)/1800f);
                windBudget+=dt*Mathf.Min(10f,(speed-14f)*.55f);
                if(windBudget>=1f){
                    windBudget-=1f;
                    var local=new Vector3(centerX+(Random01()-.5f)*1.15f*fit,baseY+(car.IsBMW?1.33f:1.89f)*fit,centerZ-1.2f*fit);
                    Vector3 drag=planar.sqrMagnitude>1?planar.normalized*speed*.35f:Vector3.zero;
                    if(car.EffectsQuality>0)Emit(powder,transform.TransformPoint(local),vel-drag+Vector3.up*.4f,.32f,1.2f,new Color(.94f,.97f,1,.55f));
                }
            }else windBudget=0;
            ConstrainChunks();
        }
        void LateUpdate(){
            if(!car)return;
            if(equipment&&equipment.Config.Bits!=equipmentBits)RefreshCoats();
            float step=Mathf.Round(cover*80f)/80f;if(Mathf.Abs(lastDepth-step)<.0001f)return;lastDepth=step;
            if(layerRender){
                layerRender.enabled=cover>.02f;
                if(layerRender.enabled){
                    float depth=(.004f+.12f*step)*fit;
                    for(int i=0;i<deformed.Count;i++)deformed[i]=baseVerts[i]+Vector3.up*(.005f*fit+lump[i]*depth);
                    layer.SetVertices(deformed);layer.RecalculateNormals();layer.RecalculateBounds();
                }
            }
            if(coatMat){coatMat.SetFloat("_Cover",cover);coatMat.SetFloat("_Depth",Mathf.Lerp(.003f,car.IsBMW?.05f:.08f,step)*fit);}
            foreach(var r in overlays)if(r)r.enabled=cover>.025f;
        }
        void OnDestroy(){
            if(layer)Destroy(layer);if(chunkMesh)Destroy(chunkMesh);if(slabMat)Destroy(slabMat);if(coatMat)Destroy(coatMat);
            foreach(var o in overlayObjects)if(o)Destroy(o);
        }
    }
}
