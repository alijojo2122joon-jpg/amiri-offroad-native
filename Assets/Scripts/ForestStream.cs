using System;
using System.Collections.Generic;
using UnityEngine;
namespace AmiriOffroad.Native {
    // Measured canopy-fed stream, existing cascade and plunge pool. All positions
    // are sampled against the currently streamed rendered/physical terrain.
    // These are scenery water and banks, never a traversable water/obstacle volume.
    public sealed class ForestStream : MonoBehaviour {
        static readonly Vector2 Head = new Vector2(-470,800);
        static readonly Vector2 Flow = new Vector2(-.38268343f,-.92387953f);
        static readonly Vector2 Cross = new Vector2(-Flow.y,Flow.x);
        static readonly Vector2 Pool = new Vector2(-500,725);
        static readonly Vector2 UpperA = new Vector2(-477,842), UpperB = new Vector2(-470,832);
        static readonly Vector2 UpperC = new Vector2(-467,820), UpperD = new Vector2(-465.986759f,811.326367f);
        const int UpperRows=32, Cols=7;
        TerrainStream stream;Transform observer;IslandEnvironment environment;
        Mesh water,banks;MeshRenderer wetRenderer,bankRenderer;float nextCheck;bool built;float level;
        readonly List<Vector3> v=new List<Vector3>(980);
        readonly List<Vector2> uv=new List<Vector2>(980);
        readonly List<Color> colors=new List<Color>(980);
        readonly List<int> tris=new List<int>(5000);
        readonly List<Vector3> rv=new List<Vector3>(500);
        readonly List<Color> rc=new List<Color>(500);
        readonly List<Vector2> ru=new List<Vector2>(500);
        readonly List<int> rt=new List<int>(3000);
        public void Init(TerrainStream surface,Transform player,IslandEnvironment weather) {
            stream=surface;observer=player;environment=weather;
            var wet=Resources.Load<Material>("Materials/ForestStream");
            var rock=Resources.Load<Material>("Materials/Terrain");
            if(!stream||!observer||!wet){enabled=false;return;}
            transform.position=new Vector3(Head.x,0,Head.y);
            water=new Mesh{name="Forest creek and plunge pool"};banks=new Mesh{name="Mossy riparian rocks"};
            wetRenderer=MakePart("Animated creek water",water,wet);
            if(rock)bankRenderer=MakePart("Mossy stream banks",banks,rock);
        }
        MeshRenderer MakePart(string name,Mesh mesh,Material mat) {
            var o=new GameObject(name);o.transform.SetParent(transform,false);
            o.AddComponent<MeshFilter>().sharedMesh=mesh;
            var mr=o.AddComponent<MeshRenderer>();mr.sharedMaterial=mat;mr.enabled=false;
            mr.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;mr.receiveShadows=false;return mr;
        }
        static Vector2 Fall(float s){return Head+Flow*s+Cross*(Mathf.Sin(s*.075f)*.8f);}
        // Skip the initial 2m upslope: both measured 3m and 6m shared surfaces
        // then descend continuously into the original waterfall head.
        static Vector2 Upper(float t){
            float u=Mathf.Lerp(.073f,1,t),a=1-u;
            return UpperA*(a*a*a)+UpperB*(3*a*a*u)+UpperC*(3*a*u*u)+UpperD*(u*u*u);
        }
        float Ground(Vector2 p)=>stream.PhysicalHeight(p.x,p.y);
        Vector3 Pos(Vector2 p,float y)=>new Vector3(p.x-Head.x,y,p.y-Head.y);
        bool Ready(){
            foreach(var p in new[]{Upper(0),Upper(1),Fall(38),Fall(68),Pool+new Vector2(0,-22)})
                if(!stream.ReadyAt(new Vector3(p.x,0,p.y)))return false;
            return true;
        }
        void AddWater(Vector2 p,float h,Vector2 tex,Color c){v.Add(Pos(p,h));uv.Add(tex);colors.Add(c);}
        void Grid(int start,int rows,int cols){
            for(int j=0;j<rows-1;j++)for(int i=0;i<cols-1;i++){
                int a=start+j*cols+i,b=a+cols;
                // Two-sided water material avoids any orientation sensitivity on slopes.
                tris.Add(a);tris.Add(b);tris.Add(a+1);tris.Add(a+1);tris.Add(b);tris.Add(b+1);
            }
        }
        void AddFlow(Func<float,Vector2> curve,int rows){
            int start=v.Count;float length=0;Vector2 prev=curve(0);
            for(int j=0;j<rows;j++){
                float t=j/(rows-1f);Vector2 center=curve(t);
                if(j>0)length+=Vector2.Distance(prev,center);prev=center;
                Vector2 dir=(curve(Mathf.Min(1,t+.012f))-curve(Mathf.Max(0,t-.012f))).normalized;
                Vector2 side=new Vector2(-dir.y,dir.x);
                float width=Mathf.Lerp(3.0f,1.7f,t)+Mathf.Sin(t*Mathf.PI)*.65f;
                for(int i=0;i<Cols;i++){
                    float u=i/(Cols-1f);Vector2 p=center+side*((u-.5f)*width);
                    float h=Ground(p)+Mathf.Lerp(.53f,.48f,t);
                    float fade=Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,.14f,t));
                    AddWater(p,h,new Vector2(u,length*.32f),new Color(0,.42f,.5f,fade));
                }
            }
            Grid(start,rows,Cols);
        }
        void AddPool(){
            // Real horizontal plunge-pool surface on the measured valley floor.
            // Depth and irregular edge fade are evaluated from the shared triangles,
            // plus normal depth-testing against terrain; no water on higher banks.
            const int nx=17,nz=35;int start=v.Count;
            for(int j=0;j<nz;j++)for(int i=0;i<nx;i++){
                float a=i/(nx-1f),b=j/(nz-1f);
                Vector2 p=new Vector2(Mathf.Lerp(-510,-490,a),Mathf.Lerp(701,747,b));
                float depth=Mathf.Max(0,level-Ground(p));
                Vector2 q=new Vector2((p.x-Pool.x)/10,(p.y-Pool.y)/24);
                float boundary=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.80f,1.05f,q.magnitude));
                float alpha=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.02f,.30f,depth))*boundary;
                AddWater(p,level+.018f,new Vector2(p.x*.25f,p.y*.25f),new Color(1,.28f,Mathf.Clamp01(depth/3),alpha));
            }
            Grid(start,nz,nx);
        }
        void Rock(Vector2 p,float radius,float height,int seed){
            // Existing road corridor has absolute priority over scenery.
            if(stream.Map.NearRoad(p.x,p.y,out float unusedHeight,out float unusedDistance))return;
            const int n=7;int start=rv.Count;float y=Ground(p);
            for(int tier=0;tier<3;tier++){
                float h=tier==0?-.32f*height:tier==1?.40f*height:height;
                float r=tier==0?.86f:tier==1?1:.42f;
                for(int j=0;j<n;j++){
                    float a=2*Mathf.PI*j/n, jag=1+.14f*Mathf.Sin(seed*2.7f+j*4.2f+tier*1.35f);
                    Vector2 q=p+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*radius*r*jag;
                    rv.Add(Pos(q,y+h+.10f*height*Mathf.Cos(j*2.2f+seed)));
                    rc.Add(Color.Lerp(new Color(.35f,.35f,.31f,1),new Color(.23f,.32f,.17f,1),tier*.38f+.09f*Mathf.Sin(seed+j)));
                    ru.Add(Vector2.zero);
                }
            }
            for(int tier=0;tier<2;tier++)for(int j=0;j<n;j++){
                int a=start+tier*n+j,b=start+(tier+1)*n+j,c=start+tier*n+(j+1)%n,d=start+(tier+1)*n+(j+1)%n;
                rt.Add(a);rt.Add(b);rt.Add(c);rt.Add(c);rt.Add(b);rt.Add(d);
            }
            int top=rv.Count;rv.Add(Pos(p,y+height*1.05f));rc.Add(new Color(.26f,.34f,.19f,1));ru.Add(Vector2.zero);
            for(int j=0;j<n;j++){rt.Add(top);rt.Add(start+2*n+(j+1)%n);rt.Add(start+2*n+j);}
        }
        void AddBanks(){
            if(!bankRenderer)return;
            for(int j=0;j<7;j++){
                float t=.05f+j*.14f;Vector2 p=Upper(t);
                Vector2 dir=(Upper(Mathf.Min(1,t+.025f))-Upper(Mathf.Max(0,t-.025f))).normalized;
                Vector2 side=new Vector2(-dir.y,dir.x);
                for(int k=-1;k<=1;k+=2){
                    Vector2 q=p+side*k*(2.15f+.23f*Mathf.Sin(j*2.1f+k));
                    Rock(q,.68f+.28f*Mathf.Abs(Mathf.Sin(j*1.77f+k)),.44f+.35f*Mathf.Abs(Mathf.Cos(j*2.85f+k)),j*13+k);
                }
            }
            for(int j=0;j<12;j++){
                float a=j*Mathf.PI/6;Vector2 p=Pool+new Vector2(Mathf.Cos(a)*(5.7f+.5f*Mathf.Sin(j*2.1f)),Mathf.Sin(a)*13);
                float h=Ground(p);
                if(h<level-1.6f||h>level+3.1f)continue;
                Rock(p,.75f+.43f*Mathf.Abs(Mathf.Sin(j*3.2f)),.62f+.48f*Mathf.Abs(Mathf.Cos(j*2.7f)),j+91);
            }
        }
        void Rebuild(){
            v.Clear();uv.Clear();colors.Clear();tris.Clear();rv.Clear();ru.Clear();rc.Clear();rt.Clear();
            // A measured shallow sill at the base is covered by the still plunge pool
            // rather than depicting a stream flowing uphill over the lip.
            float lip=Ground(Fall(66));for(int i=1;i<=16;i++)lip=Mathf.Max(lip,Ground(Fall(66+i*.375f)));
            level=Mathf.Clamp(lip+.12f,50,58);
            AddFlow(Upper,UpperRows);AddPool();AddBanks();
            water.Clear();water.SetVertices(v);water.SetUVs(0,uv);water.SetColors(colors);water.SetTriangles(tris,0);water.RecalculateNormals();water.RecalculateBounds();
            banks.Clear();if(rv.Count>0){banks.SetVertices(rv);banks.SetUVs(0,ru);banks.SetColors(rc);banks.SetTriangles(rt,0);banks.RecalculateNormals();banks.RecalculateBounds();}
            built=true;
        }
        void LateUpdate(){
            if(!observer||!wetRenderer||Time.unscaledTime<nextCheck)return;
            nextCheck=Time.unscaledTime+.30f;
            Vector3 p=observer.position;float x=p.x-Head.x,z=p.z-Head.y;
            int quality=environment?environment.Quality:1;
            float limit=quality==2?500:quality==1?360:250;
            bool ready=x*x+z*z<limit*limit&&Ready();
            if(ready&&!built)Rebuild();if(!ready)built=false;
            wetRenderer.enabled=ready&&built;
            if(bankRenderer)bankRenderer.enabled=ready&&built&&rv.Count>0;
        }
        void OnDestroy(){if(water)Destroy(water);if(banks)Destroy(banks);}
    }
}
