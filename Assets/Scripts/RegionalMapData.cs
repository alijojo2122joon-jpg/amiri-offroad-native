using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using UnityEngine;

namespace AmiriOffroad.Native {
    // Regional world assets are derived from the original Amiri Offroad maps,
    // not a procedurally invented replacement. Coordinates are relative to the first road point.
    // SRTM / AWS Terrain Tiles; © OpenStreetMap contributors (ODbL);
    // Microsoft building footprints where present in the source map.
    public sealed class RegionalMapData {
        public const string Attribution = "SRTM / AWS Terrain Tiles · © OpenStreetMap contributors (ODbL) · Microsoft building footprints";
        public readonly string Name;
        public readonly Vector3 OriginalOrigin;
        public readonly float SnowHeight, Relief;
        public readonly HeightGrid Main, Fine, Wide;
        public readonly ColorGrid Drape, FineDrape;
        public readonly LakeGrid LakeMask;
        public readonly Track[] Tracks;
        public readonly House[] Houses;
        public readonly Place[] Places;
        public readonly River[] Rivers;
        public readonly Vector2Int[] Bridges;
        public readonly Lake[] Lakes;
        public readonly Fall[] Falls;
        public readonly Vector2[] Boats;
        const float Bucket=48f;
        readonly Dictionary<Vector2Int,List<Segment>> roads=new();
        readonly Dictionary<Vector2Int,List<int>> buildings=new();
        public struct Segment { public int Track, Index; public Segment(int t,int i){Track=t;Index=i;} }
        public sealed class Track {public Vector3[] Points; public byte[] Paved;}
        public struct House {public float X,Z,Width,Depth,Angle;public byte Kind;}
        public struct Place {public string Name,English,Kind;public Vector2 Position;}
        public sealed class River {public float Width,Channel;public Vector3[] Points;}
        public struct Lake {public string Name,English;public float Level,Area;}
        public struct Fall {public Vector2 Position,Direction;public int LakeIndex;}
        public class Grid {
            public int Width,Height;public float X,Z,CellX,CellZ;
            public bool Contains(float x,float z)=>x>=X&&z>=Z&&x<X+(Width-1)*CellX&&z<Z+(Height-1)*CellZ;
            internal void Read(BinaryReader r){Width=Count(r,1,8192);Height=Count(r,1,8192);X=r.ReadSingle();Z=r.ReadSingle();CellX=r.ReadSingle();CellZ=r.ReadSingle();if(Width<2||Height<2||Width*(long)Height>20_000_000||CellX<=0||CellZ<=0)throw new InvalidDataException("Invalid regional grid");}
            protected void Position(float x,float z,out int i,out int j,out float u,out float v){
                float gx=Mathf.Clamp((x-X)/CellX,0,Width-1.001f),gz=Mathf.Clamp((z-Z)/CellZ,0,Height-1.001f);
                i=(int)gx;j=(int)gz;u=gx-i;v=gz-j;
            }
            protected static float Bilinear(float a,float b,float c,float d,float u,float v)=>Mathf.Lerp(Mathf.Lerp(a,b,u),Mathf.Lerp(c,d,u),v);
        }
        public sealed class HeightGrid:Grid {
            ushort[] values;float scale,offset;
            internal void ReadData(BinaryReader r){Read(r);scale=r.ReadSingle();offset=r.ReadSingle();values=new ushort[Width*Height];for(int i=0;i<values.Length;i++)values[i]=r.ReadUInt16();}
            float At(int i,int j)=>values[Mathf.Clamp(j,0,Height-1)*Width+Mathf.Clamp(i,0,Width-1)]*scale+offset;
            public float Sample(float x,float z,bool smooth){
                Position(x,z,out int i,out int j,out float u,out float v);
                if(!smooth)return Bilinear(At(i,j),At(i+1,j),At(i,j+1),At(i+1,j+1),u,v);
                return Cubic(Cubic(At(i-1,j-1),At(i,j-1),At(i+1,j-1),At(i+2,j-1),u),
                    Cubic(At(i-1,j),At(i,j),At(i+1,j),At(i+2,j),u),
                    Cubic(At(i-1,j+1),At(i,j+1),At(i+1,j+1),At(i+2,j+1),u),
                    Cubic(At(i-1,j+2),At(i,j+2),At(i+1,j+2),At(i+2,j+2),u),v);
            }
            static float Cubic(float a,float b,float c,float d,float t)=>.5f*((2*b)+(-a+c)*t+(2*a-5*b+4*c-d)*t*t+(-a+3*b-3*c+d)*t*t*t);
        }
        public sealed class ColorGrid:Grid {
            byte[] rgb;
            internal void ReadData(BinaryReader r){Read(r);rgb=Bytes(r,Width*Height*3);}
            float At(int i,int j,int c)=>rgb[(j*Width+i)*3+c]/255f;
            public Color Sample(float x,float z){Position(x,z,out int i,out int j,out float u,out float v);
                return new Color(Chan(i,j,u,v,0),Chan(i,j,u,v,1),Chan(i,j,u,v,2));}
            float Chan(int i,int j,float u,float v,int c)=>Bilinear(At(i,j,c),At(i+1,j,c),At(i,j+1,c),At(i+1,j+1,c),u,v);
        }
        public sealed class LakeGrid:Grid {
            byte[] distance,ids;
            internal void ReadData(BinaryReader r){Read(r);distance=Bytes(r,Width*Height);ids=Bytes(r,Width*Height);}
            float At(int i)=>unchecked((sbyte)distance[i]);
            public bool TrySample(float x,float z,out float shore,out int id){
                shore=float.MaxValue;id=-1;if(!Contains(x,z))return false;
                Position(x,z,out int i,out int j,out float u,out float v);int k=j*Width+i;
                shore=Bilinear(At(k),At(k+1),At(k+Width),At(k+Width+1),u,v);
                int raw=ids[k+(u>.5f?1:0)+(v>.5f?Width:0)];if(raw==0)raw=ids[k];id=raw-1;return id>=0&&shore<=60;
            }
        }
        static int Count(BinaryReader r,int min,int max){int n=r.ReadInt32();if(n<min||n>max)throw new InvalidDataException("Regional count");return n;}
        static byte[] Bytes(BinaryReader r,int n){var b=r.ReadBytes(n);if(b.Length!=n)throw new EndOfStreamException();return b;}
        static string String(BinaryReader r)=>Encoding.UTF8.GetString(Bytes(r,r.ReadUInt16()));
        static Vector3 V3(BinaryReader r)=>new(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
        static Vector2 V2(BinaryReader r)=>new(r.ReadSingle(),r.ReadSingle());
        static HeightGrid Height(BinaryReader r){if(r.ReadByte()==0)return null;var g=new HeightGrid();g.ReadData(r);return g;}
        static ColorGrid ColorData(BinaryReader r){if(r.ReadByte()==0)return null;var g=new ColorGrid();g.ReadData(r);return g;}
        static LakeGrid LakeData(BinaryReader r){if(r.ReadByte()==0)return null;var g=new LakeGrid();g.ReadData(r);return g;}
        // A compact 6 MB regional asset set; only the selected world is decoded on demand.
        public static RegionalMapData Load(string name){
            if(name!="dayk"&&name!="bamir")throw new ArgumentException("Unknown map");
            var whole=Resources.Load<TextAsset>("Worlds/"+name+"_regional");
            if(whole)return new RegionalMapData(whole.bytes);
            var a=Resources.Load<TextAsset>("Worlds/"+name+"_regional_0");
            var b=Resources.Load<TextAsset>("Worlds/"+name+"_regional_1");
            if(!a||!b)throw new InvalidDataException("Regional world missing");
            byte[] x=a.bytes,y=b.bytes,joined=new byte[x.Length+y.Length];
            Buffer.BlockCopy(x,0,joined,0,x.Length);Buffer.BlockCopy(y,0,joined,x.Length,y.Length);
            return new RegionalMapData(joined);
        }
        public RegionalMapData(byte[] source){
            using var ms=new MemoryStream(source,false);using var gz=new GZipStream(ms,CompressionMode.Decompress);using var r=new BinaryReader(gz);
            if(Encoding.ASCII.GetString(Bytes(r,4))!="AOR2")throw new InvalidDataException("Regional format mismatch");
            Name=String(r);OriginalOrigin=V3(r);SnowHeight=r.ReadSingle();Relief=r.ReadSingle();
            Main=Height(r);Fine=Height(r);Wide=Height(r);Drape=ColorData(r);FineDrape=ColorData(r);LakeMask=LakeData(r);
            if(Main==null)throw new InvalidDataException("No regional DEM");
            Tracks=new Track[Count(r,1,8)];
            for(int t=0;t<Tracks.Length;t++){
                int n=Count(r,2,200000);var p=new Vector3[n];for(int i=0;i<n;i++)p[i]=V3(r);
                Tracks[t]=new Track{Points=p,Paved=Bytes(r,n)};
                for(int i=0;i<n-1;i++){var a=p[i];var b=p[i+1];float margin=32;
                    for(int z=Key(Mathf.Min(a.z,b.z)-margin);z<=Key(Mathf.Max(a.z,b.z)+margin);z++)
                    for(int x=Key(Mathf.Min(a.x,b.x)-margin);x<=Key(Mathf.Max(a.x,b.x)+margin);x++){
                        var k=new Vector2Int(x,z);if(!roads.TryGetValue(k,out var list))roads[k]=list=new List<Segment>();list.Add(new Segment(t,i));
                    }}
            }
            Houses=new House[Count(r,0,100000)];
            for(int i=0;i<Houses.Length;i++){var h=new House{X=r.ReadSingle(),Z=r.ReadSingle(),Width=r.ReadSingle(),Depth=r.ReadSingle(),Angle=r.ReadSingle(),Kind=r.ReadByte()};Houses[i]=h;
                float radius=Mathf.Sqrt(h.Width*h.Width+h.Depth*h.Depth)/2;
                for(int z=Key(h.Z-radius);z<=Key(h.Z+radius);z++)for(int x=Key(h.X-radius);x<=Key(h.X+radius);x++){
                    var k=new Vector2Int(x,z);if(!buildings.TryGetValue(k,out var l))buildings[k]=l=new List<int>();l.Add(i);
                }}
            Places=new Place[Count(r,0,512)];for(int i=0;i<Places.Length;i++)Places[i]=new Place{Name=String(r),English=String(r),Kind=String(r),Position=V2(r)};
            Rivers=new River[Count(r,0,512)];for(int i=0;i<Rivers.Length;i++){var a=new River{Width=r.ReadSingle(),Channel=r.ReadSingle(),Points=new Vector3[Count(r,2,100000)]};for(int j=0;j<a.Points.Length;j++)a.Points[j]=V3(r);Rivers[i]=a;}
            Bridges=new Vector2Int[Count(r,0,512)];for(int i=0;i<Bridges.Length;i++)Bridges[i]=new Vector2Int(r.ReadInt32(),r.ReadInt32());
            Lakes=new Lake[Count(r,0,512)];for(int i=0;i<Lakes.Length;i++)Lakes[i]=new Lake{Name=String(r),English=String(r),Level=r.ReadSingle(),Area=r.ReadSingle()};
            Falls=new Fall[Count(r,0,512)];for(int i=0;i<Falls.Length;i++)Falls[i]=new Fall{Position=V2(r),Direction=V2(r),LakeIndex=r.ReadInt32()};
            Boats=new Vector2[Count(r,0,512)];for(int i=0;i<Boats.Length;i++)Boats[i]=V2(r);
            if(gz.ReadByte()!=-1)throw new InvalidDataException("Trailing regional data");
        }
        static int Key(float x)=>Mathf.FloorToInt(x/Bucket);
        public bool Contains(float x,float z)=>Main.Contains(x,z);
        public float RawHeight(float x,float z){
            if(!Main.Contains(x,z)&&Wide!=null&&Wide.Contains(x,z))return Wide.Sample(x,z,false);
            float h=Main.Sample(x,z,true);
            if(Fine!=null&&Fine.Contains(x,z)){float edge=Mathf.Min(Mathf.Min(x-Fine.X,z-Fine.Z),Mathf.Min(Fine.X+(Fine.Width-2)*Fine.CellX-x,Fine.Z+(Fine.Height-2)*Fine.CellZ-z));h=Mathf.Lerp(h,Fine.Sample(x,z,false),Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,80,edge)));}
            return h;
        }
        public bool NearRoad(float x,float z,out float height,out float distance,out bool paved){
            height=0;distance=32;paved=false;
            if(!roads.TryGetValue(new Vector2Int(Key(x),Key(z)),out var list))return false;
            float best=32*32;foreach(var s in list){var t=Tracks[s.Track];Vector3 a=t.Points[s.Index],b=t.Points[s.Index+1],d=b-a;float l=d.x*d.x+d.z*d.z;
                float u=l>.0001f?Mathf.Clamp01(((x-a.x)*d.x+(z-a.z)*d.z)/l):0;float dx=x-a.x-u*d.x,dz=z-a.z-u*d.z,ds=dx*dx+dz*dz;
                if(ds>=best)continue;best=ds;height=Mathf.Lerp(a.y,b.y,u);paved=t.Paved[s.Index]!=0&&t.Paved[s.Index+1]!=0;}
            distance=Mathf.Sqrt(best);return best<32*32;
        }
        public bool TryLake(float x,float z,out float distance,out float level){
            distance=float.MaxValue;level=float.NegativeInfinity;
            if(LakeMask==null||!LakeMask.TrySample(x,z,out distance,out int i)||i>=Lakes.Length)return false;level=Lakes[i].Level;return true;
        }
        public float Ground(float x,float z){
            float h=RawHeight(x,z);
            if(TryLake(x,z,out float shore,out float level)){
                if(shore<0)h=Mathf.Min(h,level-Mathf.Min(40,.6f-shore*.45f));
                else if(shore<7.5f&&h<level+.3f)h=Mathf.Lerp(h,level+.3f,Mathf.SmoothStep(1,0,Mathf.InverseLerp(3.5f,7.5f,shore)));
            }
            if(NearRoad(x,z,out float road,out float d,out bool asphalt)){float half=asphalt?4.6f:3.2f;h=Mathf.Lerp(h,road,Mathf.SmoothStep(1,0,Mathf.InverseLerp(half,24,d)));}
            return h;
        }
        public float WaterLevel(float x,float z)=>TryLake(x,z,out float shore,out float level)&&shore<0?level:float.NegativeInfinity;
        public Color SurfaceColor(float x,float z){
            if(FineDrape!=null&&FineDrape.Contains(x,z))return FineDrape.Sample(x,z);
            if(Drape!=null&&Drape.Contains(x,z))return Drape.Sample(x,z);
            float shade=.5f+.5f*Mathf.Sin(x*.02f+z*.017f);return Color.Lerp(new Color(.59f,.52f,.44f),new Color(.52f,.455f,.39f),shade);
        }
        public IEnumerable<House> HousesIn(float x0,float z0,float x1,float z1){
            var seen=new HashSet<int>();for(int z=Key(z0);z<=Key(z1);z++)for(int x=Key(x0);x<=Key(x1);x++){
                if(!buildings.TryGetValue(new Vector2Int(x,z),out var list))continue;
                foreach(int i in list){if(!seen.Add(i))continue;var h=Houses[i];if(h.X<x0||h.X>=x1||h.Z<z0||h.Z>=z1)continue;
                    if(NearRoad(h.X,h.Z,out _,out float d,out _)&&d<Mathf.Max(h.Width,h.Depth)/2+3.2f)continue;yield return h;}
            }
        }
    }
}
