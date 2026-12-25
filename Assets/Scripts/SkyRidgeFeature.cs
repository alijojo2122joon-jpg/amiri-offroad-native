using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace AmiriOffroad.Native {
    // Additional authored ridge locations for Sky Journey. Needle canyons are
    // sculpted in the driving terrain; only the real sampled timber deck adds
    // support beyond a cut cliff. Temple spires/falls are strictly scenery.
    public static class SkyRidgeFeature {
        public const int WalkStage=1;
        public const float WalkHalfWidth=2.65f;
        const float WalkStart=-35.5f,WalkEnd=43f;
        static float S(float a,float b,float x){
            float t=Mathf.Clamp01((x-a)/(b-a));return t*t*(3-2*t);
        }
        static float NeedleMass(float x,float z,float cx,float cz,float rx,float rz,float height,int seed){
            float nx=(x-cx)/rx,nz=(z-cz)/rz,r=Mathf.Sqrt(nx*nx+nz*nz),angle=Mathf.Atan2(nz,nx);
            float broken=r*(1+.11f*Mathf.Sin(angle*6+seed)+.06f*Mathf.Cos(angle*11-seed));
            float shaft=(1-S(.36f,.88f,broken))*height;
            float foot=(1-S(.48f,1.19f,r))*height*.16f;
            float crown=(1-S(.08f,.50f,r))*(4+2.5f*Mathf.Sin(angle*4+seed)*Mathf.Min(1,r*2));
            return Mathf.Max(0,shaft+foot+crown);
        }
        // x offset is measured against the actual winding RoadX at this z.
        // Leave every road node in its original support corridor untouched.
        public static float Sculpt(int stage,float x,float z,float original,float roadX,float halfWidth){
            float dx=x-roadX,zz=z-stage*300f,mass;
            if(stage==0){
                float a=NeedleMass(dx,zz,-21,-29,11,16,50,5);
                float b=NeedleMass(dx,zz,23,-12,12,17,60,8);
                float c=NeedleMass(dx,zz,-23,18,12,21,73,3);
                float d=NeedleMass(dx,zz,24,39,13,16,46,9);
                mass=Mathf.Max(Mathf.Max(a,b),Mathf.Max(c,d))+.10f*(a+b+c+d);
            }else if(stage==1){
                // High wall on the uphill/left side of the actual cut shelf.
                float a=NeedleMass(dx,zz,-19,-24,11,24,58,4);
                float b=NeedleMass(dx,zz,-22,13,13,24,78,6);
                float c=NeedleMass(dx,zz,-18,42,10,14,43,9);
                mass=Mathf.Max(a,Mathf.Max(b,c))+.09f*(a+b+c);
            }else{
                float a=NeedleMass(dx,zz,-23,-10,12,18,68,4);
                float b=NeedleMass(dx,zz,23,16,11,24,83,1);
                float c=NeedleMass(dx,zz,-21,48,13,15,68,7);
                mass=Mathf.Max(a,Mathf.Max(b,c))+.10f*(a+b+c);
            }
            float protect=S(halfWidth+5.25f,halfWidth+17.5f,Mathf.Abs(dx));
            // Never fill the original crystal basins or modified shallow ford.
            float basin=S(1.05f,1.55f,SkyCrystalBasin.Radius(stage,x,z));
            return original+mass*protect*basin;
        }
        // Actual top-face domain cut: stage 2's east side is removed from the
        // triangulated cap. Around the middle, its cliff edge runs west of
        // the deck, so there is real void beneath/beyond the timber walk.
        public static bool KeepTerrain(int stage,float x,float z,float roadX){
            if(stage!=WalkStage&&stage!=3)return true;
            float zz=z-stage*300f;
            float cut=S(-30,-20,zz)*(1-S(24,37,zz));
            if(cut<=.001f)return true;
            if(stage==3){
                float edge=Mathf.Lerp(-135f,roadX+2.20f+.85f,cut);
                return x>=edge;
            }
            float oldEdge=Mathf.Lerp(130f,roadX-WalkHalfWidth-.85f,cut);
            return x<=oldEdge;
        }
        public sealed class Boardwalk {
            public float Start,End,Step,HalfWidth;
            public float[] X,H;
            // Each deck row has two horizontal endpoints at the same height;
            // therefore linear z height is exact for both rendered triangles.
            public bool Sample(float x,float z,out float height,out Vector3 normal){
                height=0;normal=Vector3.up;
                if(z<Start||z>End)return false;
                float f=(z-Start)/Step;
                int j=Mathf.Clamp(Mathf.FloorToInt(f),0,H.Length-2);
                float u=Mathf.Clamp01(f-j),cx=Mathf.Lerp(X[j],X[j+1],u);
                if(Mathf.Abs(x-cx)>HalfWidth)return false;
                height=Mathf.Lerp(H[j],H[j+1],u);
                normal=new Vector3(0,1,-(H[j+1]-H[j])/Step).normalized;
                return true;
            }
        }
        sealed class Batch {
            public readonly List<Vector3> P=new List<Vector3>();
            public readonly List<int> T=new List<int>();
            public readonly List<Color> C=new List<Color>();
            public readonly List<Vector2> UV=new List<Vector2>();
            public int V(Vector3 p,Color c){int k=P.Count;P.Add(p);C.Add(c);UV.Add(Vector2.zero);return k;}
            public int V(Vector3 p,Color c,Vector2 uv){int k=P.Count;P.Add(p);C.Add(c);UV.Add(uv);return k;}
            public void Tri(int a,int b,int c){T.Add(a);T.Add(b);T.Add(c);}
            public void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color col){
                int j=P.Count;V(a,col);V(b,col);V(c,col);V(d,col);Tri(j,j+1,j+2);Tri(j,j+2,j+3);
            }
            public void BuildMesh(Transform parent,string label,Material mat,List<Mesh> owned){
                if(!mat||P.Count==0)return;
                Mesh mesh=new Mesh{name=label};if(P.Count>65535)mesh.indexFormat=IndexFormat.UInt32;
                mesh.SetVertices(P);mesh.SetColors(C);mesh.SetUVs(0,UV);mesh.SetTriangles(T,0);
                mesh.RecalculateNormals();mesh.RecalculateBounds();mesh.UploadMeshData(true);
                var go=new GameObject(label);go.transform.SetParent(parent,false);
                go.AddComponent<MeshFilter>().sharedMesh=mesh;
                var render=go.AddComponent<MeshRenderer>();render.sharedMaterial=mat;
                render.shadowCastingMode=ShadowCastingMode.Off;render.receiveShadows=false;owned.Add(mesh);
            }
        }
        static void Beam(Batch b,Vector3 a,Vector3 z,float radius,Color col){
            Vector3 axis=(z-a).normalized;if(axis.sqrMagnitude<.01f)return;
            Vector3 side=Vector3.Cross(axis,Vector3.up);if(side.sqrMagnitude<.01f)side=Vector3.Cross(axis,Vector3.right);
            side=side.normalized*radius;Vector3 other=Vector3.Cross(side,axis).normalized*radius;
            int k=b.P.Count;
            b.V(a+side,col);b.V(a+other,col);b.V(a-side,col);b.V(a-other,col);
            b.V(z+side,col);b.V(z+other,col);b.V(z-side,col);b.V(z-other,col);
            for(int i=0;i<4;i++){int j=(i+1)%4;b.Tri(k+i,k+i+4,k+j);b.Tri(k+j,k+i+4,k+j+4);}
        }
        public static Boardwalk CreateBoardwalk(Transform parent,int stage,Material terrain,Func<float,float> roadX,Func<float,float> roadY,List<Mesh> owned){
            if((stage!=WalkStage&&stage!=3)||!parent||!terrain||roadX==null||roadY==null)return null;
            Boardwalk w=new Boardwalk();w.HalfWidth=stage==3?2.20f:WalkHalfWidth;
            w.Start=stage*300f+WalkStart;w.End=stage*300f+WalkEnd;
            int count=Mathf.CeilToInt((w.End-w.Start)/.84f)+1;
            w.Step=(w.End-w.Start)/(count-1);w.X=new float[count];w.H=new float[count];
            for(int j=0;j<count;j++){
                float u=j/(count-1f),z=w.Start+j*w.Step;
                w.X[j]=roadX(z);
                // Feather to zero at both overlapping ends to remove seam
                // steps. Core deck replaces the island's removed triangles.
                float lift=.055f*Mathf.Sin(u*Mathf.PI)*Mathf.Sin(u*Mathf.PI);
                w.H[j]=roadY(z)+lift+(stage==3?.045f*Mathf.Sin(j*1.91f)*Mathf.Sin(u*Mathf.PI)*Mathf.Sin(u*Mathf.PI):0);
            }
            Batch b=new Batch();Color beam=new Color(.235f,.16f,.105f,0),edge=new Color(.20f,.135f,.09f,0);
            for(int j=0;j<count-1;j++){
                float z0=w.Start+j*w.Step,z1=w.Start+(j+1)*w.Step,x0=w.X[j],x1=w.X[j+1],h0=w.H[j],h1=w.H[j+1];
                float tone=.84f+.16f*Mathf.Sin(j*1.73f+.4f);
                Color timber=new Color(.43f*tone,.285f*tone,.16f*tone,0);
                // Coplanar weathered boards and genuine narrow dark seams.
                // All subdivisions lie on the exact Sample-able linear row.
                float[] strip={-w.HalfWidth,-.84f,.84f,w.HalfWidth};
                for(int panel=0;panel<3;panel++){
                    Color grain=Color.Lerp(timber,new Color(.28f,.18f,.10f,0),panel==1?.04f:.12f+.07f*Mathf.Sin(j*2.7f+panel));
                    DeckPanel(b,x0,x1,h0,h1,z0,z1,0,.952f,strip[panel],strip[panel+1],grain);
                }
                DeckPanel(b,x0,x1,h0,h1,z0,z1,.952f,1,-w.HalfWidth,w.HalfWidth,new Color(.13f,.095f,.065f,0));
                for(int side=-1;side<=1;side+=2){
                    float off=side*w.HalfWidth;int q=b.P.Count;
                    b.V(new Vector3(x0+off,h0,z0),edge);b.V(new Vector3(x1+off,h1,z1),edge);
                    b.V(new Vector3(x0+off,h0-.30f,z0),edge);b.V(new Vector3(x1+off,h1-.30f,z1),edge);
                    if(side<0){b.Tri(q,q+2,q+1);b.Tri(q+1,q+2,q+3);}
                    else{b.Tri(q,q+1,q+2);b.Tri(q+1,q+3,q+2);}
                }
                // Visible diagonal brackets beneath the uphill side, not fake
                // solid floor. Spaced ~5m, projecting from the real cliff edge.
                if(j%6==0){
                    float sign=stage==3?-1:1;
                    Vector3 wall=new Vector3(x0-sign*(w.HalfWidth+1.6f),h0-3.1f,z0);
                    Vector3 inner=new Vector3(x0-sign*(w.HalfWidth+1.45f),h0-.57f,z0);
                    Vector3 outer=new Vector3(x0+sign*(w.HalfWidth-.18f),h0-.60f,z0);
                    Beam(b,inner,outer,.18f,beam);Beam(b,wall,outer,.14f,beam);
                }
                // A few low broken posts emphasize the exposed outer edge.
                // Only the exact visible post has contact, not the deck or empty edge.
                if(j%13==6){
                    Vector3 bottom=new Vector3(x0+(stage==3?-1:1)*(w.HalfWidth+.09f),h0-.14f,z0);
                    Beam(b,bottom,bottom+Vector3.up*.62f,.075f,beam);
                    SkyScenicCollision.Box(parent,bottom+Vector3.up*.31f,new Vector3(.10f,.62f,.10f));
                }
            }
            b.BuildMesh(parent,"Exposed ancient timber cliff walk",terrain,owned);
            return w;
        }
        static void DeckPanel(Batch b,float x0,float x1,float h0,float h1,float z0,float z1,float u,float v,float left,float right,Color col){
            float xa=Mathf.Lerp(x0,x1,u),xb=Mathf.Lerp(x0,x1,v),ha=Mathf.Lerp(h0,h1,u),hb=Mathf.Lerp(h0,h1,v),za=Mathf.Lerp(z0,z1,u),zb=Mathf.Lerp(z0,z1,v);
            int k=b.P.Count;
            b.V(new Vector3(xa+left,ha,za),col);b.V(new Vector3(xa+right,ha,za),col);
            b.V(new Vector3(xb+left,hb,zb),col);b.V(new Vector3(xb+right,hb,zb),col);
            b.Tri(k,k+2,k+1);b.Tri(k+1,k+2,k+3);
        }
        // Actual old-growth branch local positions, captured by the existing
        // forest generator after placing a species-7 tree. The vines use the
        // same coordinate convention as WoodlandCards, with no new tree.
        public struct VineTree {
            public Vector3 Position;
            public float Scale,Yaw,Tint;
            public VineTree(Vector3 position,float scale,float yaw,float tint){Position=position;Scale=scale;Yaw=yaw;Tint=tint;}
        }
        static Vector3 BranchPoint(VineTree tree,float x,float y,float z){
            float c=Mathf.Cos(tree.Yaw),s=Mathf.Sin(tree.Yaw);
            Vector3 local=new Vector3(c*x+s*z,y,-s*x+c*z);
            return tree.Position+local*tree.Scale;
        }
        static void VineLeaf(Batch b,Vector3 p,float size,float spin){
            Vector3 side=new Vector3(Mathf.Cos(spin),0,Mathf.Sin(spin))*size;
            Vector3 up=Vector3.up*size*.85f;
            int k=b.P.Count;Color tint=new Color(.65f,.82f,.62f,1);
            // Existing broadleaf atlas quadrant, not a new sprite or texture.
            b.V(p-side-up,tint,new Vector2(.075f,.52f));
            b.V(p+side-up,tint,new Vector2(.495f,.52f));
            b.V(p+side+up,tint,new Vector2(.495f,.985f));
            b.V(p-side+up,tint,new Vector2(.075f,.985f));
            b.Tri(k,k+1,k+2);b.Tri(k,k+2,k+3);
        }
        public static void CreateVines(Transform parent,int stage,List<VineTree> trees,Material terrain,List<Mesh> owned,Func<float,float> roadX,Func<float,float> roadY,float halfWidth,Func<float,float,float> topHeight){
            if(trees==null||trees.Count==0)return;
            Batch stems=new Batch(),leaves=new Batch();
            Color stem=new Color(.13f,.22f,.095f,0);
            for(int i=0;i<Mathf.Min(6,trees.Count);i++){
                VineTree tree=trees[i];
                // Anchors on the actual species-7 tapering bough/fork, not
                // floating vine planes. Three pendants per selected canopy.
                for(int k=0;k<3;k++){
                    Vector3 anchor=k==0?BranchPoint(tree,2.7f,6.1f,.30f):k==1?BranchPoint(tree,4.7f,7.15f,.60f):BranchPoint(tree,3.55f,7.95f,-1.62f);
                    float desired=4.8f+tree.Scale*1.6f+.8f*Mathf.Sin(i*2.9f+k);
                    float minY=float.NegativeInfinity;
                    // Overhanging vines above the road must remain at least
                    // 5.2m above graded road. Off-lane curtains may hang lower.
                    if(Mathf.Abs(anchor.x-roadX(anchor.z))<halfWidth+3.4f)minY=roadY(anchor.z)+5.2f;
                    float ground=topHeight(anchor.x,anchor.z);
                    if(!float.IsNaN(ground)&&!float.IsInfinity(ground))minY=Mathf.Max(minY,ground+.45f);
                    float length=Mathf.Min(desired,anchor.y-minY);
                    if(length<2f)continue;
                    Vector3 old=anchor;
                    for(int j=1;j<=7;j++){
                        float u=j/7f;
                        Vector3 p=anchor+new Vector3(Mathf.Sin(u*5+i+k)*.38f*u,-length*u,Mathf.Cos(u*3.1f+k)*.32f*u);
                        if(Mathf.Abs(p.x-roadX(p.z))<halfWidth+2.9f&&p.y<roadY(p.z)+5.2f)break;
                        float floor=topHeight(p.x,p.z);if(!float.IsNaN(floor)&&!float.IsInfinity(floor)&&p.y<floor+.35f)break;
                        Beam(stems,old,p,Mathf.Lerp(.075f,.025f,u),stem);
                        if(j>=2&&j%2==0){
                            VineLeaf(leaves,p,.33f+.08f*Mathf.Sin(i+k+j),tree.Yaw+j*1.28f);
                            VineLeaf(leaves,p,.29f,tree.Yaw+j*1.28f+Mathf.PI*.5f);
                        }
                        old=p;
                    }
                }
            }
            stems.BuildMesh(parent,"Ancient hanging vines beneath old-growth boughs",terrain,owned);
            Material woodland=Resources.Load<Material>("Materials/OriginalWoodland");
            if(woodland)leaves.BuildMesh(parent,"Small pendant vine leaves",woodland,owned);
        }
        static Vector3 RotateXZ(Vector3 p,float yaw){
            float c=Mathf.Cos(yaw),s=Mathf.Sin(yaw);
            return new Vector3(c*p.x-s*p.z,p.y,s*p.x+c*p.z);
        }
        static Vector3 At(Vector3 origin,float x,float y,float z,float yaw)=>origin+RotateXZ(new Vector3(x,y,z),yaw);
        static void StoneSpire(Batch b,Vector3 summit,float radius,float footY,int seed){
            const int around=12,rings=11;int first=b.P.Count;
            for(int row=0;row<rings;row++){
                float u=row/(rings-1f),y=Mathf.Lerp(footY,summit.y,u);
                // Nearly vertical fluted shaft, sharply tapered shoulders and
                // a small genuine rocky summit below the temple.
                float profile=Mathf.Lerp(.30f,1,S(0,.27f,u))*(1-.33f*S(.55f,.82f,u)-.36f*S(.82f,1,u));
                float sx=Mathf.Sin(seed)*1.8f*(1-u),sz=Mathf.Cos(seed)*2.1f*(1-u);
                for(int i=0;i<around;i++){
                    float a=i*2*Mathf.PI/around,rag=1+.13f*Mathf.Sin(a*5+seed)+.065f*Mathf.Cos(a*9+row*1.75f);
                    float r=radius*profile*rag;
                    float yy=y+Mathf.Sin(a*4+seed+row)*2.4f*Mathf.Sin(u*Mathf.PI);
                    Color stone=Color.Lerp(new Color(.115f,.15f,.175f,1),new Color(.25f,.295f,.30f,1),.47f+.25f*Mathf.Sin(a*3+row*1.8f));
                    Color moss=new Color(.135f,.235f,.135f,1);
                    stone=Color.Lerp(stone,moss,S(.80f,1,u)*.53f);
                    b.V(new Vector3(summit.x+Mathf.Cos(a)*r+sx,yy,summit.z+Mathf.Sin(a)*r+sz),stone);
                }
            }
            for(int j=0;j<rings-1;j++)for(int i=0;i<around;i++){
                int k=first+j*around+i,n=first+j*around+(i+1)%around,e=k+around,f=n+around;
                b.Tri(k,e,n);b.Tri(n,e,f);
            }
            int top=b.V(summit,new Color(.18f,.255f,.16f,1));
            int last=first+(rings-1)*around;
            for(int i=0;i<around;i++)b.Tri(top,last+(i+1)%around,last+i);
        }
        static void BuildingBox(Batch b,Vector3 origin,float y0,float y1,float half,float yaw,Color c){
            Vector3 a=At(origin,-half,y0,-half,yaw),d=At(origin,half,y0,-half,yaw);
            Vector3 e=At(origin,half,y0,half,yaw),f=At(origin,-half,y0,half,yaw);
            Vector3 A=At(origin,-half,y1,-half,yaw),D=At(origin,half,y1,-half,yaw);
            Vector3 E=At(origin,half,y1,half,yaw),F=At(origin,-half,y1,half,yaw);
            b.Quad(a,A,D,d,c);b.Quad(d,D,E,e,c);b.Quad(e,E,F,f,c);b.Quad(f,F,A,a,c);b.Quad(A,F,E,D,c);
        }
        static void Roof(Batch b,Vector3 origin,float y,float half,float yaw,int tier){
            // Eight eave vertices alternate corner/midpoint. Upswept corners
            // and two stepped slopes make a recognizable curved pagoda outline.
            Vector2[] outline={new Vector2(-1,-1),new Vector2(0,-1),new Vector2(1,-1),new Vector2(1,0),new Vector2(1,1),new Vector2(0,1),new Vector2(-1,1),new Vector2(-1,0)};
            int k=b.P.Count;
            for(int ring=0;ring<3;ring++){
                float size=half*(ring==0?1:ring==1?.66f:.21f);
                for(int i=0;i<outline.Length;i++){
                    float hh=y+(ring==0?(i%2==0?.34f:0):ring==1?.42f:1.04f);
                    Color slate=ring==0?new Color(.10f,.15f,.17f,0):new Color(.15f,.205f,.215f,0);
                    b.V(At(origin,outline[i].x*size,hh,outline[i].y*size,yaw),slate);
                }
            }
            for(int r=0;r<2;r++)for(int i=0;i<8;i++){
                int a=k+r*8+i,n=k+r*8+(i+1)%8,e=a+8,f=n+8;b.Tri(a,e,n);b.Tri(n,e,f);
            }
            int top=b.V(At(origin,0,y+1.25f,0,yaw),new Color(.13f,.19f,.20f,0));
            for(int i=0;i<8;i++)b.Tri(top,k+16+(i+1)%8,k+16+i);
        }
        static void Pagoda(Batch b,Batch masonry,Vector3 summit,float yaw,float scale){
            Color stone=new Color(.26f,.30f,.29f,0),wood=new Color(.31f,.205f,.135f,0),gold=new Color(.57f,.44f,.24f,0);
            BuildingBox(masonry,summit,-.10f,.48f,2.4f*scale,yaw,stone);
            // Low wet moss patches on stone foundation joints, actual narrow
            // bands with irregular heights, not green paint across the whole wall.
            for(int side=-1;side<=1;side+=2){
                float x=side*2.4f*scale;
                for(int j=0;j<4;j++){
                    float z=-1.85f*scale+j*1.18f*scale,dy=.08f+.12f*Mathf.Sin(j*2.1f+yaw+side);
                    Vector3 a=At(summit,x+side*.012f,dy,z,yaw),q=At(summit,x+side*.012f,dy,z+.36f*scale,yaw);
                    Vector3 c0=q+Vector3.up*.085f,d0=a+Vector3.up*.085f;
                    if(side<0)masonry.Quad(a,q,c0,d0,new Color(.115f,.23f,.10f,0));
                    else masonry.Quad(q,a,d0,c0,new Color(.115f,.23f,.10f,0));
                }
            }
            float y=.48f;
            for(int i=0;i<3;i++){
                float half=(1.68f-.38f*i)*scale,body=(1.85f-.28f*i)*scale;
                BuildingBox(b,summit,y,y+body,half,yaw,wood);
                // Framing beam lines, open dark openings implied by the lower
                // shade. Each tier shrinks in world units.
                for(int side=-1;side<=1;side+=2)for(int z=-1;z<=1;z+=2){
                    Vector3 a=At(summit,side*half*.91f,y,z*half*.91f,yaw);
                    Beam(b,a,a+Vector3.up*body,.10f*scale,new Color(.135f,.12f,.10f,0));
                }
                Roof(b,summit,y+body,half*1.45f,yaw,i);
                y+=body+1.28f;
            }
            Beam(b,summit+Vector3.up*(y-.18f),summit+Vector3.up*(y+.95f),.085f*scale,gold);
        }
        static void HangingFall(Batch b,Vector3 summit,float radius,float angle,int seed){
            const int cols=4,rows=22;int first=b.P.Count;
            Vector3 dir=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle)),side=new Vector3(-dir.z,0,dir.x);
            // Begin at the rock's summit rim, bow outward beyond the tapered
            // tower shell and taper into the permanent cloud sea.
            float rim=radius*.33f+.25f,bottom=78f;
            for(int j=0;j<rows;j++){
                float t=j/(rows-1f),y=Mathf.Lerp(summit.y-.10f,bottom,t);
                float bow=radius*.68f*S(0,.24f,t)+3.6f*S(.30f,1,t),width=2.4f*(1-.34f*Mathf.Sin(t*Mathf.PI));
                Vector3 p=new Vector3(summit.x+dir.x*(rim+bow),y,summit.z+dir.z*(rim+bow));
                p+=side*(Mathf.Sin(t*5+seed)*1.4f*t);
                float alpha=S(80,108,y);
                for(int k=0;k<cols;k++){
                    float u=k/(cols-1f);
                    Vector3 q=p+side*((u-.5f)*width)+dir*(Mathf.Sin(u*Mathf.PI)*.3f);
                    b.V(q,new Color(.64f+.24f*t,.60f,0,alpha),new Vector2(u,(summit.y-y)/7f));
                }
            }
            for(int j=0;j<rows-1;j++)for(int k=0;k<cols-1;k++){
                int a=first+j*cols+k,n=a+cols;b.Tri(a,n,a+1);b.Tri(a+1,n,n+1);
            }
        }
        // One rock/temple batch + one animated waterfall batch, parent-streamed
        // with the active island; nothing outside these caps is Sample-able.
        public static void Populate(Transform parent,int stage,Vector3 center,float radius,Material terrain,Material stone,List<Mesh> owned){
            if(!parent||!terrain)return;
            Batch towers=new Batch(),masonry=new Batch(),water=new Batch();
            for(int i=0;i<2;i++){
                // Temple spires flank the central route from outside the cap.
                // z offsets avoid both bridge envelopes near +/-84m.
                float sign=stage==1?1:-1;
                if(i==1)sign=-sign;
                float offset=radius+(i==0?31f:46f),zoff=i==0?28f:-34f;
                Vector3 summit=new Vector3(center.x+sign*offset,center.y+(i==0?66f+Mathf.Min(stage,8)*5f:38f+Mathf.Min(stage,8)*4f),center.z+zoff);
                float r=i==0?15.6f:12.4f;
                StoneSpire(towers,summit,r,57f,stage*17+3+i*5);
                if(i==0||stage==1)Pagoda(towers,masonry,summit,stage*.55f+i*.65f,i==0?1.12f:.92f);
                // Face the driving island so the waterfall silhouettes can be
                // seen through the valley mist rather than hidden behind rock.
                float angle=sign>0?Mathf.PI:0;
                HangingFall(water,summit,r,angle+.33f,3+stage*2+i);
            }
            towers.BuildMesh(parent,"Mist spires and tiered sky temples",terrain,owned);
            masonry.BuildMesh(parent,"Mossy ancient temple masonry",stone?stone:terrain,owned);
            Material waterfall=Resources.Load<Material>("Materials/Waterfall");
            if(waterfall)water.BuildMesh(parent,"Temple falls disappearing into clouds",waterfall,owned);
        }
    }
}
