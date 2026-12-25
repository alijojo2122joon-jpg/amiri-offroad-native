using System;
using System.Collections.Generic;
using UnityEngine;

namespace AmiriOffroad.Native {
    // Player-owned equipment, saved independently per selected vehicle.
    public sealed class GarageEquipmentConfig {
        public static readonly string[] Items={"Roof rack + spotlights","Fuel jerry cans","Cargo crate","Travel bag","Spare wheel","Front bull bar","Raised snorkel"};
        public static readonly string[] Countries={"None","Afghanistan","Albania","Iran","Tajikistan","Pakistan","Turkey","Uzbekistan","India","China","Russia","Germany","France","Italy","Spain","Netherlands","Sweden","United Kingdom","United States","Canada","Japan","Saudi Arabia","United Arab Emirates","Kazakhstan","Brazil"};
        const string Prefix="amiri.native.equipment.v1.";
        public int Bits {get;private set;} public int Flag {get;private set;}
        readonly string key;
        public GarageEquipmentConfig(bool bmw){key=Prefix+(bmw?"bmw.":"cruiser.");Bits=PlayerPrefs.GetInt(key+"bits",0)&127;Flag=Mathf.Clamp(PlayerPrefs.GetInt(key+"flag",0),0,Countries.Length-1);}
        public bool Has(int i)=>i>=0&&i<Items.Length&&(Bits&(1<<i))!=0;
        public void Toggle(int i){if(i<0||i>=Items.Length)return;Bits^=1<<i;Save();}
        public void SetFlag(int i){Flag=Mathf.Clamp(i,0,Countries.Length-1);Save();}
        void Save(){PlayerPrefs.SetInt(key+"bits",Bits);PlayerPrefs.SetInt(key+"flag",Flag);PlayerPrefs.Save();}
    }

    // Model-local mesh attachments. One batched colored mesh, one animated flag
    // mesh, two optional shadowless roof lights. No additional colliders.
    public sealed class VehicleEquipment : MonoBehaviour {
        public GarageEquipmentConfig Config {get;private set;}
        Bounds modelBounds; float roofY,roofZ,roofHalfWidth,roofHalfLength;
        bool bmw,lights;
        Mesh hardware,cloth;Material hardwareMat,flagMat;
        Texture2D flagTexture;
        GameObject contents;Transform flagTransform;
        Light[] extraLights=Array.Empty<Light>();
        Vector3[] flagVertices;bool built;
        const int FlagColumns=12,FlagRows=6;
        static Color32 Metal=new Color32(39,43,45,255),Steel=new Color32(107,112,112,255),Tire=new Color32(30,29,28,255),Wood=new Color32(122,84,49,255),Fuel=new Color32(139,34,26,255),Bag=new Color32(56,72,46,255),Lens=new Color32(229,224,195,255);
        public static VehicleEquipment Attach(Transform root,Transform model,bool bmw){
            var o=new GameObject("Garage equipment");o.transform.SetParent(root,false);
            var e=o.AddComponent<VehicleEquipment>();e.bmw=bmw;e.Config=new GarageEquipmentConfig(bmw);e.Measure(model);e.Rebuild();return e;
        }
        void Measure(Transform model){
            var rs=model.GetComponentsInChildren<Renderer>(true);bool found=false;
            foreach(var r in rs){
                if(r.name.ToLowerInvariant().Contains("wheel"))continue;
                var b=r.localBounds;
                for(int j=0;j<8;j++){var p=b.center+Vector3.Scale(b.extents,new Vector3((j&1)==0?-1:1,(j&2)==0?-1:1,(j&4)==0?-1:1));p=transform.InverseTransformPoint(r.transform.TransformPoint(p));if(!found){modelBounds=new Bounds(p,Vector3.zero);found=true;}else modelBounds.Encapsulate(p);}
            }
            if(!found)modelBounds=new Bounds(new Vector3(0,1.05f,0),new Vector3(1.85f,2.1f,4.45f));
            // Highest wide, nearly flat band of actual model vertices.
            // Readable model meshes get a measured footprint; imported non-readable
            // meshes fall back to model-relative dimensions, not world constants.
            int bins=48;float[,] top=new float[bins,3];for(int a=0;a<bins;a++)for(int s=0;s<3;s++)top[a,s]=-1000;
            float lane=Mathf.Clamp(modelBounds.extents.x*.42f,.22f,.48f);
            foreach(var f in model.GetComponentsInChildren<MeshFilter>(true)){
                var m=f.sharedMesh;if(!m||!m.isReadable||f.name.ToLowerInvariant().Contains("wheel"))continue;
                foreach(var v in m.vertices){Vector3 p=transform.InverseTransformPoint(f.transform.TransformPoint(v));int index=Mathf.Clamp((int)((p.z-modelBounds.min.z)/Mathf.Max(.001f,modelBounds.size.z)*bins),0,bins-1);for(int s=0;s<3;s++)if(Mathf.Abs(p.x-(s-1)*lane)<lane*.72f)top[index,s]=Mathf.Max(top[index,s],p.y);}
            }
            int start=-1,bestStart=-1,bestEnd=-1;float sum=0,bestY=0;
            for(int z=0;z<=bins;z++){
                float low=z<bins?Mathf.Min(top[z,0],Mathf.Min(top[z,1],top[z,2])):-1000,high=z<bins?Mathf.Max(top[z,0],Mathf.Max(top[z,1],top[z,2])):0;
                bool good=low>modelBounds.min.y+modelBounds.size.y*.73f&&high-low<.22f;
                if(good){if(start<0){start=z;sum=0;}sum+=top[z,1];}
                else if(start>=0){if(z-start>bestEnd-bestStart){bestStart=start;bestEnd=z;bestY=sum/(z-start);}start=-1;}
            }
            if(bestStart>=0&&bestEnd-bestStart>=4){roofY=bestY;roofZ=modelBounds.min.z+(bestStart+bestEnd)*.5f/bins*modelBounds.size.z;roofHalfLength=Mathf.Clamp((bestEnd-bestStart)*.42f/bins*modelBounds.size.z,.48f,1.15f);}
            else{roofY=modelBounds.max.y-.035f;roofZ=modelBounds.center.z-modelBounds.size.z*.08f;roofHalfLength=Mathf.Clamp(modelBounds.size.z*.22f,.45f,1.1f);}
            roofHalfWidth=Mathf.Clamp(modelBounds.extents.x*.78f,.48f,.85f);
        }
        void ClearVisuals(){
            if(contents){contents.SetActive(false);Destroy(contents);}if(hardware)Destroy(hardware);if(cloth)Destroy(cloth);
            if(hardwareMat)Destroy(hardwareMat);if(flagMat)Destroy(flagMat);if(flagTexture)Destroy(flagTexture);
            hardware=null;cloth=null;hardwareMat=null;flagMat=null;flagTexture=null;flagTransform=null;extraLights=Array.Empty<Light>();
        }
        public void Reload(){Config=new GarageEquipmentConfig(bmw);Rebuild();}
        public void Rebuild(){
            ClearVisuals();contents=new GameObject("Fitted accessories");contents.transform.SetParent(transform,false);
            MeshBuilder b=new MeshBuilder();float rackY=roofY+.14f;
            float hx=roofHalfWidth,hz=roofHalfLength,rz=roofZ,y=Config.Has(0)?rackY+.045f:roofY+.018f;
            if(Config.Has(0)){
                foreach(float side in new[]{-1f,1f}){
                    b.Tube(new Vector3(side*hx,rackY,rz-hz),new Vector3(side*hx,rackY,rz+hz),.029f,.029f,Metal,8);
                    foreach(float end in new[]{-1f,1f})b.Box(new Vector3(side*hx*.88f,roofY+.055f,rz+end*hz*.82f),new Vector3(.075f,.16f,.085f),Metal);
                }
                for(int k=0;k<5;k++)b.Tube(new Vector3(-hx,rackY,rz-hz+k*hz*.5f),new Vector3(hx,rackY,rz-hz+k*hz*.5f),.022f,.022f,Metal,8);
                for(int k=0;k<4;k++){
                    float x=(k-1.5f)*hx*.48f,z=rz+hz-.06f,ly=rackY+.105f;
                    b.Box(new Vector3(x,ly,z),new Vector3(.22f,.17f,.14f),Metal);b.Box(new Vector3(x,ly,z+.076f),new Vector3(.18f,.13f,.022f),Lens);
                }
                extraLights=new Light[2];for(int k=0;k<2;k++){var o=new GameObject("Roof projector "+(k+1));o.transform.SetParent(contents.transform,false);o.transform.localPosition=new Vector3((k==0?-.5f:.5f)*hx,rackY+.105f,rz+hz+.05f);o.transform.localRotation=Quaternion.Euler(7,0,0);var l=o.AddComponent<Light>();l.type=LightType.Spot;l.range=31;l.spotAngle=48;l.intensity=1.3f;l.color=new Color(1,.92f,.78f);l.shadows=LightShadows.None;l.enabled=lights;extraLights[k]=l;}
            }
            // Cargo occupies a measured roof grid so combined equipment cannot overlap.
            // Fuel cans rear row, crate and bag front row.
            float rowDepth=Mathf.Min(.44f,hz*.82f),slotWidth=hx*.83f;
            if(Config.Has(1)){
                for(int k=0;k<2;k++){Vector3 cp=new Vector3((k==0?-.26f:.26f)*hx,y+.105f,rz-hz*.48f);b.Box(cp,new Vector3(Mathf.Min(.32f,hx*.45f),.20f,rowDepth),Fuel);b.Box(cp+new Vector3(0,.12f,.055f),new Vector3(.13f,.045f,.035f),Metal);b.Box(cp+new Vector3(.07f,.11f,.09f),new Vector3(.055f,.045f,.065f),Steel);b.Box(cp+new Vector3(0,.102f,0),new Vector3(.045f,.012f,rowDepth+.02f),Metal);}
            }
            if(Config.Has(2)){float x=Config.Has(3)?-hx*.47f:0;Vector3 p=new Vector3(x,y+.12f,rz+hz*.40f);float cw=Config.Has(3)?slotWidth:Mathf.Min(hx*1.45f,.93f);b.Box(p,new Vector3(cw,.235f,rowDepth),Wood);foreach(float s in new[]{-.35f,.35f})b.Box(p+new Vector3(cw*s,.125f,0),new Vector3(.036f,.028f,rowDepth+.035f),Steel);b.Box(p+new Vector3(0,.015f,rowDepth*.52f),new Vector3(cw*.72f,.030f,.025f),Metal);}
            if(Config.Has(3)){float x=Config.Has(2)?hx*.47f:0;Vector3 p=new Vector3(x,y+.14f,rz+hz*.40f);float bw=Config.Has(2)?slotWidth:Mathf.Min(hx*1.35f,.85f);b.Box(p,new Vector3(bw,.27f,rowDepth),Bag);foreach(float s in new[]{-.28f,.28f})b.Box(p+new Vector3(bw*s,.142f,0),new Vector3(.045f,.018f,rowDepth+.035f),Metal);b.Box(p+new Vector3(0,.16f,0),new Vector3(.12f,.038f,.052f),Metal);}
            float rear=modelBounds.min.z,front=modelBounds.max.z,sideX=modelBounds.extents.x;
            if(Config.Has(4)){
                float r=bmw?.33f:.43f,th=.22f;Vector3 center;Vector3 axis;if(bmw){center=new Vector3(0,y+th*.5f+.02f,rz-hz*.4f);axis=Vector3.up;}else{center=new Vector3(0,Mathf.Max(modelBounds.min.y+.60f,roofY*.60f),rear-th*.5f-.04f);axis=Vector3.forward;}
                if(bmw&&(Config.Has(1)||Config.Has(2)||Config.Has(3))) { center.z=rz-hz-.10f;center.y=y+.34f; }
                b.TireRing(center,axis,r,th);
            }
            float fy=modelBounds.min.y+modelBounds.size.y*.37f,bz=front+.13f;
            if(Config.Has(5)){
                float bw=sideX*.90f;Vector3 ll=new Vector3(-bw,fy-.20f,bz),rr=new Vector3(bw,fy-.20f,bz);
                b.Tube(ll,rr,.045f,.045f,Metal,10);b.Tube(ll+Vector3.up*.46f,rr+Vector3.up*.46f,.036f,.036f,Metal,10);
                foreach(float s in new[]{-1f,1f}){b.Tube(new Vector3(s*bw*.78f,fy-.20f,bz),new Vector3(s*bw*.78f,fy+.28f,bz),.04f,.04f,Metal,10);b.Box(new Vector3(s*bw*.78f,fy-.20f,bz-.10f),new Vector3(.08f,.08f,.27f),Steel);}
            }
            if(Config.Has(6)){
                float x=modelBounds.max.x+.025f,z=roofZ+hz*.80f;Vector3 a=new Vector3(x,Mathf.Max(fy,roofY-1.12f),z+.20f),q=new Vector3(x,roofY+.08f,z);
                b.Tube(a,q,.058f,.054f,Metal,12);b.Box(q+new Vector3(0,.01f,.08f),new Vector3(.16f,.14f,.24f),Metal);b.Box(q+new Vector3(0,.082f,.10f),new Vector3(.145f,.022f,.19f),Steel);
            }
            if(Config.Flag>0){
                // Original long right-front bumper whip with spring and flag.
                float ax=modelBounds.max.x*.82f,az=front+(Config.Has(5)?.13f:-.04f),ay=fy+(Config.Has(5)?.25f:.04f);
                Vector3 mount=new Vector3(ax,ay,az);b.Box(mount-Vector3.up*.025f,new Vector3(.16f,.055f,.15f),Metal);
                b.Tube(mount,mount+Vector3.up*.18f,.035f,.026f,Steel,10);
                for(int k=0;k<7;k++)b.Tube(mount+Vector3.up*(.018f+k*.018f),mount+Vector3.up*(.026f+k*.018f),.041f,.041f,Metal,12);
                Vector3 whip=mount+Vector3.up*.18f;for(int k=0;k<6;k++)b.Tube(whip+Vector3.up*(k*.42f),whip+Vector3.up*((k+1)*.42f),.008f-k*.00065f,.0074f-k*.00065f,Metal,6);
                BuildFlag(whip+Vector3.up*2.25f);
            }
            if(b.Vertices.Count>0){
                hardware=b.Finish("Equipment geometry");var go=new GameObject("Roof cargo, protection and wheel");go.transform.SetParent(contents.transform,false);go.AddComponent<MeshFilter>().sharedMesh=hardware;
                var tpl=Resources.Load<Material>("Materials/Terrain");var shader=Shader.Find("Amiri/MobileVertexColor");if(tpl)hardwareMat=new Material(tpl);else if(shader)hardwareMat=new Material(shader);
                if(hardwareMat){hardwareMat.SetFloat("_Wet",0);hardwareMat.SetFloat("_SnowAmount",0);hardwareMat.SetColor("_Tint",Color.white);}
                var mr=go.AddComponent<MeshRenderer>();mr.sharedMaterial=hardwareMat;mr.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            built=true;
        }
        public void SetLights(bool enabled){if(lights==enabled)return;lights=enabled;foreach(var l in extraLights)if(l)l.enabled=enabled;}
        void BuildFlag(Vector3 anchor){
            var g=new GameObject("Selected country flag on antenna");g.transform.SetParent(contents.transform,false);g.transform.localPosition=anchor;flagTransform=g.transform;
            flagTexture=FlagArt.Make(Config.Flag);
            var tpl=Resources.Load<Material>("Materials/BMWRuntimeLit");Shader shader=Shader.Find("Universal Render Pipeline/Lit");if(tpl)flagMat=new Material(tpl);else if(shader)flagMat=new Material(shader);
            if(flagMat){if(flagMat.HasProperty("_BaseMap"))flagMat.SetTexture("_BaseMap",flagTexture);if(flagMat.HasProperty("_MainTex"))flagMat.mainTexture=flagTexture;if(flagMat.HasProperty("_BaseColor"))flagMat.SetColor("_BaseColor",Color.white);if(flagMat.HasProperty("_Metallic"))flagMat.SetFloat("_Metallic",0);if(flagMat.HasProperty("_Smoothness"))flagMat.SetFloat("_Smoothness",.2f);if(flagMat.HasProperty("_Cull"))flagMat.SetFloat("_Cull",0);}
            cloth=new Mesh{name="Small animated antenna cloth"};cloth.MarkDynamic();flagVertices=new Vector3[(FlagColumns+1)*(FlagRows+1)];var uv=new Vector2[flagVertices.Length];var ti=new List<int>(FlagColumns*FlagRows*12);
            for(int j=0;j<=FlagRows;j++)for(int i=0;i<=FlagColumns;i++){int k=j*(FlagColumns+1)+i;uv[k]=new Vector2(i/(float)FlagColumns,j/(float)FlagRows);if(i<FlagColumns&&j<FlagRows){int a=k,b=k+1,c=k+FlagColumns+1,d=c+1;ti.AddRange(new[]{a,b,c,b,d,c});}}
            cloth.vertices=flagVertices;cloth.uv=uv;cloth.SetTriangles(ti,0);g.AddComponent<MeshFilter>().sharedMesh=cloth;g.AddComponent<MeshRenderer>().sharedMaterial=flagMat;AnimateFlag();
        }
        void AnimateFlag(){
            if(!cloth)return;float t=Time.unscaledTime;
            for(int j=0;j<=FlagRows;j++)for(int i=0;i<=FlagColumns;i++){float u=i/(float)FlagColumns,v=j/(float)FlagRows;flagVertices[j*(FlagColumns+1)+i]=new Vector3(Mathf.Sin(u*8-t*5+v*1.2f)*u*.075f, (v-.5f)*.46f-u*.025f*Mathf.Sin(t*3),-u*.70f);}
            cloth.vertices=flagVertices;cloth.RecalculateNormals();cloth.RecalculateBounds();
        }
        void LateUpdate(){if(built&&cloth)AnimateFlag();}
        void OnDestroy(){ClearVisuals();}
        sealed class MeshBuilder {
            public readonly List<Vector3> Vertices=new List<Vector3>();readonly List<Color32> colors=new List<Color32>();readonly List<int> tris=new List<int>();
            void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color32 col){int i=Vertices.Count;Vertices.Add(a);Vertices.Add(b);Vertices.Add(c);Vertices.Add(d);for(int k=0;k<4;k++)colors.Add(new Color32(col.r,col.g,col.b,0));tris.AddRange(new[]{i,i+1,i+2,i,i+2,i+3});}
            public void Box(Vector3 p,Vector3 size,Color32 col){Vector3 h=size*.5f;Vector3 A=p+new Vector3(-h.x,-h.y,-h.z),B=p+new Vector3(h.x,-h.y,-h.z),C=p+new Vector3(h.x,h.y,-h.z),D=p+new Vector3(-h.x,h.y,-h.z),E=p+new Vector3(-h.x,-h.y,h.z),F=p+new Vector3(h.x,-h.y,h.z),G=p+new Vector3(h.x,h.y,h.z),H=p+new Vector3(-h.x,h.y,h.z);Quad(A,D,C,B,col);Quad(E,F,G,H,col);Quad(A,E,H,D,col);Quad(B,C,G,F,col);Quad(D,H,G,C,col);Quad(A,B,F,E,col);}
            public void Tube(Vector3 a,Vector3 b,float r0,float r1,Color32 col,int n){Vector3 par=(b-a).normalized;Vector3 u=Vector3.Cross(par,Mathf.Abs(par.y)<.9f?Vector3.up:Vector3.right).normalized,v=Vector3.Cross(par,u);
                for(int i=0;i<n;i++){float p=i*Mathf.PI*2/n,q=(i+1)*Mathf.PI*2/n;Vector3 e=u*Mathf.Cos(p)+v*Mathf.Sin(p),f=u*Mathf.Cos(q)+v*Mathf.Sin(q);Quad(a+e*r0,a+f*r0,b+f*r1,b+e*r1,col);Quad(a,a,a+f*r0,a+e*r0,col);Quad(b,b,b+e*r1,b+f*r1,col);}}
            public void TireRing(Vector3 p,Vector3 axis,float r,float width){Vector3 u=Vector3.Cross(axis,Mathf.Abs(axis.y)<.9f?Vector3.up:Vector3.right).normalized,v=Vector3.Cross(axis,u);
                float[] rr={r*.58f,r*.82f,r*.98f,r,r,r*.98f,r*.82f,r*.58f};float[] zz={-.42f,-.50f,-.44f,-.29f,.29f,.44f,.50f,.42f};
                Vector3 P(int i,int j){float a=i*Mathf.PI*2/36;return p+(u*Mathf.Cos(a)+v*Mathf.Sin(a))*rr[j]+axis*(zz[j]*width);}
                for(int i=0;i<36;i++)for(int j=0;j<rr.Length-1;j++)Quad(P(i,j),P(i+1,j),P(i+1,j+1),P(i,j+1),Tire);
                for(int i=0;i<24;i++){float a=i*Mathf.PI*2/24;Vector3 d=u*Mathf.Cos(a)+v*Mathf.Sin(a),q=p+d*r;Tube(q-axis*width*.37f,q+axis*width*.37f,.018f,.018f,Metal,4);}
                Tube(p-axis*width*.46f,p+axis*width*.46f,r*.57f,r*.57f,Steel,24);Tube(p-axis*width*.48f,p+axis*width*.48f,r*.24f,r*.24f,Metal,12);
                for(int j=0;j<5;j++){float a=j*Mathf.PI*2/5;Vector3 d=u*Mathf.Cos(a)+v*Mathf.Sin(a);Tube(p+d*r*.20f-axis*width*.50f,p+d*r*.20f+axis*width*.50f,.022f,.022f,Steel,6);}
            }
            public Mesh Finish(string name){var m=new Mesh{name=name};m.SetVertices(Vertices);m.SetColors(colors);m.SetTriangles(tris,0);m.RecalculateNormals();m.RecalculateBounds();return m;}
        }
    }
}
