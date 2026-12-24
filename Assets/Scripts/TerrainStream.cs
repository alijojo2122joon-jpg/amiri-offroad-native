using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace AmiriOffroad.Native {
    public sealed class TerrainStream : MonoBehaviour {
        const float Tile=192;
        public const float Grid=6f;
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
        sealed class MeshData { public Vector3[] V;public int[] T;public Color[] C;public Vector3[] RV,FV;public Vector2[] RUV;public int[] RT,FT;public Color[] FC; }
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
                Color grass=Color.Lerp(new Color(.19f,.30f,.15f),new Color(.48f,.54f,.28f),Mathf.Clamp01(y*gr+.2f));
                Color dirt=Color.Lerp(new Color(.39f,.31f,.21f),new Color(.66f,.53f,.36f),gr);
                float snow=Mathf.SmoothStep(0,1,Mathf.InverseLerp(175,270,h)*Mathf.InverseLerp(350,1100,zz));
                c[i]=Color.Lerp(Color.Lerp(grass,dirt,Mathf.Max(1-y,1-Mathf.InverseLerp(3,23,h))),new Color(.88f,.92f,.96f),snow);
                if(map.NearRoad(xx,zz,out _,out float dist)&&dist<9)c[i]=Color.Lerp(c[i],new Color(.63f,.52f,.37f),.5f);
            }
            for(int z=0;z<n-1;z++)for(int x=0;x<n-1;x++){int a=z*n+x,b=a+n;indices[idx++]=a;indices[idx++]=b;indices[idx++]=a+1;indices[idx++]=a+1;indices[idx++]=b;indices[idx++]=b+1;}
            var rv=new List<Vector3>();var rt=new List<int>();var uv=new List<Vector2>();
            foreach(int i in map.RoadSegmentsIn(k.x,k.y,Tile)){
                Vector3 a=map.Route[i],b=map.Route[i+1];Vector3 forward=(b-a);forward.y=0;
                if(forward.sqrMagnitude<.001f)continue;
                Vector3 sa=RoadSide(map,i),sb=RoadSide(map,i+1);
                var o=new Vector3(x0,0,z0);int j=rv.Count;
                rv.Add(OnRoadSurface(map,a-sa)-o);rv.Add(OnRoadSurface(map,a+sa)-o);
                rv.Add(OnRoadSurface(map,b-sb)-o);rv.Add(OnRoadSurface(map,b+sb)-o);
                rt.AddRange(new[]{j,j+2,j+1,j+1,j+2,j+3});uv.AddRange(new[]{new Vector2(0,0),new Vector2(1,0),new Vector2(0,1),new Vector2(1,1)});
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
                float sz=4.2f+(float)rand.NextDouble()*5.6f;
                float shade=1f+Mathf.Sin(xx*13.2f+zz*9.7f)*.17f;
                Vector3 basePos=new Vector3(xx-x0,h-.15f,zz-z0);
                if(h<40&&rand.NextDouble()<.5)continue;
                Cone(fv,ft,fc,basePos,.18f,sz*.55f,new Color(.32f,.22f,.14f));
                Cone(fv,ft,fc,basePos+Vector3.up*sz*.19f,sz*.23f,sz*.53f,new Color(.14f,.25f,.15f)*shade);
                Cone(fv,ft,fc,basePos+Vector3.up*sz*.36f,sz*.18f,sz*.50f,new Color(.16f,.29f,.17f)*shade);
                Cone(fv,ft,fc,basePos+Vector3.up*sz*.58f,sz*.125f,sz*.45f,new Color(.19f,.32f,.18f)*shade);
            }
            return new MeshData{V=v,C=c,T=indices,RV=rv.ToArray(),RT=rt.ToArray(),RUV=uv.ToArray(),FV=fv.ToArray(),FT=ft.ToArray(),FC=fc.ToArray()};
        }
        // Share mitered endpoints between consecutive road segments; no triangular cracks on turns.
        static Vector3 RoadSide(MapData map,int i){
            Vector3 p=map.Route[i],inDir=Vector3.zero,outDir=Vector3.zero;
            if(i>0&&MapData.Valid(map.Route[i-1])){inDir=p-map.Route[i-1];inDir.y=0;inDir=inDir.normalized;}
            if(i+1<map.Route.Length&&MapData.Valid(map.Route[i+1])){outDir=map.Route[i+1]-p;outDir.y=0;outDir=outDir.normalized;}
            if(inDir.sqrMagnitude<.5f)inDir=outDir;if(outDir.sqrMagnitude<.5f)outDir=inDir;
            Vector3 tangent=(inDir+outDir).normalized;if(tangent.sqrMagnitude<.5f)tangent=outDir;
            Vector3 side=Vector3.Cross(Vector3.up,tangent).normalized;
            float width=3.5f/Mathf.Max(.65f,Mathf.Abs(Vector3.Dot(side,Vector3.Cross(Vector3.up,outDir))));return side*width;
        }
        // Sample the exact rendered terrain triangles, rather than raw route heights.
        public static float VisualHeight(MapData map,float x,float z){
            float x0=Mathf.Floor(x/Grid)*Grid,z0=Mathf.Floor(z/Grid)*Grid,u=(x-x0)/Grid,v=(z-z0)/Grid;
            float a=map.Ground(x0,z0),b=map.Ground(x0,z0+Grid),c=map.Ground(x0+Grid,z0),d=map.Ground(x0+Grid,z0+Grid);
            return u+v<=1?a+(c-a)*u+(b-a)*v:d+(b-d)*(1-u)+(c-d)*(1-v);
        }
        static Vector3 OnRoadSurface(MapData map,Vector3 p){p.y=VisualHeight(map,p.x,p.z)+.13f;return p;}
        static void Cone(List<Vector3> v,List<int> t,List<Color> c,Vector3 at,float radius,float height,Color color){
            color.a=0;int j=v.Count;const int faces=8;float yaw=Mathf.Sin(at.x*14.7f+at.z*3.1f)*Mathf.PI;
            for(int i=0;i<faces;i++){float a=yaw+i*Mathf.PI*2/faces;float r=radius*(.91f+.09f*Mathf.Cos(i*2.7f+yaw));v.Add(at+new Vector3((float)Math.Cos(a)*r,0,(float)Math.Sin(a)*r));c.Add(color);}
            v.Add(at+Vector3.up*height);c.Add(color);for(int i=0;i<faces;i++){t.Add(j+i);t.Add(j+faces);t.Add(j+(i+1)%faces);}
        }
        void Apply(Vector2Int k,MeshData d){
            var tile=new GameObject("Terrain "+k);tile.transform.SetParent(transform,false);tile.transform.position=new Vector3(k.x*Tile,0,k.y*Tile);
            Make(tile,d.V,d.T,d.C,terrain);if(d.RV.Length>0){var r=new GameObject("Road");r.transform.SetParent(tile.transform,false);Make(r,d.RV,d.RT,null,road,d.RUV);}
            if(d.FV.Length>0){var f=new GameObject("Combined woodland");f.transform.SetParent(tile.transform,false);Make(f,d.FV,d.FT,d.FC,terrain);}
            live[k]=tile;
        }
        static void Make(GameObject go,Vector3[] v,int[] t,Color[] c,Material mat,Vector2[] uv=null){
            var m=new Mesh();m.name=go.name;m.vertices=v;m.triangles=t;if(uv!=null)m.uv=uv;if(c!=null)m.colors=c; m.RecalculateNormals();m.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh=m;go.AddComponent<MeshRenderer>().sharedMaterial=mat;
        }
        public bool ReadyAt(Vector3 p)=>live.ContainsKey(new Vector2Int(Mathf.FloorToInt(p.x/Tile),Mathf.FloorToInt(p.z/Tile)));
        public int Loaded=>live.Count;
        static void Release(GameObject go){foreach(var f in go.GetComponentsInChildren<MeshFilter>())if(f.sharedMesh)Destroy(f.sharedMesh);Destroy(go);}
        void OnDestroy(){foreach(var go in live.Values)if(go)Release(go);live.Clear();}
    }
}

