using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;

namespace AmiriOffroad.Native {
    // Immutable map data; uses same original road and DEM converted to metres relative to first road point.
    public sealed class MapData {
        public readonly int Width, Height;
        public readonly float Cell, X0, Z0;
        readonly float[] heights;
        public readonly Vector3[] Route;
        readonly Dictionary<Vector2Int,List<int>> segments = new();
        const float Bucket=32f;
        public MapData(byte[] bytes) {
            using var r = new BinaryReader(new MemoryStream(bytes, false));
            if(new string(r.ReadChars(4))!="AOR1") throw new InvalidDataException("Unknown map format");
            Width=r.ReadInt32();Height=r.ReadInt32();Cell=r.ReadSingle();X0=r.ReadSingle();Z0=r.ReadSingle();
            int n=r.ReadInt32();
            if(Width<2||Height<2||Width>4096||Height>4096||Cell<=0||n<2||n>100000||
              bytes.LongLength!=28L+Width*(long)Height*4+n*12L) throw new InvalidDataException("Map size mismatch");
            heights=new float[Width*Height];
            for(int i=0;i<heights.Length;i++) heights[i]=r.ReadSingle();
            Route=new Vector3[n];
            for(int i=0;i<n;i++) Route[i]=new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
            for(int i=0;i<n-1;i++) {
                Vector3 a=Route[i],b=Route[i+1];
                if(!Valid(a)||!Valid(b))continue;
                int x0=Mathf.FloorToInt((Mathf.Min(a.x,b.x)-24)/Bucket),x1=Mathf.FloorToInt((Mathf.Max(a.x,b.x)+24)/Bucket);
                int z0=Mathf.FloorToInt((Mathf.Min(a.z,b.z)-24)/Bucket),z1=Mathf.FloorToInt((Mathf.Max(a.z,b.z)+24)/Bucket);
                for(int z=z0;z<=z1;z++)for(int x=x0;x<=x1;x++){
                    var k=new Vector2Int(x,z);
                    if(!segments.TryGetValue(k,out var l))segments[k]=l=new List<int>(); l.Add(i);
                }
            }
        }
        public static bool Valid(Vector3 v)=>!float.IsNaN(v.x)&&!float.IsInfinity(v.x)&&!float.IsNaN(v.y)&&!float.IsInfinity(v.y)&&!float.IsNaN(v.z)&&!float.IsInfinity(v.z);
        public bool Contains(float x,float z) => x>=X0 && z>=Z0 && x<X0+(Width-1)*Cell && z<Z0+(Height-1)*Cell;
        public float RawHeight(float x,float z){
            double fx=Math.Clamp((x-X0)/Cell,0,Width-1.001),fz=Math.Clamp((z-Z0)/Cell,0,Height-1.001);
            int i=(int)fx,j=(int)fz; float u=(float)(fx-i),v=(float)(fz-j);
            int p=j*Width+i;
            return Mathf.Lerp(Mathf.Lerp(heights[p],heights[p+1],u),Mathf.Lerp(heights[p+Width],heights[p+Width+1],u),v);
        }
        public bool NearRoad(float x,float z,out float height,out float distance) {
            height=0;distance=float.MaxValue;var k=new Vector2Int(Mathf.FloorToInt(x/Bucket),Mathf.FloorToInt(z/Bucket));
            if(!segments.TryGetValue(k,out var list))return false;
            float best=24*24;
            foreach(int i in list){Vector3 a=Route[i],b=Route[i+1],d=b-a;float len=d.x*d.x+d.z*d.z;
                float t=len>0?Mathf.Clamp01(((x-a.x)*d.x+(z-a.z)*d.z)/len):0;
                float dx=x-(a.x+t*d.x),dz=z-(a.z+t*d.z),q=dx*dx+dz*dz;
                if(q<best){best=q;height=a.y+t*d.y;distance=Mathf.Sqrt(q);}
            }return distance<24;
        }
        // The coastal approach is still forgiving, high and northern trails
        // narrow gradually to about one Cruiser width plus small shoulders.
        public static float RoadHalfWidth(float h,float z){
            float mountain=Mathf.Max(Mathf.InverseLerp(75,230,h),Mathf.InverseLerp(350,1100,z)*.85f);
            return Mathf.Lerp(3.2f,1.95f,Mathf.SmoothStep(0,1,mountain));
        }
        public float Ground(float x,float z){
            float h=RawHeight(x,z);var key=new Vector2Int(Mathf.FloorToInt(x/Bucket),Mathf.FloorToInt(z/Bucket));
            if(!segments.TryGetValue(key,out var list))return h;
            float best=24*24,weighted=0,weightSum=0;
            // Two close trails can have different stored elevations. Hard nearest
            // segment switching used to create vertical steps at their junction.
            // Blend road elevations continuously within the existing corridor;
            // original terrain, routes, landmarks and water data remain intact.
            foreach(int i in list){
                Vector3 a=Route[i],b=Route[i+1],d=b-a;float len=d.x*d.x+d.z*d.z;if(len<.0001f)continue;
                float t=Mathf.Clamp01(((x-a.x)*d.x+(z-a.z)*d.z)/len);
                float dx=x-(a.x+t*d.x),dz=z-(a.z+t*d.z),q=dx*dx+dz*dz;if(q>=24*24)continue;
                best=Mathf.Min(best,q);float dist=Mathf.Sqrt(q),falloff=1-dist/24f;
                float weight=Mathf.Sqrt(len)*falloff*falloff/(1+q/25f);
                weighted+=(a.y+t*d.y)*weight;weightSum+=weight;
            }
            if(weightSum<=.00001f)return h;
            float roadHeight=weighted/weightSum,distToRoute=Mathf.Sqrt(best);
            float width=RoadHalfWidth(roadHeight,z);
            // Narrow the flattened lane, retain the broad smooth outer transition:
            // a tight trail should be difficult but not recreate discontinuous cliffs.
            float blend=Mathf.SmoothStep(1,0,Mathf.InverseLerp(width*.70f,20f,distToRoute));
            return Mathf.Lerp(h,roadHeight,blend);
        }
        public Vector3 GroundNormal(float x,float z){const float d=.65f;return new Vector3(Ground(x-d,z)-Ground(x+d,z),d*2,Ground(x,z-d)-Ground(x,z+d)).normalized;}
        public IEnumerable<int> RoadSegmentsIn(int cx,int cz,float tileSize) {
            float minx=cx*tileSize,minz=cz*tileSize,maxx=minx+tileSize,maxz=minz+tileSize;
            var seen=new HashSet<int>();
            for(int z=Mathf.FloorToInt(minz/Bucket);z<=Mathf.FloorToInt(maxz/Bucket);z++)
            for(int x=Mathf.FloorToInt(minx/Bucket);x<=Mathf.FloorToInt(maxx/Bucket);x++)
                if(segments.TryGetValue(new Vector2Int(x,z),out var list))
                    foreach(int i in list) {
                        var a=Route[i];var b=Route[i+1];float mx=(a.x+b.x)*.5f,mz=(a.z+b.z)*.5f;
                        if(mx>=minx&&mx<maxx&&mz>=minz&&mz<maxz&&seen.Add(i))yield return i;
                    }
        }
    }
}
