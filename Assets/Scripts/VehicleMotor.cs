using System;
using System.Collections.Generic;
using UnityEngine;
namespace AmiriOffroad.Native {
    // Experimental native four-wheel spring / tyre forces. Keep milestone-1 branch until APK validation.
    public sealed class VehicleMotor : MonoBehaviour {
        public MapData Map; public TerrainStream Stream;
        public float Throttle,Steering,Brake,Speed;
        public int Gear=1;public bool Ready;
        public float MaxSpeed=IslandTerrainPhysics.TopSpeed;
        public Func<float,float,float> WaterLevel;
        public int GroundedWheels { get; private set; }
        public string SurfaceName { get; private set; }="Gravel";
        readonly List<Wheel> wheels=new();readonly List<VisualWheel> visuals=new();
        sealed class Wheel {public string key;public Vector3 at;public float radius,compression,spin;}
        sealed class VisualWheel {public Wheel wheel; public Transform steer,roll;public Vector3 neutralAt;public Quaternion neutral;public bool front;}
        Rigidbody body;LODGroup detailGroup;AudioSource idle,engine,gravel;float steer,steeringDemand;
        static readonly string[] Keys={"wheel_fr","wheel_fl","wheel_rr","wheel_rl"};
        static readonly Vector3[] Hull={new(-.92f,.25f,-2.2f),new(.92f,.25f,-2.2f),new(-.92f,.25f,2.2f),new(.92f,.25f,2.2f),new(-.94f,1.35f,-1.2f),new(.94f,1.35f,-1.2f),new(-.94f,1.5f,1.2f),new(.94f,1.5f,1.2f)};
        float Level(float x,float z)=>WaterLevel!=null?WaterLevel(x,z):0;
        float Ground(float x,float z){float h=Map.Ground(x,z),wl=Level(x,z);return wl>100&&z>850&&h<wl?wl:h;}
        Vector3 Normal(float x,float z){const float d=.4f;return new Vector3(Ground(x-d,z)-Ground(x+d,z),2*d,Ground(x,z-d)-Ground(x,z+d)).normalized;}
        public void Init(MapData map,TerrainStream stream,Vector3 spawn,GameObject model,GameObject low){
            Map=map;Stream=stream;transform.position=spawn;
            body=gameObject.AddComponent<Rigidbody>();body.mass=2200;body.centerOfMass=new Vector3(0,.55f,0);body.isKinematic=true;body.useGravity=false;body.interpolation=RigidbodyInterpolation.Interpolate;body.linearDamping=.1f;body.angularDamping=.8f;body.maxAngularVelocity=5;
            var visual=Instantiate(model,transform);visual.name="Cruiser original model";OrientAndWheels(visual,true);var renderers=visual.GetComponentsInChildren<Renderer>();
            foreach(string k in Keys)if(!wheels.Exists(w=>w.key==k))wheels.Add(new Wheel{key=k,at=new Vector3(k.EndsWith("r")?-.88f:.88f,.43f,k.Contains("_f")?1.45f:-1.35f),radius=.43f});
            if(low){var detail=Instantiate(low,transform);detail.name="Cruiser low detail";OrientAndWheels(detail,false);detailGroup=gameObject.AddComponent<LODGroup>();detailGroup.SetLODs(new[]{new LOD(.035f,renderers),new LOD(.001f,detail.GetComponentsInChildren<Renderer>())});detailGroup.RecalculateBounds();}
            idle=Loop("r_idle",.15f);engine=Loop("r_fast",0);gravel=Loop("gravel",0);
        }
        void OrientAndWheels(GameObject visual,bool primary){
            Renderer fr=null,rr=null;foreach(var r in visual.GetComponentsInChildren<Renderer>()){string n=r.name.ToLowerInvariant();if(n.Contains("wheel_fr"))fr=r;if(n.Contains("wheel_rr"))rr=r;}
            if(fr&&rr&&transform.InverseTransformPoint(fr.bounds.center).z<transform.InverseTransformPoint(rr.bounds.center).z)visual.transform.localRotation=Quaternion.Euler(0,180,0);
            foreach(var r in visual.GetComponentsInChildren<Renderer>()){
                string n=r.name.ToLowerInvariant(),key=Array.Find(Keys,k=>n.Contains(k));if(key==null)continue;
                var pivot=new GameObject("Wheel steer "+key).transform;pivot.SetParent(visual.transform,false);pivot.position=r.bounds.center;pivot.rotation=transform.rotation;
                var wheel=wheels.Find(w=>w.key==key);if(wheel==null&&primary){wheel=new Wheel{key=key,at=transform.InverseTransformPoint(pivot.position),radius=Mathf.Clamp(r.bounds.extents.y,.3f,.55f)};wheels.Add(wheel);}if(wheel==null)continue;
                var roll=new GameObject("Wheel roll").transform;roll.SetParent(pivot,false);r.transform.SetParent(roll,true);
                visuals.Add(new VisualWheel{wheel=wheel,steer=pivot,roll=roll,neutralAt=pivot.localPosition,neutral=pivot.localRotation,front=key.Contains("_f")});
            }
        }
        AudioSource Loop(string clip,float volume){var a=gameObject.AddComponent<AudioSource>();a.clip=Resources.Load<AudioClip>("Audio/"+clip);a.loop=true;a.spatialBlend=0;a.volume=volume;if(a.clip)a.Play();return a;}
        public void SetLowDetail(bool low){if(detailGroup)detailGroup.ForceLOD(low?1:-1);}
        public void ResetAt(Vector3 p,float yaw=0){
            body.isKinematic=true;body.useGravity=false;body.position=p;body.rotation=Quaternion.Euler(0,yaw,0);Speed=0;steer=0;foreach(var w in wheels){w.compression=0;w.spin=0;}
        }
        void FixedUpdate(){
            if(Map==null||body==null)return;float dt=Time.fixedDeltaTime;Vector3 p=body.position;
            Ready=Stream.ReadyAt(p);
            if(!Ready){if(!body.isKinematic){body.isKinematic=true;body.useGravity=false;}Speed=0;return;}
            if(body.isKinematic){body.isKinematic=false;body.useGravity=true;body.linearVelocity=Vector3.zero;body.angularVelocity=Vector3.zero;}
            float safeH=Ground(p.x,p.z);if(!Map.Contains(p.x,p.z)||p.y<safeH-3||!float.IsFinite(p.y)){ResetAt(new Vector3(0,Ground(0,-1900)+.18f,-1900));return;}
            if(safeH<-.7f){ResetAt(new Vector3(0,Ground(0,-1900)+.18f,-1900));return;}
            Speed=Vector3.Dot(body.linearVelocity,transform.forward);
            float gas=Mathf.Clamp01(Throttle),brake=Mathf.Clamp01(Brake);
            steer=Mathf.Lerp(steer,Mathf.Clamp(Steering,-1,1),Mathf.Min(1,dt*8));
            steeringDemand=steer*.6f/(1+Speed*Speed/300f);
            float count=Mathf.Max(1,wheels.Count),staticLoad=body.mass*9.81f/count;
            const float travel=.27f,preload=.12f;
            float spring=staticLoad/preload,damper=2*Mathf.Sqrt(spring*body.mass/count)*.65f;
            float drive=IslandTerrainPhysics.DriveAcceleration(Speed,gas,transform.forward.y,Gear);
            if(gas<.05f&&brake<.05f&&Gear==1&&Speed>1.5f)drive-=1.4f*Mathf.Clamp(Speed/12,.3f,1);
            if(Speed>MaxSpeed)drive-=Mathf.Min(8,Speed-MaxSpeed);
            GroundedWheels=0;var centerSurface=IslandTerrainPhysics.Classify(Map,p.x,p.z,Level(p.x,p.z));SurfaceName=centerSurface.ToString();
            foreach(var w in wheels){
                Vector3 wc=transform.TransformPoint(w.at);float ground=Ground(wc.x,wc.z);
                float compression=ground+w.radius-wc.y+preload;w.compression=Mathf.Clamp(compression-preload,-travel,travel);
                if(compression<=0||transform.up.y<.25f)continue;GroundedWheels++;
                Vector3 normal=Normal(wc.x,wc.z);Vector3 contact=new(wc.x,ground,wc.z);
                Vector3 velocity=body.GetPointVelocity(contact);float vn=Vector3.Dot(velocity,normal);
                float load=Mathf.Clamp(spring*Mathf.Min(compression,travel)-damper*vn+spring*8*Mathf.Max(0,compression-travel),0,staticLoad*5);
                body.AddForceAtPosition(normal*load,contact,ForceMode.Force);
                float angle=w.key.Contains("_f")?steeringDemand*Mathf.Rad2Deg:0;Vector3 fw=Quaternion.AngleAxis(angle,transform.up)*transform.forward;fw=Vector3.ProjectOnPlane(fw,normal).normalized;Vector3 rt=Vector3.Cross(normal,fw).normalized;
                float fwd=Vector3.Dot(velocity,fw),side=Vector3.Dot(velocity,rt);var surface=IslandTerrainPhysics.Classify(Map,wc.x,wc.z,Level(wc.x,wc.z));float loose=IslandTerrainPhysics.Loose(surface);
                float fx=body.mass*(drive/count-fwd*(.008f+.15f*loose)/count);
                if(brake>.01f||Gear==2)fx-=Mathf.Sign(fwd)*Mathf.Min(body.mass*12f/count*Mathf.Max(brake,Gear==2?1:0),Mathf.Abs(fwd)*body.mass*10/count);
                if(Gear!=0&&gas<.05f&&Mathf.Abs(fwd)<.8f)fx-=Mathf.Clamp(fwd*body.mass*10,-staticLoad,staticLoad);
                float fy=-side*body.mass*(loose>0?4.2f:5.5f)/count;
                var f=IslandTerrainPhysics.FrictionCircle(fx,fy,load*IslandTerrainPhysics.Grip(surface)*1.15f);body.AddForceAtPosition(f.x*fw+f.y*rt,contact,ForceMode.Force);
                w.spin=(w.spin+fwd*dt/Mathf.Max(.3f,w.radius)*Mathf.Rad2Deg)%360;
            }
            // Sample body corners to prevent nose/roof tunnelling without building a vast collider world.
            foreach(Vector3 q in Hull){
                Vector3 h=transform.TransformPoint(q);float dep=Ground(h.x,h.z)-h.y;if(dep<=0)continue;
                Vector3 normal=Normal(h.x,h.z),vel=body.GetPointVelocity(h);float v=Vector3.Dot(vel,normal);float f=Mathf.Clamp(body.mass*(120*Mathf.Min(.3f,dep)-15*v),0,body.mass*20);
                body.AddForceAtPosition(normal*f-Vector3.ProjectOnPlane(vel,normal)*body.mass*.6f,h,ForceMode.Force);
            }
            body.AddForce(-transform.forward*body.mass*.0032f*Speed*Mathf.Abs(Speed),ForceMode.Force);
            foreach(var w in visuals){w.steer.localPosition=w.neutralAt+Vector3.up*w.wheel.compression;if(w.front)w.steer.localRotation=w.neutral*Quaternion.Euler(0,steeringDemand*Mathf.Rad2Deg,0);w.roll.localRotation=Quaternion.Euler(w.wheel.spin,0,0);}
            if(idle){idle.pitch=1+Mathf.Abs(Speed)*.02f;idle.volume=.19f*(1-Mathf.Clamp01(Mathf.Abs(Speed)/17));}
            if(engine){engine.volume=.22f*Mathf.Clamp01(Mathf.Abs(Speed)/12);engine.pitch=.65f+Mathf.Abs(Speed)*.025f;}
            if(gravel)gravel.volume=centerSurface==IslandTerrainPhysics.Surface.Gravel?.12f*Mathf.Clamp01(Mathf.Abs(Speed)/10):0;
        }
    }
}
