using UnityEngine;
namespace AmiriOffroad.Native {
    // First native driving slice; no browser, network, or WebView.
    public sealed class VehicleMotor : MonoBehaviour {
        public MapData Map; public TerrainStream Stream;
        public float Throttle, Steering, Brake, Speed;
        public int Gear=1; public bool Ready;
        public float MaxSpeed=26f; // m/s; deliberately conservative prototype
        Rigidbody body; float yaw; LODGroup detailGroup;
        readonly System.Collections.Generic.List<(Transform steer,Transform roll,bool front,Quaternion neutral)> wheels=new();
        float spin;
        AudioSource idle,engine;
        public void Init(MapData map,TerrainStream stream,Vector3 spawn,GameObject model,GameObject low) {
            Map=map;Stream=stream;transform.position=spawn;
            body=gameObject.AddComponent<Rigidbody>();body.isKinematic=true;body.useGravity=false;body.interpolation=RigidbodyInterpolation.Interpolate;
            var visual=Instantiate(model,transform);visual.name="Cruiser original model";
            OrientAndWheels(visual);var renderers=visual.GetComponentsInChildren<Renderer>();
            // Preserve original model and low-detail version for distance/low-quality testing.
            if(low){var detail=Instantiate(low,transform);detail.name="Cruiser low detail";OrientAndWheels(detail);var group=gameObject.AddComponent<LODGroup>();detailGroup=group;
                group.SetLODs(new[]{new LOD(.035f,renderers),new LOD(.001f,detail.GetComponentsInChildren<Renderer>())});group.RecalculateBounds();}
            idle=Loop("r_idle",.15f);engine=Loop("r_fast",0);
        }
        void OrientAndWheels(GameObject visual){
            // FBX import orientation may vary; use named original front/rear wheel bounds to align +Z.
            Renderer fr=null,rr=null;foreach(var r in visual.GetComponentsInChildren<Renderer>()){string n=r.name.ToLowerInvariant();if(n.Contains("wheel_fr"))fr=r;if(n.Contains("wheel_rr"))rr=r;}
            if(fr&&rr&&transform.InverseTransformPoint(fr.bounds.center).z<transform.InverseTransformPoint(rr.bounds.center).z)visual.transform.localRotation=Quaternion.Euler(0,180,0);
            foreach(var r in visual.GetComponentsInChildren<Renderer>()){
                string n=r.name.ToLowerInvariant();if(!(n.Contains("wheel_fr")||n.Contains("wheel_fl")||n.Contains("wheel_rr")||n.Contains("wheel_rl")))continue;
                var pivot=new GameObject("Wheel steer").transform;pivot.SetParent(visual.transform,false);pivot.position=r.bounds.center;pivot.rotation=transform.rotation;
                var roll=new GameObject("Wheel roll").transform;roll.SetParent(pivot,false);r.transform.SetParent(roll,true);
                wheels.Add((pivot,roll,n.Contains("wheel_fr")||n.Contains("wheel_fl"),pivot.localRotation));
            }
        }
        AudioSource Loop(string clip,float volume){var a=gameObject.AddComponent<AudioSource>();a.clip=Resources.Load<AudioClip>("Audio/"+clip);a.loop=true;a.spatialBlend=0;a.volume=volume;if(a.clip)a.Play();return a;}
        public void SetLowDetail(bool low){if(detailGroup)detailGroup.ForceLOD(low?1:-1);}
        public void ResetAt(Vector3 p){Speed=0;yaw=0;body.position=p;body.rotation=Quaternion.identity;}
        void FixedUpdate(){
            if(Map==null||body==null)return;
            Ready=Stream.ReadyAt(body.position);if(!Ready){Speed=0;return;}
            float dt=Time.fixedDeltaTime;var p=body.position;
            var normal=Map.GroundNormal(p.x,p.z);
            var heading=Quaternion.Euler(0,yaw,0)*Vector3.forward;
            float slope=Vector3.Dot(heading,normal);
            float target=Throttle*(Gear==1?MaxSpeed:Gear==-1?-7f:0);
            if(Gear==0||Gear==2)target=0;
            if(Brake>.05f)target=0;
            float accel=Brake>.05f?13f:Mathf.Abs(Throttle)>.05f?4.3f:2.8f;
            if(Throttle>.05f)target*=Mathf.Clamp(1+slope*.65f,.3f,1.1f);
            Speed=Mathf.MoveTowards(Speed,target,accel*dt);
            yaw+=Steering*Mathf.Clamp(Speed,-8,18)*4.1f*dt;
            heading=Quaternion.Euler(0,yaw,0)*Vector3.forward;
            Vector3 next=p+heading*Speed*dt;
            if(!Map.Contains(next.x,next.z)||Map.Ground(next.x,next.z)<-.5f){next=p;Speed=0;}
            next.y=Map.Ground(next.x,next.z)+.04f;
            normal=Map.GroundNormal(next.x,next.z);
            var direction=Vector3.ProjectOnPlane(heading,normal).normalized;
            if(direction.sqrMagnitude>.1f)body.MoveRotation(Quaternion.LookRotation(direction,normal));
            body.MovePosition(next);
            spin=(spin+Speed*dt/0.43f*Mathf.Rad2Deg)%360;
            foreach(var w in wheels){if(w.front)w.steer.localRotation=w.neutral*Quaternion.Euler(0,Steering*25,0);w.roll.localRotation=Quaternion.Euler(spin,0,0);}
            if(idle){idle.pitch=1+Mathf.Abs(Speed)*.02f;idle.volume=.19f*(1-Mathf.Clamp01(Mathf.Abs(Speed)/17));}
            if(engine){engine.volume=.22f*Mathf.Clamp01(Mathf.Abs(Speed)/12);engine.pitch=.65f+Mathf.Abs(Speed)*.025f;}
        }
    }
}
