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
        Material terrain, road, woodland;
        readonly Dictionary<Vector2Int,GameObject> live=new();
        readonly Dictionary<Vector2Int,List<Obstacle>> obstacles=new();sealed class SurfaceTile{public float[] Heights;public int N;}readonly Dictionary<Vector2Int,SurfaceTile> surfaceHeights=new();readonly Dictionary<Vector2Int,Texture2D> roadMasks=new();
        public struct Obstacle {public Vector2 Position;public float Radius;public Obstacle(float x,float z,float radius){Position=new Vector2(x,z);Radius=radius;}}
        readonly HashSet<Vector2Int> wanted=new();
        readonly Queue<Vector2Int> queue=new();
        readonly HashSet<Vector2Int> pending=new();readonly List<Vector2Int> order=new(),remove=new();
        Task<MeshData> job; Vector2Int jobKey;
        Vector2Int center=new(int.MaxValue,int.MaxValue);
        public int Radius=3;
        sealed class MeshData { public Vector3[] V,Normals;public float[] Heights;public int N;public byte[] RoadMask;public Vector2[] UV;public int[] T;public Color[] C;public Vector3[] FV;public int[] FT;public Color[] FC;public List<Obstacle> O;public WoodlandCards W;public Vector3[] PV;public int[] PT;public Color[] PC; }
        public void Init(MapData map,Material t,Material r) { Map=map;terrain=t;road=r;woodland=Resources.Load<Material>("Materials/OriginalWoodland"); }
        void Update(){
            if(Map==null||Viewer==null)return;
            var p=Viewer.position;var key=new Vector2Int(Mathf.FloorToInt(p.x/Tile),Mathf.FloorToInt(p.z/Tile));
            if(key!=center||wanted.Count==0)Refresh(key);
            // Only one CPU chunk at a time; upload only one completed mesh per frame.
            if(job!=null&&job.IsCompleted){pending.Remove(jobKey);try{if(!job.IsFaulted&&wanted.Contains(jobKey)&&!live.ContainsKey(jobKey))Apply(jobKey,job.Result);else if(job.IsFaulted)Debug.LogException(job.Exception);}finally{job=null;}}
            if(job==null)while(queue.Count>0){var k=queue.Dequeue();if(!wanted.Contains(k)||live.ContainsKey(k)||!pending.Add(k))continue;jobKey=k;MapData snapshot=Map;job=Task.Run(()=>Bake(snapshot,k));break;}
        }
        public void ForceRefresh(){center=new Vector2Int(int.MaxValue,int.MaxValue);}
        void Refresh(Vector2Int k){center=k;wanted.Clear();queue.Clear();order.Clear();
            for(int z=-Radius;z<=Radius;z++)for(int x=-Radius;x<=Radius;x++){var a=k+new Vector2Int(x,z);if(!Map.Contains(a.x*Tile+Tile*.5f,a.y*Tile+Tile*.5f)&&!Map.Contains(a.x*Tile,a.y*Tile))continue;wanted.Add(a);order.Add(a);}
            order.Sort((a,b)=>((a-k).sqrMagnitude).CompareTo((b-k).sqrMagnitude));
            foreach(var a in order)if(!live.ContainsKey(a)&&!pending.Contains(a))queue.Enqueue(a);
            remove.Clear();foreach(var p in live)if(!wanted.Contains(p.Key)){Release(p.Value);remove.Add(p.Key);}foreach(var a in remove){live.Remove(a);obstacles.Remove(a);surfaceHeights.Remove(a);if(roadMasks.TryGetValue(a,out var mask)){Destroy(mask);roadMasks.Remove(a);}}foreach(var pair in live)UpdateWoodlandLod(pair.Key,pair.Value);
        }
        static MeshData Bake(MapData map,Vector2Int k){
            // Constant shared edge samples, no gaps when chunks load; road is separately detailed.
            byte[] mask=BakeRoadMask(map,k);float x0=k.x*Tile,z0=k.y*Tile;
            // Fine geometry only where rough road tiles actually need it.
            // Regular terrain stays at the proven 6m budget.
            bool fine=false;
            if(mask!=null){
                for(int iz=0;iz<8&&!fine;iz++)for(int ix=0;ix<8&&!fine;ix++){
                    float xx=x0+ix*24+12,zz=z0+iz*24+12;
                    if(map.GroundNormal(xx,zz).y<.82f)fine=true;
                }
            }
            int n=fine?65:33,pad=n+2;float step=Tile/(n-1);
            var v=new Vector3[n*n];var normals=new Vector3[v.Length];var elevation=new float[v.Length];var surfaceUV=new Vector2[v.Length];var c=new Color[v.Length];var indices=new int[(n-1)*(n-1)*6];int idx=0;
            // Sample a padded shared grid once. Adjacent chunks compute identical
            // edge normals, and baking no longer queries the DEM 5 times per vertex.
            var heights=new float[pad*pad];
            for(int z=0;z<pad;z++)for(int x=0;x<pad;x++)heights[z*pad+x]=map.Ground(x0+(x-1)*step,z0+(z-1)*step);
            for(int z=0;z<n;z++)for(int x=0;x<n;x++){
                int i=z*n+x,pi=(z+1)*pad+x+1;float xx=x0+x*step,zz=z0+z*step,h=heights[pi];
                // High/low tile edges are stitched at the shared 6m anchors.
                // Odd 3m edge points lie exactly on the neighbouring 6m edge.
                if(fine&&(x==0||x==n-1)&&(z&1)==1)h=(heights[pi-pad]+heights[pi+pad])*.5f;
                if(fine&&(z==0||z==n-1)&&(x&1)==1)h=(heights[pi-1]+heights[pi+1])*.5f;
                v[i]=new Vector3(xx-x0,h,zz-z0);elevation[i]=h;surfaceUV[i]=new Vector2(x/(n-1f),z/(n-1f));
                normals[i]=new Vector3(heights[pi-1]-heights[pi+1],2*step,heights[pi-pad]-heights[pi+pad]).normalized;float y=normals[i].y;
                float gr=(float)(.5+.25*Math.Sin(xx*.031+zz*.011)+.25*Math.Sin(zz*.057-xx*.021));
                Color grass=Color.Lerp(new Color(.19f,.30f,.15f),new Color(.48f,.54f,.28f),Mathf.Clamp01(y*gr+.2f));
                Color dirt=Color.Lerp(new Color(.39f,.31f,.21f),new Color(.66f,.53f,.36f),gr);
                float snow=Mathf.SmoothStep(0,1,Mathf.InverseLerp(175,270,h)*Mathf.InverseLerp(350,1100,zz));
                c[i]=Color.Lerp(Color.Lerp(grass,dirt,Mathf.Max(1-y,1-Mathf.InverseLerp(3,23,h))),new Color(.88f,.92f,.96f),snow);
                if(map.NearRoad(xx,zz,out float roadHeight,out float dist)&&dist<MapData.RoadHalfWidth(roadHeight,zz)+1.2f)c[i]=Color.Lerp(c[i],new Color(.63f,.52f,.37f),.5f);
            }
            for(int z=0;z<n-1;z++)for(int x=0;x<n-1;x++){int a=z*n+x,b=a+n;indices[idx++]=a;indices[idx++]=b;indices[idx++]=a+1;indices[idx++]=a+1;indices[idx++]=b;indices[idx++]=b+1;}
            // Road is now painted onto the SAME mesh that supports the car;
            // no overlapping ribbon triangle can penetrate the terrain.
            // Port the original island's seeded 256 m vegetation placement and
            // species/density tables. Render as combined mobile-friendly geometry.
            var fv=new List<Vector3>();var ft=new List<int>();var fc=new List<Color>();var obs=new List<Obstacle>();
            var wood=new WoodlandCards();var pv=new List<Vector3>();var pt=new List<int>();var pc=new List<Color>();IslandVegetation.Bake(map,x0,z0,Tile,fv,ft,fc,obs,wood,pv,pt,pc);
            return new MeshData{V=v,Normals=normals,Heights=elevation,N=n,UV=surfaceUV,RoadMask=mask,C=c,T=indices,FV=fv.ToArray(),FT=ft.ToArray(),FC=fc.ToArray(),O=obs,W=wood,PV=pv.ToArray(),PT=pt.ToArray(),PC=pc.ToArray()};
        }
        const int MaskInner=192,MaskSize=194;
        static byte[] BakeRoadMask(MapData map,Vector2Int k){
            byte[] result=null;float x0=k.x*Tile,z0=k.y*Tile,pixel=Tile/MaskInner;
            // Adjacent segment midpoints must be included, so mask edges
            // remain consistent when a trail crosses a tile boundary.
            for(int dz=-1;dz<=1;dz++)for(int dx=-1;dx<=1;dx++){
                foreach(int i in map.RoadSegmentsIn(k.x+dx,k.y+dz,Tile)){
                    Vector3 a=map.Route[i],b=map.Route[i+1];float ax=a.x-x0,az=a.z-z0,bx=b.x-x0,bz=b.z-z0;
                    const float maxWidth=3.2f;float width=maxWidth;
                    if(Mathf.Max(ax,bx)<-width||Mathf.Min(ax,bx)>Tile+width||Mathf.Max(az,bz)<-width||Mathf.Min(az,bz)>Tile+width)continue;
                    float vx=bx-ax,vz=bz-az,len=vx*vx+vz*vz;
                    if(len<.0001f)continue;
                    int minX=Mathf.Clamp(Mathf.FloorToInt((Mathf.Min(ax,bx)-width)/pixel)+1,0,MaskSize-1),maxX=Mathf.Clamp(Mathf.CeilToInt((Mathf.Max(ax,bx)+width)/pixel)+1,0,MaskSize-1);
                    int minZ=Mathf.Clamp(Mathf.FloorToInt((Mathf.Min(az,bz)-width)/pixel)+1,0,MaskSize-1),maxZ=Mathf.Clamp(Mathf.CeilToInt((Mathf.Max(az,bz)+width)/pixel)+1,0,MaskSize-1);
                    if(result==null)result=new byte[MaskSize*MaskSize];
                    for(int y=minZ;y<=maxZ;y++)for(int x=minX;x<=maxX;x++){
                        float px=(x-.5f)*pixel,pz=(y-.5f)*pixel,t=Mathf.Clamp01(((px-ax)*vx+(pz-az)*vz)/len);
                        float rx=px-(ax+t*vx),rz=pz-(az+t*vz);float d2=rx*rx+rz*rz;float localWidth=MapData.RoadHalfWidth(Mathf.Lerp(a.y,b.y,t),z0+az+t*vz);if(d2>localWidth*localWidth)continue;
                        byte value=(byte)Mathf.RoundToInt(255*Mathf.Clamp01(1-Mathf.Sqrt(d2)/localWidth));
                        int q=y*MaskSize+x;if(value>result[q])result[q]=value;
                    }
                }
            }
            return result;
        }
        Texture2D MakeRoadMask(byte[] raw){
            if(raw==null)return null;bool r8=SystemInfo.SupportsTextureFormat(TextureFormat.R8);
            var mask=new Texture2D(MaskSize,MaskSize,r8?TextureFormat.R8:TextureFormat.RGBA32,false,true){name="Terrain road mask",filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
            if(r8)mask.LoadRawTextureData(raw);
            else{var pixels=new Color32[raw.Length];for(int i=0;i<raw.Length;i++)pixels[i]=new Color32(raw[i],raw[i],raw[i],255);mask.SetPixels32(pixels);}
            mask.Apply(false,true);return mask;
        }
        public float PhysicalHeight(float x,float z){
            var key=new Vector2Int(Mathf.FloorToInt(x/Tile),Mathf.FloorToInt(z/Tile));
            if(!surfaceHeights.TryGetValue(key,out var tile))return VisualHeight(Map,x,z);
            float[] h=tile.Heights;int n=tile.N;float grid=Tile/(n-1);float fx=Mathf.Clamp((x-key.x*Tile)/grid,0,n-1.0001f),fz=Mathf.Clamp((z-key.y*Tile)/grid,0,n-1.0001f);
            int ix=Mathf.FloorToInt(fx),iz=Mathf.FloorToInt(fz);float u=fx-ix,v=fz-iz;int i=iz*n+ix;
            float a=h[i],b=h[i+n],c=h[i+1],d=h[i+n+1];
            return u+v<=1?a+(c-a)*u+(b-a)*v:d+(b-d)*(1-u)+(c-d)*(1-v);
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
            Make(tile,d.V,d.T,d.C,terrain,d.UV,d.Normals);var mask=MakeRoadMask(d.RoadMask);if(mask){var block=new MaterialPropertyBlock();block.SetTexture("_RoadMask",mask);tile.GetComponent<MeshRenderer>().SetPropertyBlock(block);roadMasks[k]=mask;}surfaceHeights[k]=new SurfaceTile{Heights=d.Heights,N=d.N};
            if(d.FV.Length>0){var f=new GameObject("Combined woodland");f.transform.SetParent(tile.transform,false);Make(f,d.FV,d.FT,d.FC,terrain);}
            if(woodland&&d.W.Vertices.Count>0){var f=new GameObject("Original textured crowns");f.transform.SetParent(tile.transform,false);var mesh=new Mesh{name=f.name};
                if(d.W.Vertices.Count>65535)mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
                mesh.SetVertices(d.W.Vertices);mesh.SetTriangles(d.W.Indices,0);mesh.SetNormals(d.W.Normals);mesh.SetUVs(0,d.W.UV);mesh.SetColors(d.W.Colors);mesh.RecalculateBounds();mesh.UploadMeshData(true);
                f.AddComponent<MeshFilter>().sharedMesh=mesh;f.AddComponent<MeshRenderer>().sharedMaterial=woodland;}
            if(d.PV.Length>0){var f=new GameObject("Woodland distant silhouettes");f.transform.SetParent(tile.transform,false);Make(f,d.PV,d.PT,d.PC,terrain);}
            live[k]=tile;obstacles[k]=d.O;UpdateWoodlandLod(k,tile);
        }
        void UpdateWoodlandLod(Vector2Int k,GameObject tile){
            var near=tile.transform.Find("Original textured crowns");var far=tile.transform.Find("Woodland distant silhouettes");
            bool detail=woodland&&near&&Radius>2&&Mathf.Abs(k.x-center.x)<=1&&Mathf.Abs(k.y-center.y)<=1;
            if(near)near.gameObject.SetActive(detail);if(far)far.gameObject.SetActive(!detail);
        }
        // Swept planar contact for large rocks/trees: stop the inward component
        // before a high-speed frame tunnels into the obstacle. No vertical kick.
        public Vector3 ClipObstacleMotion(Vector3 p,Vector3 forward,Vector3 velocity,float dt){
            forward.y=0;if(forward.sqrMagnitude<.01f)forward=Vector3.forward;forward.Normalize();Vector3 right=Vector3.Cross(Vector3.up,forward);
            float vx=Vector3.Dot(velocity,right)*dt,vz=Vector3.Dot(velocity,forward)*dt;if(vx*vx+vz*vz<.0001f)return velocity;
            float first=1.01f;Vector3 normal=Vector3.zero;
            int minX=Mathf.FloorToInt((p.x-12)/Tile),maxX=Mathf.FloorToInt((p.x+12)/Tile),minZ=Mathf.FloorToInt((p.z-12)/Tile),maxZ=Mathf.FloorToInt((p.z+12)/Tile);
            for(int z=minZ;z<=maxZ;z++)for(int x=minX;x<=maxX;x++){
                if(!obstacles.TryGetValue(new Vector2Int(x,z),out var list))continue;
                foreach(var o in list){Vector3 d=new Vector3(o.Position.x-p.x,0,o.Position.y-p.z);if(d.sqrMagnitude>144)continue;
                    float a=Vector3.Dot(d,right),b=Vector3.Dot(d,forward),hx=1+o.Radius,hz=2.2f+o.Radius;
                    if(Mathf.Abs(a)<=hx&&Mathf.Abs(b)<=hz)continue;
                    if(!Slab(a,vx,hx,out float tx0,out float tx1)||!Slab(b,vz,hz,out float tz0,out float tz1))continue;
                    float enter=Mathf.Max(tx0,tz0),exit=Mathf.Min(tx1,tz1);if(enter<0||enter>1||exit<enter||enter>=first)continue;first=enter;
                    normal=tx0>tz0?-Mathf.Sign(vx)*right:-Mathf.Sign(vz)*forward;
                }
            }
            if(normal.sqrMagnitude>.5f){float inward=Vector3.Dot(velocity,normal);if(inward<0)velocity-=normal*inward;}
            return velocity;
        }
        // Narrow planar segment test for the external camera. Only nearby
        // tree trunks/rock cylinders, not a large Unity Physics collider world.
        public float CameraClearance(Vector3 from,Vector3 to){
            Vector2 a=new(from.x,from.z),d=new(to.x-from.x,to.z-from.z);float len2=d.sqrMagnitude;if(len2<.01f)return 1;
            int minX=Mathf.FloorToInt((Mathf.Min(from.x,to.x)-3)/Tile),maxX=Mathf.FloorToInt((Mathf.Max(from.x,to.x)+3)/Tile),minZ=Mathf.FloorToInt((Mathf.Min(from.z,to.z)-3)/Tile),maxZ=Mathf.FloorToInt((Mathf.Max(from.z,to.z)+3)/Tile);
            float first=1;
            for(int z=minZ;z<=maxZ;z++)for(int x=minX;x<=maxX;x++){
                if(!obstacles.TryGetValue(new Vector2Int(x,z),out var list))continue;
                foreach(var o in list){
                    Vector2 rel=a-o.Position;float radius=o.Radius+.28f;
                    float b=Vector2.Dot(rel,d),c=rel.sqrMagnitude-radius*radius;
                    if(c<=0||b>=0)continue;
                    float disc=b*b-len2*c;if(disc<0)continue;
                    float enter=(-b-Mathf.Sqrt(disc))/len2;
                    if(enter<.12f||enter>=first||enter>1)continue;
                    float y=Mathf.Lerp(from.y,to.y,enter);float ground=Map.Ground(o.Position.x,o.Position.y);
                    // Conservative near-ground trunk/rock band avoids unnecessarily
                    // shortening the far camera when it is high above the objects.
                    if(y-ground<-.2f||y-ground>Mathf.Max(2.1f,o.Radius*3.5f))continue;
                    first=Mathf.Max(.12f,enter-.05f);
                }
            }
            return first;
        }
        static bool Slab(float a,float v,float half,out float enter,out float exit){
            if(Mathf.Abs(v)<.000001f){enter=float.NegativeInfinity;exit=float.PositiveInfinity;return Mathf.Abs(a)<=half;}
            float u=(a-half)/v,w=(a+half)/v;enter=Mathf.Min(u,w);exit=Mathf.Max(u,w);return true;
        }
        public Vector3 ObstacleForce(Vector3 p,Vector3 forward,Vector3 velocity,float mass){
            forward.y=0;if(forward.sqrMagnitude<.01f)forward=Vector3.forward;forward.Normalize();Vector3 right=Vector3.Cross(Vector3.up,forward);
            Vector3 force=Vector3.zero;
            int minX=Mathf.FloorToInt((p.x-10)/Tile),maxX=Mathf.FloorToInt((p.x+10)/Tile),minZ=Mathf.FloorToInt((p.z-10)/Tile),maxZ=Mathf.FloorToInt((p.z+10)/Tile);
            for(int z=minZ;z<=maxZ;z++)for(int x=minX;x<=maxX;x++){
                if(!obstacles.TryGetValue(new Vector2Int(x,z),out var list))continue;
                foreach(var o in list){Vector3 d=new Vector3(o.Position.x-p.x,0,o.Position.y-p.z);if(d.sqrMagnitude>100)continue;
                    float a=Vector3.Dot(d,right),b=Vector3.Dot(d,forward),ca=Mathf.Clamp(a,-1.0f,1.0f),cb=Mathf.Clamp(b,-2.2f,2.2f);
                    Vector3 outward=right*(ca-a)+forward*(cb-b);float dist=outward.magnitude,penetration=o.Radius-dist;if(penetration<=0)continue;
                    if(dist>.001f)outward/=dist;else if(1-Mathf.Abs(a)<2.2f-Mathf.Abs(b))outward=-right*Mathf.Sign(a==0?1:a);else outward=-forward*Mathf.Sign(b==0?1:b);
                    float approach=Mathf.Max(0,-Vector3.Dot(velocity,outward));
                    force+=outward*mass*Mathf.Clamp(23*Mathf.Min(penetration,.8f)+6*approach,0,24f);
                }
            }return Vector3.ClampMagnitude(force,mass*24);
        }
        static void Make(GameObject go,Vector3[] v,int[] t,Color[] c,Material mat,Vector2[] uv=null,Vector3[] normals=null){
            var m=new Mesh();m.name=go.name;if(v.Length>65535)m.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;m.vertices=v;m.triangles=t;if(uv!=null)m.uv=uv;if(c!=null)m.colors=c;if(normals!=null)m.normals=normals;else m.RecalculateNormals();m.RecalculateBounds();m.UploadMeshData(true);
            go.AddComponent<MeshFilter>().sharedMesh=m;go.AddComponent<MeshRenderer>().sharedMaterial=mat;
        }
        public bool ReadyAt(Vector3 p)=>live.ContainsKey(new Vector2Int(Mathf.FloorToInt(p.x/Tile),Mathf.FloorToInt(p.z/Tile)));
        public int Loaded=>live.Count;
        static void Release(GameObject go){foreach(var f in go.GetComponentsInChildren<MeshFilter>())if(f.sharedMesh)Destroy(f.sharedMesh);Destroy(go);}
        void OnDestroy(){foreach(var go in live.Values)if(go)Release(go);live.Clear();obstacles.Clear();surfaceHeights.Clear();foreach(var mask in roadMasks.Values)if(mask)Destroy(mask);roadMasks.Clear();}
    }
}

