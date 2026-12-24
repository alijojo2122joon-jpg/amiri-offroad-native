using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
namespace AmiriOffroad.Native {
    // Optional high-graphics silhouette made from the existing island DEM.
    // Coarse mesh is one draw call, no new region or collision terrain.
    public sealed class DistantIsland:MonoBehaviour{
        const float Tile=192,Grid=48;const int Radius=7,Inner=2,N=(Radius*2+1)*4+1;
        MapData map;Transform viewer;MeshFilter filter;MeshRenderer display;Mesh mesh;
        Vector2Int center=new(int.MaxValue,int.MaxValue),jobCenter;Task<Data> job;
        sealed class Data{public Vector3[] vertices,normals;public Color[] colors;public int[] triangles;}
        public void Init(MapData source,Transform player,Material terrain){map=source;viewer=player;filter=gameObject.AddComponent<MeshFilter>();display=gameObject.AddComponent<MeshRenderer>();display.sharedMaterial=terrain;display.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;display.receiveShadows=false;display.enabled=false;}
        public void SetVisible(bool visible){if(display)display.enabled=visible;enabled=visible;if(!visible&&mesh){Destroy(mesh);mesh=null;filter.sharedMesh=null;center=new Vector2Int(int.MaxValue,int.MaxValue);}}
        void Update(){
            if(map==null||!viewer)return;var p=viewer.position;var k=new Vector2Int(Mathf.FloorToInt(p.x/Tile),Mathf.FloorToInt(p.z/Tile));
            if(job!=null&&job.IsCompleted){
                try{if(!job.IsFaulted&&jobCenter==k){var d=job.Result;var m=new Mesh{name="Distant island horizon"};m.vertices=d.vertices;m.normals=d.normals;m.colors=d.colors;m.triangles=d.triangles;m.RecalculateBounds();m.UploadMeshData(true);var old=mesh;mesh=m;filter.sharedMesh=m;if(old)Destroy(old);center=k;}}
                finally{job=null;}
            }
            if(job==null&&k!=center){jobCenter=k;MapData snapshot=map;job=Task.Run(()=>Bake(snapshot,k));}
        }
        static Data Bake(MapData map,Vector2Int k){
            const int Pad=N+2;float x0=(k.x-Radius)*Tile,z0=(k.y-Radius)*Tile;
            var packed=new float[Pad*Pad];for(int j=0;j<Pad;j++)for(int i=0;i<Pad;i++)packed[j*Pad+i]=map.RawHeight(x0+(i-1)*Grid,z0+(j-1)*Grid);
            var v=new Vector3[N*N];var normals=new Vector3[v.Length];var colors=new Color[v.Length];var tri=new List<int>(N*N*6);
            for(int j=0;j<N;j++)for(int i=0;i<N;i++){
                int a=j*N+i,b=(j+1)*Pad+i+1;float x=x0+i*Grid,z=z0+j*Grid,h=packed[b];
                // Keep the low-detail overlap slightly below the near terrain.
                v[a]=new Vector3(x,h-1.3f,z);normals[a]=new Vector3(packed[b-1]-packed[b+1],2*Grid,packed[b-Pad]-packed[b+Pad]).normalized;
                float n=normals[a].y;float snow=Mathf.SmoothStep(0,1,Mathf.InverseLerp(175,270,h)*Mathf.InverseLerp(350,1100,z));
                var c=Color.Lerp(new Color(.29f,.35f,.24f),new Color(.50f,.43f,.33f),Mathf.Clamp01(1-n));c=Color.Lerp(c,new Color(.81f,.85f,.88f),snow);c.a=0;colors[a]=c;
            }
            for(int j=0;j<N-1;j++)for(int i=0;i<N-1;i++){
                float x=x0+(i+.5f)*Grid,z=z0+(j+.5f)*Grid;
                // Near radius3 remains authoritative with a 1-tile overlap,
                // never draw the low-detail mesh underneath the player.
                if(Mathf.Abs(x-(k.x+.5f)*Tile)<(Inner+.5f)*Tile&&Mathf.Abs(z-(k.y+.5f)*Tile)<(Inner+.5f)*Tile)continue;
                if(!map.Contains(x,z)||map.RawHeight(x,z)<-.8f)continue;
                int a=j*N+i,b=a+N;tri.Add(a);tri.Add(b);tri.Add(a+1);tri.Add(a+1);tri.Add(b);tri.Add(b+1);
            }
            return new Data{vertices=v,normals=normals,colors=colors,triangles=tri.ToArray()};
        }
        void OnDestroy(){if(mesh)Destroy(mesh);}
    }
}
