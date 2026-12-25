using UnityEngine;
namespace AmiriOffroad.Native {
    // Persistent deposits on the original front glass; no cabin-space particles.
    // The mask and physical blade poses share car-local XY (not screen pixels).
    public sealed class WindshieldWeather:MonoBehaviour {
        const int W=96,H=48;
        readonly float[] snow=new float[W*H],rain=new float[W*H];
        readonly Color32[] pixels=new Color32[W*H];
        readonly Vector2[] oldRoot=new Vector2[2],oldTip=new Vector2[2];
        readonly bool[] previous=new bool[2];
        Texture2D mask;Material material;Renderer original,overlay;Transform vehicle;IslandEnvironment env;NativeWipers wipers;
        VehicleMotor motor;
        float minX,minY,width,height,uploadAt,depositAt,snowBudget,rainBudget;bool residual,dirty;uint random=2231;
        float Rand(){unchecked{random=random*1664525u+1013904223u;}return (random>>8)/16777216f;}
        internal static MeshRenderer FindGlass(Transform car){
            MeshRenderer selected=null;float best=-1;
            foreach(var r in car.GetComponentsInChildren<MeshRenderer>(true)){
                string n=r.name.ToLowerInvariant();
                if((!n.Contains("windshield")&&!n.Contains("windscreen"))||n.Contains("rear")||n.Contains("back")||n.Contains("wiper")||n.Contains("overlay"))continue;
                if(r.transform.parent&&r.transform.parent.name=="Cruiser low detail")continue;
                var filter=r.GetComponent<MeshFilter>();if(!filter||!filter.sharedMesh)continue;
                Bounds b=GlassBounds(r,car);float score=b.size.x*b.size.y;
                if(b.center.z<=0||b.size.x<.6f||b.size.y<.15f||b.size.y>1.5f||score<=best)continue;
                selected=r;best=score;
            }
            return selected;
        }
        internal static Bounds GlassBounds(Renderer r,Transform car){
            Bounds bounds=r.localBounds,local=default;
            for(int i=0;i<8;i++){
                Vector3 p=bounds.center+Vector3.Scale(bounds.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1));
                p=car.InverseTransformPoint(r.transform.TransformPoint(p));if(i==0)local=new Bounds(p,Vector3.zero);else local.Encapsulate(p);
            }
            return local;
        }
        public void Init(Transform car,IslandEnvironment weather,NativeWipers blades){
            vehicle=car;motor=car.GetComponent<VehicleMotor>();env=weather;wipers=blades;
            original=FindGlass(car);if(!original)return;
            var shader=Resources.Load<Shader>("Shaders/GlassAccumulation");if(!shader)return;
            var filter=original.GetComponent<MeshFilter>();Bounds local=GlassBounds(original,car);
            minX=local.min.x;minY=local.min.y;width=local.size.x;height=local.size.y;
            var o=new GameObject("Windshield snow and rain overlay");o.transform.SetParent(original.transform,false);
            o.AddComponent<MeshFilter>().sharedMesh=filter.sharedMesh;overlay=o.AddComponent<MeshRenderer>();
            material=new Material(shader);overlay.sharedMaterial=material;overlay.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;overlay.receiveShadows=false;
            mask=new Texture2D(W,H,TextureFormat.RGBA32,false,true){name="Windshield accumulation mask",filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
            mask.SetPixels32(pixels);mask.Apply(false,false);material.SetTexture("_Accumulation",mask);
            material.SetVector("_GlassRect",new Vector4(minX,minY,width,height));overlay.enabled=false;
        }
        Vector2 Plane(Vector3 world){Vector3 p=vehicle.InverseTransformPoint(world);return new Vector2(p.x-minX,p.y-minY);}
        static float SegmentDistance2(Vector2 p,Vector2 a,Vector2 b){
            Vector2 d=b-a;float len=d.sqrMagnitude,t=len>.00001f?Mathf.Clamp01(Vector2.Dot(p-a,d)/len):0;return (p-(a+d*t)).sqrMagnitude;
        }
        void Stamp(float[] a,float radius,float amount,bool flake){
            float x=Rand()*(W-1),y=Rand()*(H-1),spin=Rand()*Mathf.PI;
            float ry=radius*.78f;int x0=Mathf.Max(0,Mathf.FloorToInt(x-radius)),x1=Mathf.Min(W-1,Mathf.CeilToInt(x+radius));
            int y0=Mathf.Max(0,Mathf.FloorToInt(y-ry)),y1=Mathf.Min(H-1,Mathf.CeilToInt(y+ry));
            for(int j=y0;j<=y1;j++)for(int k=x0;k<=x1;k++){
                float dx=(k-x)/radius,dy=(j-y)/ry,r=Mathf.Sqrt(dx*dx+dy*dy);
                float edge=flake?.60f+.32f*Mathf.Abs(Mathf.Cos(3*(Mathf.Atan2(dy,dx)+spin))):1;
                if(r>edge)continue;int i=j*W+k;
                a[i]=Mathf.Max(a[i],amount*Mathf.Clamp01((edge-r)*4));
            }
            residual=true;dirty=true;
        }
        void Deposit(float dt,float sn,float ra){
            float speed=motor?Mathf.Min(30,Mathf.Abs(motor.Speed)):0;
            snowBudget+=sn*dt*(12+speed*.9f);rainBudget+=ra*dt*(22+speed*1.1f);
            int ns=Mathf.Min(10,Mathf.FloorToInt(snowBudget)),nr=Mathf.Min(16,Mathf.FloorToInt(rainBudget));snowBudget-=ns;rainBudget-=nr;
            for(int i=0;i<ns;i++)Stamp(snow,Mathf.Lerp(2.0f,4.3f,Rand()),Mathf.Lerp(.65f,1,Rand()),true);
            for(int i=0;i<nr;i++)Stamp(rain,Mathf.Lerp(1.2f,3.2f,Rand()),Mathf.Lerp(.52f,.96f,Rand()),false);
            float melt=dt*(motor&&motor.EngineOn?.085f:.020f)*(1-sn*.42f),dry=dt*(.08f+.16f*(1-ra));
            for(int i=0;i<pixels.Length;i++){
                float old=snow[i];snow[i]=Mathf.Max(0,old-melt*old);
                rain[i]=Mathf.Clamp01(rain[i]*(1-dry)+(old-snow[i])*.65f);
            }
            dirty|=residual;
        }
        // Interpolate actual blade movement every frame, independently of texture upload.
        // Offset the blade start beyond the pivot, and retain a thin ridge at the tip.
        void ClearSweep(Vector2 a,Vector2 b,Vector2 oldA,Vector2 oldB,float sn){
            float move=Mathf.Max((a-oldA).magnitude,(b-oldB).magnitude);
            if(move<.0001f)return;
            int steps=Mathf.Clamp(Mathf.CeilToInt(move/Mathf.Max(.003f,Mathf.Min(width/W,height/H)*.75f)),1,20);
            float radius=.022f,ridge=radius+.015f;
            for(int k=0;k<=steps;k++){
                float t=k/(float)steps;Vector2 root=Vector2.Lerp(oldA,a,t),tip=Vector2.Lerp(oldB,b,t);
                Vector2 start=Vector2.Lerp(root,tip,.12f);
                int x0=Mathf.Max(0,Mathf.FloorToInt((Mathf.Min(start.x,tip.x)-ridge)/width*W));
                int x1=Mathf.Min(W-1,Mathf.CeilToInt((Mathf.Max(start.x,tip.x)+ridge)/width*W));
                int y0=Mathf.Max(0,Mathf.FloorToInt((Mathf.Min(start.y,tip.y)-ridge)/height*H));
                int y1=Mathf.Min(H-1,Mathf.CeilToInt((Mathf.Max(start.y,tip.y)+ridge)/height*H));
                for(int y=y0;y<=y1;y++)for(int x=x0;x<=x1;x++){
                    int i=y*W+x;Vector2 p=new((x+.5f)*width/W,(y+.5f)*height/H);
                    if(SegmentDistance2(p,start,tip)<radius*radius){snow[i]*=.025f;rain[i]*=.035f;}
                    else if(sn>.05f&&(p-tip).sqrMagnitude<ridge*ridge)snow[i]=Mathf.Max(snow[i],.13f*sn);
                }
            }
            dirty=true;
        }
        void LateUpdate(){
            if(!mask||!env||!vehicle||!overlay)return;
            if(NativeUpdateGate.IsBlocked){overlay.enabled=false;depositAt=Time.unscaledTime;previous[0]=previous[1]=false;return;}
            float now=Time.unscaledTime;
            float sn=env.Current==IslandEnvironment.Weather.Snow?env.Amount:0,ra=env.Current==IslandEnvironment.Weather.Rain?env.Amount:0;
            float dt=Mathf.Clamp(now-depositAt,0,.20f);
            if(dt>=.060f&&(sn>.01f||ra>.01f||residual)){depositAt=now;Deposit(dt,sn,ra);}
            else if(!residual&&sn<=.01f&&ra<=.01f)depositAt=now;
            if(wipers&&(residual||sn>.01f||ra>.01f)){
                for(int blade=0;blade<2;blade++){
                    if(!wipers.SampleBlade(blade,out var root,out var tip)){previous[blade]=false;continue;}
                    Vector2 a=Plane(root),b=Plane(tip);
                    if(previous[blade]&&(wipers.Sweeping||((b-oldTip[blade]).sqrMagnitude>.000001f)))ClearSweep(a,b,oldRoot[blade],oldTip[blade],sn);
                    oldRoot[blade]=a;oldTip[blade]=b;previous[blade]=true;
                }
            }else previous[0]=previous[1]=false;
            // LOD and visibility remain coupled to the actual original glass.
            overlay.enabled=residual&&original&&original.isVisible;
            if(!dirty||now<uploadAt)return;
            uploadAt=now+(env.Quality==0?.16f:env.Quality==1?.10f:.075f);
            float max=0;
            for(int i=0;i<pixels.Length;i++){
                if(snow[i]<.006f)snow[i]=0;if(rain[i]<.006f)rain[i]=0;
                max=Mathf.Max(max,Mathf.Max(snow[i],rain[i]));
                pixels[i]=new Color32((byte)Mathf.RoundToInt(255*snow[i]),(byte)Mathf.RoundToInt(255*rain[i]),0,255);
            }
            residual=max>.006f;overlay.enabled=residual&&original&&original.isVisible;
            mask.SetPixels32(pixels);mask.Apply(false,false);dirty=false;
        }
        void OnDestroy(){if(mask)Destroy(mask);if(material)Destroy(material);if(overlay)Destroy(overlay.gameObject);}
    }
}
