using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
namespace AmiriOffroad.Native {
    // The floating-island campaign has no floor or terrain below the islands.
    // These are visual meshes only: an opaque, billowing cloud ocean and an
    // optional translucent upper sheet with crossed soft cloud banks.
    public sealed class SkyCloudSea : MonoBehaviour {
        const int Segments=64;
        static readonly float[] Rings={18,36,58,84,118,158,205,264,335,420,525,650,800,980,1210,1500,1900,2450,3200,4200};
        const float BankCell=165f;
        Transform player;Camera view;float seaHeight;
        Mesh baseMesh,upperMesh;MeshRenderer baseRenderer,upperRenderer;Transform baseTransform,upperTransform;
        Material baseMaterial,upperMaterial;
        readonly List<Vector3> vertices=new List<Vector3>(1700);
        readonly List<Vector2> uv=new List<Vector2>(1700),meta=new List<Vector2>(1700);
        readonly List<int> triangles=new List<int>(9600);
        readonly List<Bank> banks=new List<Bank>(100);
        int appliedQuality=-1,previousI=int.MinValue,previousJ=int.MinValue;
        bool initialized;float nextTint;
        public int Quality {get;set;}=1;
        public Color Tint {get;set;}=Color.white;
        struct Bank {public float x,z,seed,score;}
        static float Hash(int i,int j){unchecked{uint h=(uint)(i*374761393+j*668265263+1337);h=(h^(h>>13))*1274126177;h^=h>>16;return h/4294967296f;}}
        public void Init(Transform player,Camera camera,float baseHeight){
            this.player=player;view=camera;seaHeight=baseHeight;
            var template=Resources.Load<Material>("Materials/CloudOcean");
            if(template){baseMaterial=new Material(template);upperMaterial=new Material(template);}
            else{
                Shader shader=Shader.Find("Amiri/CloudOcean");
                if(!shader){Debug.LogError("Cloud Ocean material missing; prepare native resources before Build");return;}
                baseMaterial=new Material(shader);upperMaterial=new Material(shader);
                var noise=Resources.Load<Texture2D>("Materials/SurfaceDetail");
                if(noise){baseMaterial.SetTexture("_Detail",noise);upperMaterial.SetTexture("_Detail",noise);}
            }
            baseMaterial.name="Opaque cloud sea";upperMaterial.name="Soft upper cloud banks";
            baseMaterial.SetFloat("_Layer",0);baseMaterial.SetFloat("_DepthWrite",1);baseMaterial.SetFloat("_SrcBlend",(float)BlendMode.One);baseMaterial.SetFloat("_DstBlend",(float)BlendMode.Zero);baseMaterial.renderQueue=(int)RenderQueue.Geometry+11;
            upperMaterial.SetFloat("_Layer",1);upperMaterial.SetFloat("_DepthWrite",0);upperMaterial.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha);upperMaterial.SetFloat("_DstBlend",(float)BlendMode.OneMinusSrcAlpha);upperMaterial.renderQueue=(int)RenderQueue.Transparent+28;
            baseTransform=CreateLayer("Opaque rolling cloud ocean",baseMaterial,out baseMesh,out baseRenderer);
            upperTransform=CreateLayer("Upper cloud wisps and banks",upperMaterial,out upperMesh,out upperRenderer);
            initialized=true;BuildDisc();Upload(baseMesh);Refresh(true);
        }
        Transform CreateLayer(string label,Material material,out Mesh mesh,out MeshRenderer renderer){
            var go=new GameObject(label);go.transform.SetParent(transform,false);
            var filter=go.AddComponent<MeshFilter>();renderer=go.AddComponent<MeshRenderer>();
            mesh=new Mesh{name=label};mesh.MarkDynamic();filter.sharedMesh=mesh;
            renderer.sharedMaterial=material;renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;renderer.lightProbeUsage=LightProbeUsage.Off;renderer.reflectionProbeUsage=ReflectionProbeUsage.Off;
            return go.transform;
        }
        void AddVertex(Vector3 p,float u,float v,float type,float seed){vertices.Add(p);uv.Add(new Vector2(u,v));meta.Add(new Vector2(type,seed));}
        void Tri(int a,int b,int c){triangles.Add(a);triangles.Add(b);triangles.Add(c);}
        void BuildDisc(){
            vertices.Clear();uv.Clear();meta.Clear();triangles.Clear();
            AddVertex(Vector3.zero,.5f,.5f,0,0);
            for(int ring=0;ring<Rings.Length;ring++){
                float r=Rings[ring];
                for(int k=0;k<Segments;k++){
                    float a=2*Mathf.PI*k/Segments;
                    Vector3 p=new Vector3(r*Mathf.Cos(a),0,r*Mathf.Sin(a));
                    AddVertex(p,.5f+p.x/8400f,.5f+p.z/8400f,0,0);
                }
            }
            for(int k=0;k<Segments;k++)Tri(0,1+(k+1)%Segments,1+k);
            for(int ring=1;ring<Rings.Length;ring++){
                int inner=1+(ring-1)*Segments,outer=inner+Segments;
                for(int k=0;k<Segments;k++){
                    int next=(k+1)%Segments;
                    Tri(inner+k,outer+next,outer+k);Tri(inner+k,inner+next,outer+next);
                }
            }
        }
        void AddBanks(int centerI,int centerJ,int quality){
            banks.Clear();
            int half=quality==2?5:4,limit=quality==2?18:8;
            float ax=centerI*BankCell,az=centerJ*BankCell;
            for(int j=centerJ-half;j<=centerJ+half;j++)for(int i=centerI-half;i<=centerI+half;i++){
                float seed=Hash(i*17+97,j*23+211);if(seed<.34f)continue;
                float x=(i+.5f)*BankCell+(Hash(i+72,j-31)-.5f)*BankCell*.54f;
                float z=(j+.5f)*BankCell+(Hash(i-91,j+61)-.5f)*BankCell*.54f;
                float distance=Vector2.Distance(new Vector2(ax,az),new Vector2(x,z));if(distance>900)continue;
                banks.Add(new Bank{x=x,z=z,seed=seed,score=distance-seed*44});
            }
            banks.Sort((a,b)=>a.score.CompareTo(b.score));
            int count=Mathf.Min(limit,banks.Count);
            for(int i=0;i<count;i++){
                Bank bank=banks[i];float width=Mathf.Lerp(110,215,bank.seed),height=Mathf.Lerp(9,15,bank.seed);
                Vector3 center=new Vector3(bank.x-ax,0,bank.z-az);
                // The upper mesh origin is seaHeight+8. Bank bottom may enter
                // the opaque ocean; scene ZTest hides hidden portions.
                for(int plane=0;plane<2;plane++){
                    float angle=bank.seed*6.283185f+plane*Mathf.PI*.5f;
                    Vector3 side=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*width*.5f;
                    int first=vertices.Count;
                    Vector3 bed=center-Vector3.up*3;
                    AddVertex(bed-side,0,0,1,bank.seed);AddVertex(bed+side,1,0,1,bank.seed);
                    AddVertex(bed-side+Vector3.up*height,0,1,1,bank.seed);AddVertex(bed+side+Vector3.up*height,1,1,1,bank.seed);
                    Tri(first,first+2,first+1);Tri(first+1,first+2,first+3);
                }
            }
        }
        void Upload(Mesh mesh){
            mesh.Clear(false);mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.SetUVs(1,meta);mesh.SetTriangles(triangles,0,false);
            // Shader displaces the mesh upward, with bounded height. Include
            // that range so culling never reveals a missing patch.
            mesh.bounds=new Bounds(new Vector3(0,8,0),new Vector3(8500,50,8500));
        }
        void Refresh(bool force){
            if(!initialized)return;
            Vector3 p=view?view.transform.position:player?player.position:Vector3.zero;
            int quality=Mathf.Clamp(Quality,0,2);
            int i=Mathf.RoundToInt(p.x/BankCell),j=Mathf.RoundToInt(p.z/BankCell);
            bool anchorChanged=i!=previousI||j!=previousJ;
            bool qualityChanged=quality!=appliedQuality;
            if(force||anchorChanged||qualityChanged){
                previousI=i;previousJ=j;appliedQuality=quality;
                baseTransform.position=new Vector3(i*BankCell,seaHeight,j*BankCell);
                upperTransform.position=new Vector3(i*BankCell,seaHeight+8,j*BankCell);
                baseMaterial.SetFloat("_CloudQuality",quality);upperMaterial.SetFloat("_CloudQuality",quality);
                if(quality>0){BuildDisc();AddBanks(i,j,quality);Upload(upperMesh);}
                baseRenderer.enabled=true;upperRenderer.enabled=quality>0;
            }
            if(force||Time.unscaledTime>=nextTint){
                nextTint=Time.unscaledTime+.15f;
                baseMaterial.SetColor("_CloudTint",Tint);upperMaterial.SetColor("_CloudTint",Tint);
                // MobileSky reads this only while a cloud campaign is alive.
                // Match distant fog color at and below the visible horizon.
                Color fog=RenderSettings.fogColor;
                Shader.SetGlobalVector("_AmiriCloudSeaSky",new Vector4(fog.r,fog.g,fog.b,1));
            }
        }
        void LateUpdate(){Refresh(false);}
        void OnEnable(){if(initialized)Refresh(true);}
        void OnDisable(){if(baseRenderer)baseRenderer.enabled=false;if(upperRenderer)upperRenderer.enabled=false;Shader.SetGlobalVector("_AmiriCloudSeaSky",Vector4.zero);}
        void OnDestroy(){
            Shader.SetGlobalVector("_AmiriCloudSeaSky",Vector4.zero);
            if(baseMesh)Destroy(baseMesh);if(upperMesh)Destroy(upperMesh);if(baseMaterial)Destroy(baseMaterial);if(upperMaterial)Destroy(upperMaterial);
        }
    }
}
