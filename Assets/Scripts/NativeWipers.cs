using System;
using UnityEngine;
namespace AmiriOffroad.Native {
    // Two physical blades mounted to the actual original Cruiser windscreen.
    // The original automatic/manual/off sequence and one-second sweep are retained.
    public sealed class NativeWipers : MonoBehaviour {
        Transform[] arms;float[] lengths;Material rubber;AudioSource audioSource;bool running;float phase,rest=0;int mode;IslandEnvironment env;
        public int Mode=>mode;
        public bool Available=>arms!=null;public bool Sweeping=>running;
        public string Label=>mode==1?"Wipers ON":mode==2?"Wipers OFF":"Wipers AUTO";
        public bool SampleBlade(int i,out Vector3 root,out Vector3 tip){root=tip=Vector3.zero;if(arms==null||lengths==null||i<0||i>=arms.Length||!arms[i])return false;root=arms[i].position;tip=root+arms[i].right*lengths[i];return true;}
        public void Cycle(){mode=(mode+1)%3;rest=0;}
        public void Init(Transform vehicle,IslandEnvironment weather){
            env=weather;Bounds b=default;bool found=false;
            var glass=WindshieldWeather.FindGlass(vehicle);if(!glass)return;
            foreach(var renderer in new Renderer[]{glass}){
                // Do not inverse-transform a world-space AABB; on a rotated car
                // that produced incorrect width and wiper pivots. Convert each
                // local mesh bound corner to the vehicle's local coordinates.
                Bounds local=renderer.localBounds;
                for(int i=0;i<8;i++){
                    Vector3 v=local.center+Vector3.Scale(local.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1));
                    v=vehicle.InverseTransformPoint(renderer.transform.TransformPoint(v));if(!found){b=new Bounds(v,Vector3.zero);found=true;}else b.Encapsulate(v);
                }
            }
            if(!found)return;
            float width=b.size.x,height=b.size.y,depth=b.size.z;
            if(width<.7f||height<.15f||height>1.5f)return;
            // Source windshield vertices have normal (0,.756,.655); its tilt
            // and bottom edge are preserved when the vehicle changes orientation.
            Vector3 up=new Vector3(0,height,-Mathf.Max(.01f,depth)).normalized,normal=Vector3.Cross(Vector3.right,up);
            Vector3 lowest=new Vector3(b.center.x,b.min.y,b.max.z)+up*.035f+normal*.014f;
            var shader=Shader.Find("Universal Render Pipeline/Lit");if(!shader)return;rubber=new Material(shader);rubber.SetColor("_BaseColor",new Color(.035f,.04f,.04f));rubber.SetFloat("_Smoothness",.12f);
            arms=new Transform[2];lengths=new float[2];for(int i=0;i<2;i++){
                var p=new GameObject("Native windscreen wiper");p.transform.SetParent(vehicle,false);p.transform.localPosition=lowest+Vector3.right*((i==0?-.30f:.125f)*width);
                p.transform.localRotation=Quaternion.LookRotation(normal,up);
                var rot=new GameObject("Blade swing").transform;rot.SetParent(p.transform,false);arms[i]=rot;
                float len=Mathf.Min(Mathf.Clamp(Mathf.Sqrt(height*height+depth*depth)*.78f,.32f,.60f),width*(i==0?.76f:.355f));lengths[i]=len;
                Make(rot,new Vector3(len*.24f,0,0),new Vector3(len*.48f,.012f,.013f));
                Make(rot,new Vector3(len*.66f,0,0),new Vector3(len*.66f,.024f,.018f));
            }
            audioSource=gameObject.AddComponent<AudioSource>();audioSource.clip=Resources.Load<AudioClip>("Audio/r_wiper");audioSource.playOnAwake=false;audioSource.spatialBlend=0;
        }
        void Make(Transform root,Vector3 position,Vector3 size){var g=GameObject.CreatePrimitive(PrimitiveType.Cube);g.transform.SetParent(root,false);g.transform.localPosition=position;g.transform.localScale=size;g.GetComponent<Renderer>().sharedMaterial=rubber;Destroy(g.GetComponent<Collider>());}
        void Update(){
            if(arms==null||NativeUpdateGate.IsBlocked)return;float dt=Time.deltaTime;
            float wet=mode==2?0:mode==1?1:env!=null&&(env.Current==IslandEnvironment.Weather.Rain||env.Current==IslandEnvironment.Weather.Snow||env.Current==IslandEnvironment.Weather.Sand)?(env.Current==IslandEnvironment.Weather.Snow?Mathf.Max(.35f,env.Amount):env.Amount):0;
            if(!running){rest-=dt;if(wet>.1f&&rest<=0){phase=0;running=true;if(audioSource&&audioSource.clip)audioSource.PlayOneShot(audioSource.clip,env!=null&&env.Cabin?.30f:.11f);}}
            if(running){phase+=dt;if(phase>=1.15f){phase=1.15f;running=false;rest=wet>.6f?1.2f:wet>.3f?3:5;}}
            float sweep=running?.5f-.5f*Mathf.Cos(phase/1.15f*2*Mathf.PI):0;
            foreach(var p in arms)if(p)p.localRotation=Quaternion.Euler(0,0,Mathf.Lerp(7f,101f,sweep));
        }
        void OnDestroy(){if(rubber)Destroy(rubber);}
    }
}
