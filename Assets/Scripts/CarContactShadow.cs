using UnityEngine;
namespace AmiriOffroad.Native {
    // Lightweight terrain-following contact shadow, consistent on low-end Android.
    public sealed class CarContactShadow : MonoBehaviour {
        const int N=7;readonly Vector3[] vertices=new Vector3[N*N];Mesh mesh;MapData map;TerrainStream stream;Transform car;Vector3 lastPosition=new(float.MaxValue,0,0);Quaternion lastRotation;
        public void Init(MapData data,Transform vehicle,Material material,TerrainStream terrain=null){
            map=data;car=vehicle;stream=terrain;var uv=new Vector2[N*N];var triangles=new int[(N-1)*(N-1)*6];int j=0;
            for(int z=0;z<N;z++)for(int x=0;x<N;x++)uv[z*N+x]=new Vector2(x/(N-1f),z/(N-1f));
            for(int z=0;z<N-1;z++)for(int x=0;x<N-1;x++){int a=z*N+x,b=a+N;triangles[j++]=a;triangles[j++]=b;triangles[j++]=a+1;triangles[j++]=a+1;triangles[j++]=b;triangles[j++]=b+1;}
            mesh=new Mesh{name="Car contact shadow"};mesh.MarkDynamic();mesh.vertices=vertices;mesh.uv=uv;mesh.triangles=triangles;
            GetComponent<MeshFilter>().sharedMesh=mesh;GetComponent<MeshRenderer>().sharedMaterial=material;
            GetComponent<MeshRenderer>().shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        void LateUpdate(){
            if(!car||mesh==null)return;Vector3 p=car.position;if((p-lastPosition).sqrMagnitude<.0009f&&Quaternion.Angle(lastRotation,car.rotation)<.5f)return;lastPosition=p;lastRotation=car.rotation;transform.position=new Vector3(p.x,0,p.z);
            var forward=Vector3.ProjectOnPlane(car.forward,Vector3.up).normalized;if(forward.sqrMagnitude<.1f)forward=Vector3.forward;
            var right=Vector3.Cross(Vector3.up,forward);Vector3 center=transform.position;
            for(int z=0;z<N;z++)for(int x=0;x<N;x++){
                Vector3 v=right*((x/(N-1f)-.5f)*3.6f)+forward*((z/(N-1f)-.5f)*6.6f);
                v.y=(stream?stream.PhysicalHeight(center.x+v.x,center.z+v.z):TerrainStream.VisualHeight(map,center.x+v.x,center.z+v.z))+.035f;vertices[z*N+x]=v;
            }
            mesh.vertices=vertices;mesh.RecalculateBounds();
        }
        void OnDestroy(){if(mesh)Destroy(mesh);}
    }
}
