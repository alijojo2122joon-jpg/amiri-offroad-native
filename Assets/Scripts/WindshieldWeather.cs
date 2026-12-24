using UnityEngine;
namespace AmiriOffroad.Native {
    // Snow and rain accumulate only on the original front windshield.
    // Sweep arcs are erased in the glass's own plane with the real blade poses.
    public sealed class WindshieldWeather:MonoBehaviour {
        const int W=96,H=48;readonly float[] snow=new float[W*H],rain=new float[W*H],seed=new float[W*H];
        readonly Color32[] pixels=new Color32[W*H];readonly Vector2[] oldRoot=new Vector2[2],oldTip=new Vector2[2];
        readonly bool[] previous=new bool[2];
        Texture2D mask;Material material;Renderer original,overlay;Transform vehicle;IslandEnvironment env;NativeWipers wipers;
        float minX,minY,width,height,at;
        public void Init(Transform car,IslandEnvironment weather,NativeWipers blades){
            vehicle=car;env=weather;wipers=blades;
            foreach(var r in car.GetComponentsInChildren<MeshRenderer>(true)){
                if(r.name.IndexOf("windshield",System.StringComparison.OrdinalIgnoreCase)<0)continue;
                var filter=r.GetComponent<MeshFilter>();if(!filter||!filter.sharedMesh)continue;
                var template=Resources.Load<Material>("Materials/WindshieldWeather");if(!template)return;
                original=r;Bounds bounds=r.localBounds;Bounds local=default;
                for(int i=0;i<8;i++){Vector3 p=bounds.center+Vector3.Scale(bounds.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1));
                    p=car.InverseTransformPoint(r.transform.TransformPoint(p));if(i==0)local=new Bounds(p,Vector3.zero);else local.Encapsulate(p);}
                minX=local.min.x;minY=local.min.y;width=local.size.x;height=local.size.y;if(width<.6f||height<.15f)return;
                var o=new GameObject("Windshield snow and rain overlay");o.transform.SetParent(r.transform,false);
                o.AddComponent<MeshFilter>().sharedMesh=filter.sharedMesh;overlay=o.AddComponent<MeshRenderer>();
                material=new Material(template);overlay.sharedMaterial=material;overlay.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;overlay.receiveShadows=false;
                mask=new Texture2D(W,H,TextureFormat.RGBA32,false,true){name="Windshield accumulation mask",filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
                uint v=2231;for(int i=0;i<seed.Length;i++){unchecked{v=v*1664525u+1013904223u;}seed[i]=(v>>8)/16777216f;}
                mask.SetPixels32(pixels);mask.Apply(false,false);material.SetTexture("_Accumulation",mask);
                material.SetVector("_GlassRect",new Vector4(minX,minY,width,height));overlay.enabled=false;return;
            }
        }
        Vector2 Plane(Vector3 world){Vector3 p=vehicle.InverseTransformPoint(world);return new Vector2(p.x-minX,p.y-minY);}
        static float SegmentDistance2(Vector2 p,Vector2 a,Vector2 b){
            Vector2 d=b-a;float len=d.sqrMagnitude,t=len>.00001f?Mathf.Clamp01(Vector2.Dot(p-a,d)/len):0;return (p-(a+d*t)).sqrMagnitude;
        }
        void LateUpdate(){
            if(!mask||!env||!vehicle)return;
            if(NativeUpdateGate.IsBlocked){overlay.enabled=false;return;}
            if(Time.unscaledTime<at)return;const float interval=.12f;at=Time.unscaledTime+interval;
            float sn=env.Current==IslandEnvironment.Weather.Snow?env.Amount:0,ra=env.Current==IslandEnvironment.Weather.Rain?env.Amount:0;
            float max=0;
            for(int y=0;y<H;y++)for(int x=0;x<W;x++){
                int i=y*W+x;
                snow[i]=Mathf.Clamp01(snow[i]+interval*(sn*(.21f+.16f*seed[i])*(1-snow[i])-(1-sn)*(.025f+.11f*ra)));
                rain[i]=Mathf.Clamp01(rain[i]+interval*(ra*(.28f+.25f*seed[i])*(1-rain[i])-(1-ra)*.22f));
            }
            if(wipers&&wipers.Sweeping){
                for(int blade=0;blade<2;blade++){
                    if(!wipers.SampleBlade(blade,out var root,out var tip)){previous[blade]=false;continue;}
                    Vector2 a=Plane(root),b=Plane(tip);if(!previous[blade]){oldRoot[blade]=a;oldTip[blade]=b;}
                    for(int y=0;y<H;y++)for(int x=0;x<W;x++){
                        Vector2 q=new((x+.5f)/W*width,(y+.5f)/H*height);float dist=99;
                        for(int j=0;j<=5;j++){float t=j/5f;dist=Mathf.Min(dist,SegmentDistance2(q,Vector2.Lerp(oldRoot[blade],a,t),Vector2.Lerp(oldTip[blade],b,t)));}
                        if(dist<.0016f){int i=y*W+x;snow[i]*=.13f;rain[i]*=.08f;}
                    }
                    oldRoot[blade]=a;oldTip[blade]=b;previous[blade]=true;
                }
            }else{previous[0]=previous[1]=false;}
            for(int i=0;i<pixels.Length;i++){
                max=Mathf.Max(max,Mathf.Max(snow[i],rain[i]));pixels[i]=new Color32((byte)Mathf.RoundToInt(255*snow[i]),(byte)Mathf.RoundToInt(255*rain[i]),(byte)Mathf.RoundToInt(255*seed[i]),255);
            }
            overlay.enabled=max>.012f&&original&&original.isVisible;
            if(max>.012f){mask.SetPixels32(pixels);mask.Apply(false,false);}
        }
        void OnDestroy(){if(mask)Destroy(mask);if(material)Destroy(material);if(overlay)Destroy(overlay.gameObject);}
    }
}
