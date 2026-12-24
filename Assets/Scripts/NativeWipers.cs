using System;
using UnityEngine;
namespace AmiriOffroad.Native {
    // Two physical blades mounted to the actual original Cruiser windscreen.
    // The original automatic/manual/off sequence and one-second sweep are retained.
    public sealed class NativeWipers : MonoBehaviour {
        Transform[] arms;Material rubber;AudioSource audioSource;bool running;float phase,rest=0;int mode;IslandEnvironment env;
        public int Mode=>mode;
        public bool Available=>arms!=null;
        public void Cycle(){mode=(mode+1)%3;rest=0;}
        public void Init(Transform vehicle,IslandEnvironment weather){
            env=weather;Bounds b=default;bool found=false;
            foreach(var renderer in vehicle.GetComponentsInChildren<Renderer>()){
                if(renderer.name.IndexOf("windshield",StringComparison.OrdinalIgnoreCase)<0&&renderer.name.IndexOf("windscreen",StringComparison.OrdinalIgnoreCase)<0)continue;
                if(!found){b=renderer.bounds;found=true;}else b.Encapsulate(renderer.bounds);
            }
            if(!found)return;
            // Renderer is measured in body coordinates, not an assumed generic car.
            Vector3 mn=vehicle.InverseTransformPoint(b.min),mx=vehicle.InverseTransformPoint(b.max);
            float width=Mathf.Abs(mx.x-mn.x),height=Mathf.Abs(mx.y-mn.y),depth=Mathf.Abs(mx.z-mn.z);
            if(width<.7f||height<.15f||height>1.5f)return;
            Vector3 up=new Vector3(0,height,-depth).normalized,normal=Vector3.Cross(Vector3.right,up).normalized;
            Vector3 lowest=new Vector3((mn.x+mx.x)*.5f,Mathf.Min(mn.y,mx.y),Mathf.Max(mn.z,mx.z))+up*.05f+normal*.04f;
            rubber=new Material(Shader.Find("Universal Render Pipeline/Lit"));rubber.SetColor("_BaseColor",new Color(.05f,.055f,.055f));rubber.SetFloat("_Smoothness",.15f);
            arms=new Transform[2];for(int i=0;i<2;i++){
                var p=new GameObject("Native windscreen wiper");p.transform.SetParent(vehicle,false);p.transform.localPosition=lowest+Vector3.right*((i==0?-.30f:.14f)*width);
                p.transform.localRotation=Quaternion.LookRotation(normal,up);
                var rot=new GameObject("Blade swing").transform;rot.SetParent(p.transform,false);arms[i]=rot;
                float len=Mathf.Clamp(height*1.1f,.42f,.74f);Make(rot,new Vector3(len*.25f,0,0),new Vector3(len*.5f,.016f,.017f));Make(rot,new Vector3(len*.70f,0,0),new Vector3(len*.60f,.034f,.022f));
            }
            audioSource=gameObject.AddComponent<AudioSource>();audioSource.clip=Resources.Load<AudioClip>("Audio/r_wiper");audioSource.playOnAwake=false;audioSource.spatialBlend=0;
        }
        void Make(Transform root,Vector3 position,Vector3 size){var g=GameObject.CreatePrimitive(PrimitiveType.Cube);g.transform.SetParent(root,false);g.transform.localPosition=position;g.transform.localScale=size;g.GetComponent<Renderer>().sharedMaterial=rubber;Destroy(g.GetComponent<Collider>());}
        void Update(){
            if(arms==null||NativeUpdateGate.IsBlocked)return;float dt=Time.deltaTime;
            float wet=mode==2?0:mode==1?1:env!=null&&(env.Current==IslandEnvironment.Weather.Rain||env.Current==IslandEnvironment.Weather.Snow||env.Current==IslandEnvironment.Weather.Sand)?env.Amount:0;
            if(!running){rest-=dt;if(wet>.1f&&rest<=0){phase=0;running=true;if(audioSource&&audioSource.clip)audioSource.PlayOneShot(audioSource.clip,.32f);}}
            if(running){phase+=dt;if(phase>=1.15f){phase=1.15f;running=false;rest=wet>.6f?1.2f:wet>.3f?3:5;}}
            float sweep=running?.5f-.5f*Mathf.Cos(phase/1.15f*2*Mathf.PI):0;
            foreach(var p in arms)if(p)p.localRotation=Quaternion.Euler(0,0,Mathf.Lerp(177,31,sweep));
        }
        void OnDestroy(){if(rubber)Destroy(rubber);}
    }
}
