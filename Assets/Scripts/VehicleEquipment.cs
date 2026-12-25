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
        Bounds modelBounds; float roofY,roofZ,roofHalfWidth,roofHalfLength,fitScale,roofFootRearY,roofFootFrontY,frontBarY,frontBarZ,frontBarHalfWidth;
        Vector3 snorkelBase,snorkelKnee,snorkelUpper,snorkelTop;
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
            // CruiserMid FBX surface measurements (metres on its 4.9 m body):
            // roof paint x +/- .55, z -1.55..-.35, support heights 1.865..1.832;
            // bumper face z 2.39..2.45, headlights y .802..989;
            // windscreen y 1.218..1.707, z .406..1.009. The model's
            // mirror envelope is NOT a mounting surface. FBX geometry is non-readable
            // in player builds, so map the sampled anchors to the imported bounds.
            fitScale=modelBounds.size.z/(bmw?BMWVehiclePack.Length:4.90f);
            float cx=modelBounds.center.x,cz=modelBounds.center.z;
            if(!bmw){
                float by=modelBounds.max.y-1.930f*fitScale;
                roofZ=cz-.95f*fitScale;roofHalfWidth=.55f*fitScale;roofHalfLength=.59f*fitScale;
                roofY=by+1.920f*fitScale;roofFootRearY=by+1.865f*fitScale;roofFootFrontY=by+1.832f*fitScale;
                frontBarY=by+.565f*fitScale;frontBarZ=cz+2.432f*fitScale;frontBarHalfWidth=.67f*fitScale;
                snorkelBase=new Vector3(cx+.969f*fitScale,by+1.13f*fitScale,cz+1.03f*fitScale);
                snorkelKnee=new Vector3(cx+.929f*fitScale,by+1.34f*fitScale,cz+.80f*fitScale);
                snorkelUpper=new Vector3(cx+.827f*fitScale,by+1.56f*fitScale,cz+.56f*fitScale);
                snorkelTop=new Vector3(cx+.765f*fitScale,by+1.77f*fitScale,cz+.40f*fitScale);
            }else{
                // The optional BMW is a user-imported local asset, not distributed with this repo.
                // Use its compact coupe dimensions rather than the SUV attachment envelope.
                roofZ=cz-.31f*fitScale;roofHalfWidth=.43f*fitScale;roofHalfLength=.43f*fitScale;
                roofY=modelBounds.max.y+.025f*fitScale;roofFootRearY=modelBounds.max.y-.12f*fitScale;roofFootFrontY=modelBounds.max.y-.08f*fitScale;
                frontBarY=modelBounds.min.y+.30f*fitScale;frontBarZ=modelBounds.max.z-.025f*fitScale;frontBarHalfWidth=.59f*fitScale;
                snorkelBase=new Vector3(cx+.80f*fitScale,modelBounds.max.y-.63f*fitScale,cz+.90f*fitScale);
                snorkelKnee=new Vector3(cx+.76f*fitScale,modelBounds.max.y-.39f*fitScale,cz+.67f*fitScale);
                snorkelUpper=new Vector3(cx+.66f*fitScale,modelBounds.max.y-.15f*fitScale,cz+.47f*fitScale);
                snorkelTop=new Vector3(cx+.58f*fitScale,modelBounds.max.y+.02f*fitScale,cz+.31f*fitScale);
            }
        }
        void ClearVisuals(){
            if(contents){contents.SetActive(false);Destroy(contents);}if(hardware)Destroy(hardware);if(cloth)Destroy(cloth);
            if(hardwareMat)Destroy(hardwareMat);if(flagMat)Destroy(flagMat);if(flagTexture)Destroy(flagTexture);
            hardware=null;cloth=null;hardwareMat=null;flagMat=null;flagTexture=null;flagTransform=null;extraLights=Array.Empty<Light>();
        }
        public void Reload(){Config=new GarageEquipmentConfig(bmw);Rebuild();}
        public void Rebuild(){
            ClearVisuals();contents=new GameObject("Fitted accessories");contents.transform.SetParent(transform,false);
            MeshBuilder b=new MeshBuilder();float f=fitScale,rackY=roofY;
            float cx=modelBounds.center.x,hx=roofHalfWidth,hz=roofHalfLength,rz=roofZ;
            float y=Config.Has(0)?rackY+.024f*f:roofY;
            if(Config.Has(0)){
                foreach(float side in new[]{-1f,1f}){
                    float x=cx+side*hx;
                    b.Tube(new Vector3(x,rackY,rz-hz),new Vector3(x,rackY,rz+hz),.018f*f,.018f*f,Metal,10);
                    foreach(float end in new[]{-1f,1f}){
                        float footY=end<0?roofFootRearY:roofFootFrontY,z=rz+end*hz*.85f,fx=cx+side*hx*.92f;
                        b.Box(new Vector3(fx,footY,z),new Vector3(.085f,.022f,.105f)*f,Tire);
                        b.Tube(new Vector3(fx,footY,z),new Vector3(x,rackY,z),.028f*f,.022f*f,Metal,8);
                    }
                }
                for(int k=0;k<5;k++)b.Tube(new Vector3(cx-hx,rackY,rz-hz+k*hz*.5f),new Vector3(cx+hx,rackY,rz-hz+k*hz*.5f),.015f*f,.015f*f,Steel,8);
                for(int k=0;k<4;k++){
                    float x=cx+(k-1.5f)*hx*.49f,z=rz+hz-.03f*f,ly=rackY+.061f*f;
                    b.Box(new Vector3(x,ly,z),new Vector3(.139f,.102f,.080f)*f,Metal);
                    b.Box(new Vector3(x,ly,z+.042f*f),new Vector3(.116f,.078f,.012f)*f,Lens);
                    for(int r=0;r<3;r++)b.Box(new Vector3(x+(r-1)*.031f*f,ly,z+.049f*f),new Vector3(.005f,.074f,.003f)*f,Steel);
                }
                extraLights=new Light[2];for(int k=0;k<2;k++){var o=new GameObject("Roof projector "+(k+1));o.transform.SetParent(contents.transform,false);o.transform.localPosition=new Vector3(cx+(k==0?-.49f:.49f)*hx,rackY+.061f*f,rz+hz+.025f*f);o.transform.localRotation=Quaternion.Euler(7,0,0);var l=o.AddComponent<Light>();l.type=LightType.Spot;l.range=31;l.spotAngle=48;l.intensity=1.3f;l.color=new Color(1,.92f,.78f);l.shadows=LightShadows.None;l.enabled=lights;extraLights[k]=l;}
            }
            // Smaller, low-profile cargo on two separate rows; secure to rack or roof pads.
            float rowDepth=Mathf.Min(.31f*f,hz*.77f),slotWidth=hx*.76f;
            if(!Config.Has(0)&&(Config.Has(1)||Config.Has(2)||Config.Has(3))){
                foreach(float row in new[]{-1f,1f}){
                    if(row<0&&!Config.Has(1)||row>0&&!Config.Has(2)&&!Config.Has(3))continue;
                    float z=rz+row*hz*.43f,footY=Mathf.Lerp(roofFootRearY,roofFootFrontY,(row+1)*.5f);
                    foreach(float side in new[]{-1f,1f}){
                        float x=cx+side*hx*.43f;
                        b.Box(new Vector3(x,(footY+y)*.5f,z),new Vector3(.10f*f,Mathf.Max(.018f*f,y-footY),.10f*f),Tire);
                    }
                }
            }
            if(Config.Has(1)){
                for(int k=0;k<2;k++){
                    Vector3 cp=new Vector3(cx+(k==0?-.25f:.25f)*hx,y+.068f*f,rz-hz*.47f);
                    float w=Mathf.Min(.235f*f,hx*.42f);b.Box(cp,new Vector3(w,.136f*f,rowDepth),Fuel);
                    b.Box(cp+new Vector3(0,.077f*f,.030f*f),new Vector3(.095f,.026f,.025f)*f,Metal);
                    b.Box(cp+new Vector3(.046f,.075f,.063f)*f,new Vector3(.037f,.025f,.037f)*f,Steel);
                    b.Box(cp+new Vector3(0,.068f*f,0),new Vector3(.029f*f,.010f*f,rowDepth+.014f*f),Metal);
                    foreach(float z in new[]{-.28f,.28f})b.Box(cp+new Vector3(0,.071f*f,z*rowDepth),new Vector3(w*.72f,.007f*f,.009f*f),new Color32(108,27,21,255));
                }
            }
            if(Config.Has(2)){
                float x=cx+(Config.Has(3)?-hx*.45f:0),cw=Config.Has(3)?slotWidth:Mathf.Min(hx*1.35f,.72f*f);
                Vector3 p=new Vector3(x,y+.080f*f,rz+hz*.39f);b.Box(p,new Vector3(cw,.16f*f,rowDepth),Wood);
                for(int k=-1;k<=1;k++)b.Box(p+new Vector3(0,k*.045f*f,-rowDepth*.503f),new Vector3(cw*.96f,.006f*f,.008f*f),new Color32(83,58,37,255));
                foreach(float side in new[]{-.35f,.35f})b.Box(p+new Vector3(cw*side,.083f*f,0),new Vector3(.024f*f,.014f*f,rowDepth+.014f*f),Metal);
                b.Box(p+new Vector3(0,.018f*f,rowDepth*.51f),new Vector3(cw*.29f,.018f*f,.019f*f),Steel);
            }
            if(Config.Has(3)){
                float x=cx+(Config.Has(2)?hx*.45f:0),bw=Config.Has(2)?slotWidth:Mathf.Min(hx*1.23f,.65f*f);
                Vector3 p=new Vector3(x,y+.088f*f,rz+hz*.39f);
                b.Box(p,new Vector3(bw,.176f*f,rowDepth),Bag);
                foreach(float side in new[]{-.29f,.29f})b.Box(p+new Vector3(bw*side,.09f*f,0),new Vector3(.03f*f,.012f*f,rowDepth+.018f*f),Metal);
                b.Box(p+new Vector3(0,.09f*f,0),new Vector3(bw*.62f,.009f*f,.012f*f),new Color32(111,117,82,255));
                b.Box(p+new Vector3(0,.104f*f,0),new Vector3(.080f,.024f,.033f)*f,Metal);
            }
            float rear=modelBounds.min.z,front=modelBounds.max.z;
            if(Config.Has(4)){
                float r=bmw?.33f:.43f,th=.22f;Vector3 center;Vector3 axis;if(bmw){center=new Vector3(0,y+th*.5f+.02f,rz-hz*.4f);axis=Vector3.up;}else{center=new Vector3(0,Mathf.Max(modelBounds.min.y+.60f,roofY*.60f),rear-th*.5f-.04f);axis=Vector3.forward;}
                if(bmw&&(Config.Has(1)||Config.Has(2)||Config.Has(3))) { center.z=rz-hz-.10f;center.y=y+.34f; }
                b.TireRing(center,axis,r,th);
            }
            float fy=frontBarY,bz=frontBarZ;
            if(Config.Has(5)){
                // Bumper follows the measured nose rather than floating in front of it.
                float bw=frontBarHalfWidth;Vector3 ll=new Vector3(cx-bw,fy,bz),rr=new Vector3(cx+bw,fy,bz);
                b.Tube(ll,rr,.031f*f,.031f*f,Metal,12);
                Vector3 lu=ll+new Vector3(.055f*f,.185f*f,-.024f*f),ru=rr+new Vector3(-.055f*f,.185f*f,-.024f*f);
                b.Tube(lu,ru,.024f*f,.024f*f,Metal,12);
                foreach(float side in new[]{-1f,1f}){
                    float x=cx+side*bw*.80f;
                    b.Tube(new Vector3(x,fy,bz),new Vector3(x-side*.035f*f,fy+.185f*f,bz-.024f*f),.025f*f,.024f*f,Metal,10);
                    b.Box(new Vector3(x,fy,bz-.065f*f),new Vector3(.065f,.057f,.150f)*f,Steel);
                }
            }
            if(Config.Has(6)){
                // Snorkel starts at the fender and follows the A-pillar instead
                // of using the widest mirror x coordinate for a straight pipe.
                b.Tube(snorkelBase,snorkelKnee,.037f*f,.037f*f,Metal,12);
                b.Tube(snorkelKnee,snorkelUpper,.037f*f,.033f*f,Metal,12);
                b.Tube(snorkelUpper,snorkelTop,.033f*f,.031f*f,Metal,12);
                b.Box(snorkelBase-new Vector3(.018f,0,0)*f,new Vector3(.055f,.086f,.090f)*f,Tire);
                b.Box(snorkelUpper-new Vector3(.025f,0,0)*f,new Vector3(.060f,.046f,.067f)*f,Metal);
                Vector3 head=snorkelTop+new Vector3(0,.040f,.045f)*f;
                b.Box(head,new Vector3(.090f,.082f,.146f)*f,Metal);
                b.Box(head+new Vector3(0,0,.074f)*f,new Vector3(.071f,.062f,.012f)*f,Tire);
                for(int k=-1;k<=1;k++)b.Box(head+new Vector3(k*.019f,.0f,.081f)*f,new Vector3(.006f,.056f,.008f)*f,Steel);
            }
            if(Config.Flag>0){
                // Original long right-front bumper whip with spring and flag.
                float ax=cx+frontBarHalfWidth*.88f,az=Config.Has(5)?bz-.018f*f:front-.07f*f,ay=fy+(Config.Has(5)?.185f:.10f)*f;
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
            // Subtle directional face shading suggests powder coating, rubber and
            // wood grain instead of uniformly flat plastic, without extra textures/draw calls.
            void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color32 col){Vector3 n=Vector3.Cross(c-a,b-a).normalized;float shade=.88f+.11f*Mathf.Abs(n.y)+.04f*n.x;col=new Color32((byte)Mathf.Clamp(col.r*shade,0,255),(byte)Mathf.Clamp(col.g*shade,0,255),(byte)Mathf.Clamp(col.b*shade,0,255),255);int i=Vertices.Count;Vertices.Add(a);Vertices.Add(b);Vertices.Add(c);Vertices.Add(d);for(int k=0;k<4;k++)colors.Add(new Color32(col.r,col.g,col.b,0));tris.AddRange(new[]{i,i+1,i+2,i,i+2,i+3});}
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
