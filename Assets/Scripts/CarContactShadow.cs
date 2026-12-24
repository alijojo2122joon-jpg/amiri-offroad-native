using UnityEngine;
namespace AmiriOffroad.Native {
    // One small mesh / one draw: a compact underbody shadow and a softer,
    // sun-direction cast silhouette. Both conform to the rendered height surface.
    public sealed class CarContactShadow : MonoBehaviour {
        const int N=7,Sheet=N*N;readonly Vector3[] vertices=new Vector3[Sheet*2];readonly Color[] colors=new Color[Sheet*2];
        Mesh mesh;MeshRenderer display;MapData map;TerrainStream stream;Transform car;VehicleMotor motor;Vector3 lastPosition=new(float.MaxValue,0,0),lastSun;
        Quaternion lastRotation;float lastStrength=-1,lastSnow=-1,nextSnowRefresh;
        public void Init(MapData data,Transform vehicle,Material material,TerrainStream terrain=null){
            map=data;car=vehicle;motor=car.GetComponent<VehicleMotor>();stream=terrain;
            var uv=new Vector2[Sheet*2];var triangles=new int[(N-1)*(N-1)*12];int j=0;
            for(int sheet=0;sheet<2;sheet++){
                int off=sheet*Sheet;
                for(int z=0;z<N;z++)for(int x=0;x<N;x++)uv[off+z*N+x]=new Vector2(x/(N-1f),z/(N-1f));
                for(int z=0;z<N-1;z++)for(int x=0;x<N-1;x++){int a=off+z*N+x,b=a+N;triangles[j++]=a;triangles[j++]=b;triangles[j++]=a+1;triangles[j++]=a+1;triangles[j++]=b;triangles[j++]=b+1;}
            }
            mesh=new Mesh{name="Directional Cruiser terrain shadow"};mesh.MarkDynamic();mesh.vertices=vertices;mesh.uv=uv;mesh.triangles=triangles;
            var mr=GetComponent<MeshRenderer>();display=mr;GetComponent<MeshFilter>().sharedMesh=mesh;mr.sharedMaterial=material;mr.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;mr.receiveShadows=false;
        }
        float Surface(float x,float z){
            if(motor&&motor.Sky){if(motor.Sky.Sample(x,z,out float skyH,out _))return skyH;return car.position.y;}
            if(motor&&motor.Snow&&motor.Snow.TryVisibleHeight(x,z,out float h))return h;
            return stream?stream.PhysicalHeight(x,z):TerrainStream.VisualHeight(map,x,z);
        }
        void LateUpdate(){
            if(!car||mesh==null)return;Vector3 p=car.position;if(motor&&motor.Sky&&display){display.enabled=motor.Sky.Sample(p.x,p.z,out _,out _);if(!display.enabled)return;}
            var light=RenderSettings.sun;Vector3 direction=light?-light.transform.forward:Vector3.up;
            float strength=light?Mathf.Clamp01(light.intensity)*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.03f,.20f,direction.y)):0;
            float snow=motor&&motor.Snow?motor.Snow.Depth:0;
            bool refreshSnow=snow>.02f&&Time.unscaledTime>=nextSnowRefresh;
            if(refreshSnow)nextSnowRefresh=Time.unscaledTime+.25f;
            if(!refreshSnow&&Mathf.Abs(lastSnow-snow)<.008f&&(p-lastPosition).sqrMagnitude<.0009f&&Quaternion.Angle(lastRotation,car.rotation)<.5f&&Vector3.Angle(lastSun,direction)<.8f&&Mathf.Abs(lastStrength-strength)<.04f)return;
            lastPosition=p;lastRotation=car.rotation;lastSun=direction;lastStrength=strength;lastSnow=snow;
            transform.position=new Vector3(p.x,0,p.z);
            var forward=Vector3.ProjectOnPlane(car.forward,Vector3.up).normalized;if(forward.sqrMagnitude<.1f)forward=Vector3.forward;
            var right=Vector3.Cross(Vector3.up,forward);
            Vector3 cast=Vector3.ProjectOnPlane(-direction,Vector3.up);
            // Approximate sun projection of the 1.65m tall cabin. Bound at low sun angles
            // to avoid enormous triangles near sunset, use soft edges rather than an abrupt box.
            cast*=Mathf.Min(4.5f,1.35f/Mathf.Max(.20f,direction.y)); 
            Vector3 center=transform.position;
            for(int z=0;z<N;z++)for(int x=0;x<N;x++){
                int idx=z*N+x;float u=x/(N-1f)-.5f,v=z/(N-1f)-.5f;
                Vector3 contact=right*(u*3.1f)+forward*(v*5.7f);
                contact.y=Surface(center.x+contact.x,center.z+contact.z)+.037f;vertices[idx]=contact;
                float contactAlpha=motor&&motor.Sky&&!motor.Sky.Sample(center.x+contact.x,center.z+contact.z,out _,out _)?0:Mathf.Lerp(.30f,.58f,strength);colors[idx]=new Color(0,0,0,contactAlpha);
                // Extend approximate cast footprint along light direction; retain centre orientation.
                Vector3 projected=right*(u*3.75f)+forward*(v*6.7f)+cast*.70f+cast*(u*Vector3.Dot(right,cast.normalized)+v*Vector3.Dot(forward,cast.normalized));
                projected.y=Surface(center.x+projected.x,center.z+projected.z)+.046f;vertices[Sheet+idx]=projected;
                float projectedAlpha=motor&&motor.Sky&&!motor.Sky.Sample(center.x+projected.x,center.z+projected.z,out _,out _)?0:.32f*strength;colors[Sheet+idx]=new Color(0,0,0,projectedAlpha);
            }
            mesh.vertices=vertices;mesh.colors=colors;mesh.RecalculateBounds();
        }
        void OnDestroy(){if(mesh)Destroy(mesh);}
    }
}
