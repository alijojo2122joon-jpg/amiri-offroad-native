using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
namespace AmiriOffroad.Native {
    // Genuine sculpted basins on the existing floating caps. The water mesh is
    // clipped on the exact ground triangles; no full ocean or invisible floor.
    public static class SkyCrystalBasin {
        static readonly float[] X={-20,33,17,29,-46,43},Z={20,0,20,18,20,-12},RX={11,13,13,15,15,13},RZ={15,17,18,16,19,16},Water={181,199,214,239,258,286},Depth={3.5f,4f,4.7f,4.1f,4.2f,4.3f};
        static float S(float a,float b,float x){float t=Mathf.Clamp01((x-a)/(b-a));return t*t*(3-2*t);}
        public static float Level(int i)=>SkyStageLayout.Added(i)?(SkyStageLayout.HasLagoon(i)?SkyStageLayout.LagoonY(i):-10000f):Water[i];
        public static float Radius(int i,float x,float z){
            if(SkyStageLayout.Added(i)&&!SkyStageLayout.HasLagoon(i))return 999;
            float lx=SkyStageLayout.Added(i)?SkyStageLayout.LagoonX(i):X[i],lz=SkyStageLayout.Added(i)?SkyStageLayout.LagoonZ(i):Z[i];
            float rx=SkyStageLayout.Added(i)?SkyStageLayout.LagoonRX(i):RX[i],rz=SkyStageLayout.Added(i)?SkyStageLayout.LagoonRZ(i):RZ[i];
            float nx=(x-lx)/rx,nz=(z-i*300f-lz)/rz,a=Mathf.Atan2(nz,nx);
            return Mathf.Sqrt(nx*nx+nz*nz)/(1+.085f*Mathf.Sin(3*a+i*.8f)+.055f*Mathf.Cos(5*a-i));
        }
        public static float Sculpt(int i,float x,float z,float original,float roadOffset,float roadWidth){
            float r=Radius(i,x,z);if(r>=1.42f)return original;
            float depth=SkyStageLayout.Added(i)?SkyStageLayout.LagoonDepth(i):Depth[i];
            float target=Level(i)-depth*(1-S(.12f,.98f,r))+2.6f*S(.78f,1.12f,r);
            float mask=(1-S(1.13f,1.42f,r))*S(roadWidth+5,roadWidth+11,roadOffset);
            return Mathf.Lerp(original,target,mask);
        }
        static void ClipEdge(Vector3 from,Vector3 to,float level,List<Vector3> poly){
            bool wetFrom=from.y<=level,wetTo=to.y<=level;
            if(wetFrom!=wetTo){
                float alpha=(level-from.y)/(to.y-from.y);
                poly.Add(Vector3.Lerp(from,to,alpha));
            }
            if(wetTo)poly.Add(to);
        }
        public static void Create(Transform parent,int stage,List<Vector3> ground,List<int> indices,Material material,List<Mesh> owned,bool ford=false){
            if(!material)return;
            if(SkyStageLayout.Added(stage)&&!(ford?SkyStageLayout.HasFord(stage):SkyStageLayout.HasLagoon(stage)))return;
            var vertices=new List<Vector3>(1500);var colors=new List<Color>(1500);var uv=new List<Vector2>(1500);var n=new List<Vector3>(1500);var tris=new List<int>(2400);var poly=new List<Vector3>(4);
            float level=ford?SkyShallowFord.Level(stage):Level(stage);
            for(int j=0;j<indices.Count;j+=3){
                Vector3 a=ground[indices[j]],b=ground[indices[j+1]],c=ground[indices[j+2]];
                if(Mathf.Min(a.y,Mathf.Min(b.y,c.y))>=level)continue;
                float ra=a.y<level?(ford?SkyShallowFord.Radius(stage,a.x,a.z):Radius(stage,a.x,a.z)):999;
                float rb=b.y<level?(ford?SkyShallowFord.Radius(stage,b.x,b.z):Radius(stage,b.x,b.z)):999;
                float rc=c.y<level?(ford?SkyShallowFord.Radius(stage,c.x,c.z):Radius(stage,c.x,c.z)):999;
                if(Mathf.Min(ra,Mathf.Min(rb,rc))>(ford?.91f:.95f))continue;
                poly.Clear();ClipEdge(a,b,level,poly);ClipEdge(b,c,level,poly);ClipEdge(c,a,level,poly);
                if(poly.Count<3)continue;
                // Subdivide the exact clipped triangles, not the terrain itself.
                // A 2.5 m ground cell was far too coarse for a tire-width wave.
                // Preserve barycentric bathymetry and the identical outline.
                int divisions=ford?14:9;
                for(int k=1;k+1<poly.Count;k++){
                    Vector3 pa=poly[0],pb=poly[k],pc=poly[k+1];
                    int first=vertices.Count;
                    for(int row=0;row<=divisions;row++)for(int column=0;column<=divisions-row;column++){
                        float u=row/(float)divisions,v=column/(float)divisions;
                        Vector3 p=pa+(pb-pa)*u+(pc-pa)*v;float depth=Mathf.Max(0,level-p.y);
                        vertices.Add(new Vector3(p.x,level+.022f,p.z));
                        colors.Add(new Color(Mathf.Clamp01(depth/6),1,ford?1:0,1));uv.Add(new Vector2(p.x,p.z));n.Add(Vector3.up);
                    }
                    int Row(int r)=>first+r*(divisions+1)-r*(r-1)/2;
                    for(int row=0;row<divisions;row++)for(int column=0;column<divisions-row;column++){
                        int a0=Row(row)+column,b0=Row(row+1)+column,c0=a0+1;
                        tris.Add(a0);tris.Add(b0);tris.Add(c0);
                        if(column<divisions-row-1){tris.Add(c0);tris.Add(b0);tris.Add(b0+1);}
                    }
                }
            }
            if(tris.Count==0)return;
            var mesh=new Mesh{name=(ford?"Clipped shallow ford ":"Clipped crystal lagoon ")+(stage+1)};
            if(vertices.Count>65535)mesh.indexFormat=IndexFormat.UInt32;
            mesh.SetVertices(vertices);mesh.SetColors(colors);mesh.SetUVs(0,uv);mesh.SetNormals(n);mesh.SetTriangles(tris,0);
            mesh.RecalculateBounds();var bounds=mesh.bounds;bounds.Expand(new Vector3(.20f,2.20f,.20f));mesh.bounds=bounds;
            mesh.UploadMeshData(true);owned.Add(mesh);
            var go=new GameObject(ford?"Driveable shallow woodland ford":"Turquoise basin with shallow pebble shore");go.transform.SetParent(parent,false);
            go.AddComponent<MeshFilter>().sharedMesh=mesh;
            var display=go.AddComponent<MeshRenderer>();display.sharedMaterial=material;display.receiveShadows=false;display.shadowCastingMode=ShadowCastingMode.Off;
        }
    }
}

