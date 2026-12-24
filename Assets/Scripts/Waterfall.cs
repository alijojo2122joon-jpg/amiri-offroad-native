using UnityEngine;
namespace AmiriOffroad.Native {
    // Scenic cascade on a measured, off-trail escarpment in the existing island.
    // No collision, terrain modification or gameplay-water volume is introduced.
    public sealed class Waterfall : MonoBehaviour {
        static readonly Vector2 Head = new(-470,800);
        static readonly Vector2 Flow = new(-.38268343f,-.92387953f);
        static readonly Vector2 Side = new(-Flow.y,Flow.x);
        const float Start=-12, End=68;
        const int Rows=61, Cols=7;
        TerrainStream stream; Transform observer; IslandEnvironment weather;
        Mesh sheet, mist; MeshRenderer sheetRenderer,mistRenderer; Material mistMaterial;
        float nextCheck; bool built;
        readonly Vector3[] vertices=new Vector3[Rows*Cols];
        readonly Vector2[] uv=new Vector2[Rows*Cols];
        readonly Color[] colors=new Color[Rows*Cols];
        readonly int[] triangles=new int[(Rows-1)*(Cols-1)*6];
        public void Init(TerrainStream surface, Transform player, IslandEnvironment environment) {
            stream=surface;observer=player;weather=environment;
            var material=Resources.Load<Material>("Materials/Waterfall");
            if(!stream||!observer||!material){enabled=false;return;}
            transform.position=new Vector3(Head.x,0,Head.y);
            sheet=new Mesh{name="Cliff-hugging cascade"};
            var water=new GameObject("Falling water");water.transform.SetParent(transform,false);
            water.AddComponent<MeshFilter>().sharedMesh=sheet;
            sheetRenderer=water.AddComponent<MeshRenderer>();sheetRenderer.sharedMaterial=material;
            sheetRenderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;sheetRenderer.receiveShadows=false;sheetRenderer.enabled=false;
            mist=new Mesh{name="Waterfall base spray"};
            var vapor=new GameObject("Waterfall spray");vapor.transform.SetParent(transform,false);
            vapor.AddComponent<MeshFilter>().sharedMesh=mist;
            mistMaterial=new Material(material);mistMaterial.SetFloat("_Mist",1);
            mistRenderer=vapor.AddComponent<MeshRenderer>();mistRenderer.sharedMaterial=mistMaterial;
            mistRenderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;mistRenderer.receiveShadows=false;mistRenderer.enabled=false;
        }
        Vector2 At(float d){float bend=Mathf.Sin(d*.075f)*.8f;return Head+Flow*d+Side*bend;}
        Vector3 Pos(Vector2 xz,float gap)=>new(xz.x-Head.x,stream.PhysicalHeight(xz.x,xz.y)+gap,xz.y-Head.y);
        bool SurfaceReady(){
            // The chosen face crosses at most two terrain chunks; check along the
            // entire cascade, not just the head, to avoid mismatching streamed mesh.
            for(int i=0;i<5;i++){Vector2 p=At(Mathf.Lerp(Start,End,i/4f));if(!stream.ReadyAt(new Vector3(p.x,0,p.y)))return false;}
            return true;
        }
        void Rebuild(){
            for(int j=0;j<Rows;j++){
                float s=Mathf.Lerp(Start,End,j/(Rows-1f));
                var center=At(s);
                float rise=Mathf.SmoothStep(0,1,Mathf.InverseLerp(-8,10,s));
                float crest=Mathf.SmoothStep(0,1,Mathf.InverseLerp(51,68,s));
                float width=Mathf.Lerp(1.7f,3.8f,rise)+crest*1.6f;
                float above=.48f+rise*.66f*(1-crest*.75f);
                for(int i=0;i<Cols;i++){
                    int k=j*Cols+i;float u=i/(Cols-1f),dist=(u-.5f)*width;
                    Vector2 xz=center+Side*dist;
                    vertices[k]=Pos(xz,above);
                    uv[k]=new Vector2(u,(s-Start)/7f);
                    float fade=Mathf.SmoothStep(0,1,Mathf.InverseLerp(Start,Start+7,s))*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(64,End,s)));
                    colors[k]=new Color(crest,rise,0,fade);
                }
            }
            int q=0;for(int z=0;z<Rows-1;z++)for(int x=0;x<Cols-1;x++){int a=z*Cols+x,b=a+Cols;
                triangles[q++]=a;triangles[q++]=b;triangles[q++]=a+1;triangles[q++]=a+1;triangles[q++]=b;triangles[q++]=b+1;
            }
            sheet.Clear();sheet.vertices=vertices;sheet.uv=uv;sheet.colors=colors;sheet.triangles=triangles;sheet.RecalculateNormals();sheet.RecalculateBounds();
            BuildMist();
            built=true;
        }
        void BuildMist(){
            Vector2 foot=At(62);Vector3 basePos=Pos(foot,.65f);
            // Three crossed, softly faded vapor sheets; no particle simulation.
            var v=new Vector3[12];var u=new Vector2[12];var t=new int[18];var c=new Color[12];
            for(int i=0;i<3;i++){
                float a=(i*.333333f)*Mathf.PI;Vector3 side=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*7;
                Vector3 bottom=basePos-Vector3.up*.35f, top=basePos+Vector3.up*10;
                int o=i*4;
                v[o]=bottom-side;v[o+1]=bottom+side;v[o+2]=top-side;v[o+3]=top+side;
                u[o]=new Vector2(0,0);u[o+1]=new Vector2(1,0);u[o+2]=new Vector2(0,1);u[o+3]=new Vector2(1,1);
                for(int k=0;k<4;k++)c[o+k]=Color.white;
                int j=i*6;t[j]=o;t[j+1]=o+2;t[j+2]=o+1;t[j+3]=o+1;t[j+4]=o+2;t[j+5]=o+3;
            }
            mist.Clear();mist.vertices=v;mist.uv=u;mist.colors=c;mist.triangles=t;mist.RecalculateNormals();mist.RecalculateBounds();
        }
        void LateUpdate(){
            if(!observer||!sheetRenderer||Time.unscaledTime<nextCheck)return;
            nextCheck=Time.unscaledTime+.25f;
            Vector3 p=observer.position;Vector2 from=new(p.x-Head.x,p.z-Head.y);
            int quality=weather?weather.Quality:1;
            float limit=quality==2?570:quality==1?410:270;
            bool ready=from.sqrMagnitude<limit*limit&&SurfaceReady();
            if(ready&&!built)Rebuild();
            // Rebuild on returning to streaming range because the tile may have
            // unloaded and acquired a different detail level.
            if(!ready)built=false;
            sheetRenderer.enabled=ready&&built;
            mistRenderer.enabled=ready&&built&&quality>0;
        }
        void OnDestroy(){if(sheet)Destroy(sheet);if(mist)Destroy(mist);if(mistMaterial)Destroy(mistMaterial);}
    }
}
