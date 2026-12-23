using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace AmiriOffroad.Native {
    public sealed class TerrainStream : MonoBehaviour {
        const float Tile=192;
        public MapData Map {get;private set;}
        public Transform Viewer;
        Material terrain, road;
        readonly Dictionary<Vector2Int,GameObject> live=new();
        readonly HashSet<Vector2Int> wanted=new();
        readonly Queue<Vector2Int> queue=new();
        readonly HashSet<Vector2Int> pending=new();
        Task<MeshData> job; Vector2Int jobKey;
        Vector2Int center=new(int.MaxValue,int.MaxValue);
        public int Radius=3;
        sealed class MeshData { public Vector3[] V;public int[] T;public Color[] C;public Vector3[] RV,FV;public int[] RT,FT;public Color[] FC; }
        public void Init(MapData map,Material t,Material r) { Map=map;terrain=t;road=r; }
        void Update(){
            if(Map==null||Viewer==null)return;
            var p=Viewer.position;var key=new Vector2Int(Mathf.FloorToInt(p.x/Tile),Mathf.FloorToInt(p.z/Tile));
            if(key!=center||wanted.Count==0)Refresh(key);
            // Only one CPU chunk at a time; upload only one completed mesh per frame.
            if(job!=null&&job.IsCompleted){pending.Remove(jobKey);try{if(!job.IsFaulted&&wanted.Contains(jobKey)&&!live.ContainsKey(jobKey))Apply(jobKey,job.Result);else if(job.IsFaulted)Debug.LogException(job.Exception);}finally{job=null;}}
            if(job==null)while(queue.Count>0){var k=queue.Dequeue();if(!wanted.Contains(k)||live.ContainsKey(k)||!pending.Add(k))continue;jobKey=k;MapData snapshot=Map;job=Task.Run(()=>Bake(snapshot,k));break;}
        }
        public void ForceRefresh(){center=new Vector2Int(int.MaxValue,int.MaxValue);}
        void Refresh(Vector2Int k){center=k;wanted.Clear();queue.Clear();var order=new List<Vector2Int>();
            for(int z=-Radius;z<=Radius;z++)for(int x=-Radius;x<=Radius;x++){var a=k+new Vector2Int(x,z);if(!Map.Contains(a.x*Tile+Tile*.5f,a.y*Tile+Tile*.5f)&&!Map.Contains(a.x*Tile,a.y*Tile))continue;wanted.Add(a);order.Add(a);}
            order.Sort((a,b)=>((a-k).sqrMagnitude).CompareTo((b-k).sqrMagnitude));
            foreach(var a in order)if(!live.ContainsKey(a)&&!pending.Contains(a))queue.Enqueue(a);
            var remove=new List<Vector2Int>();foreach(var p in live)if(!wanted.Contains(p.Key)){Release(p.Value);remove.Add(p.Key);}foreach(var a in remove)live.Remove(a);
        }
        static MeshData Bake(MapData map,Vector2Int k){
            // Constant shared edge samples, no gaps when chunks load; road is separately detailed.
            const int n=33;var v=new Vector3[n*n];var c=new Color[v.Length];var indices=new int[(n-1)*(n-1)*6];int idx=0;
            float x0=k.x*Tile,z0=k.y*Tile;
            for(int z=0;z<n;z++)for(int x=0;x<n;x++){
                int i=z*n+x;float xx=x0+x*Tile/(n-1),zz=z0+z*Tile/(n-1),h=map.Ground(xx,zz);
                v[i]=new Vector3(xx-x0,h,zz-z0);
                float y=map.GroundNormal(xx,zz).y;
                float gr=(float)(.5+.25*Math.Sin(xx*.031+zz*.011)+.25*Math.Sin(zz*.057-xx*.021));
                Color grass=Color.Lerp(new Color(.23f,.34f,.19f),new Color(.43f,.48f,.26f),Mathf.Clamp01(y*gr+.2f));
                Color dirt=Color.Lerp(new Color(.42f,.34f,.24f),new Color(.65f,.55f,.38f),gr);
                float snow=Mathf.SmoothStep(0,1,Mathf.InverseLerp(175,270,h)*Mathf.InverseLerp(350,1100,zz));
                c[i]=Color.Lerp(Color.Lerp(grass,dirt,Mathf.Max(1-y,1-Mathf.InverseLerp(3,23,h))),new Color(.88f,.92f,.96f),snow);
                if(map.NearRoad(xx,zz,out _,out float dist)&&dist<9)c[i]=Color.Lerp(c[i],new Color(.63f,.52f,.37f),.5f);
            }
            for(int z=0;z<n-1;z++)for(int x=0;x<n-1;x++){int a=z*n+x,b=a+n;indices[idx++]=a;indices[idx++]=b;indices[idx++]=a+1;indices[idx++]=a+1;indices[idx++]=b;indices[idx++]=b+1;}
            var rv=new List<Vector3>();var rt=new List<int>();
            foreach(int i in map.RoadSegmentsIn(k.x,k.y,Tile)){
                Vector3 a=map.Route[i],b=map.Route[i+1];Vector3 forward=(b-a);forward.y=0;
                if(forward.sqrMagnitude<.001f)continue;
                Vector3 s=Vector3.Cross(Vector3.up,forward.normalized)*3.5f;
                var o=new Vector3(x0,0,z0);int j=rv.Count;
                rv.Add(a-s-o+Vector3.up*.06f);rv.Add(a+s-o+Vector3.up*.06f);rv.Add(b-s-o+Vector3.up*.06f);rv.Add(b+s-o+Vector3.up*.06f);
                rt.AddRange(new[]{j,j+2,j+1,j+1,j+2,j+3});
            }
            // Deterministic, low-poly conifers with one combined mesh per tile rather than hundreds of GameObjects.
            var fv=new List<Vector3>();var ft=new List<int>();var fc=new List<Color>();
            int seed=unchecked(k.x*73856093^k.y*19349663^1987);var rand=new System.Random(seed);
            for(int nTree=0;nTree<100;nTree++){
                float xx=x0+(float)rand.NextDouble()*Tile,zz=z0+(float)rand.NextDouble()*Tile;
                float h=map.Ground(xx,zz);
                if(zz< -1150||zz>1250||h<22||h>195||map.GroundNormal(xx,zz).y<.8f)continue;
                if(map.NearRoad(xx,zz,out _,out float d)&&d<13)continue;
                if(Mathf.Abs(xx)<35&&Mathf.Abs(zz+1900)<40)continue;
                float sz=3.8f+(float)rand.NextDouble()*4.5f;
                Vector3 basePos=new Vector3(xx-x0,h-.15f,zz-z0);
                if(h<40&&rand.NextDouble()<.5)continue;
                Cone(fv,ft,fc,basePos,.21f,sz*.6f,new Color(.31f,.22f,.14f));
                Cone(fv,ft,fc,basePos+Vector3.up*sz*.20f,sz*.24f,sz*.63f,new Color(.13f,.24f,.14f));
                Cone(fv,ft,fc,basePos+Vector3.up*sz*.42f,sz*.17f,sz*.61f,new Color(.19f,.31f,.18f));
            }
            return new MeshData{V=v,C=c,T=indices,RV=rv.ToArray(),RT=rt.ToArray(),FV=fv.ToArray(),FT=ft.ToArray(),FC=fc.ToArray()};
        }
        static void Cone(List<Vector3> v,List<int> t,List<Color> c,Vector3 at,float radius,float height,Color color){
            int j=v.Count;const int faces=6;
            for(int i=0;i<faces;i++){float a=i*Mathf.PI*2/faces;v.Add(at+new Vector3((float)Math.Cos(a)*radius,0,(float)Math.Sin(a)*radius));c.Add(color);}
            v.Add(at+Vector3.up*height);c.Add(color);for(int i=0;i<faces;i++){t.Add(j+i);t.Add(j+faces);t.Add(j+(i+1)%faces);}
        }
        void Apply(Vector2Int k,MeshData d){
            var tile=new GameObject("Terrain "+k);tile.transform.SetParent(transform,false);tile.transform.position=new Vector3(k.x*Tile,0,k.y*Tile);
            Make(tile,d.V,d.T,d.C,terrain);if(d.RV.Length>0){var r=new GameObject("Road");r.transform.SetParent(tile.transform,false);Make(r,d.RV,d.RT,null,road);}
            if(d.FV.Length>0){var f=new GameObject("Combined woodland");f.transform.SetParent(tile.transform,false);Make(f,d.FV,d.FT,d.FC,terrain);}
            live[k]=tile;
        }
        static void Make(GameObject go,Vector3[] v,int[] t,Color[] c,Material mat){
            var m=new Mesh();m.name=go.name;m.vertices=v;m.triangles=t;if(c!=null)m.colors=c; m.RecalculateNormals();m.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh=m;go.AddComponent<MeshRenderer>().sharedMaterial=mat;
        }
        public bool ReadyAt(Vector3 p)=>live.ContainsKey(new Vector2Int(Mathf.FloorToInt(p.x/Tile),Mathf.FloorToInt(p.z/Tile)));
        public int Loaded=>live.Count;
        static void Release(GameObject go){foreach(var f in go.GetComponentsInChildren<MeshFilter>())if(f.sharedMesh)Destroy(f.sharedMesh);Destroy(go);}
        void OnDestroy(){foreach(var go in live.Values)if(go)Release(go);live.Clear();}
    }
}
