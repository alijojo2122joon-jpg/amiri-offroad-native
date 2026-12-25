using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;
namespace AmiriOffroad.Native {
    // Noncommercial user-supplied vehicle pack. This repository contains no
    // BMW model or textures. The user selects a local game-data file once.
    public sealed class BMWVehiclePack : MonoBehaviour {
        const string Pref="amiri.sky.bmw.selected";
        const string ExpectedSha="d72fa5ff378ec2c8c03f5a64b41a21395f1508c4dcf9da2ddaa2a747806ae0f6";
        const long ExpectedSize=5542408;
        static BMWVehiclePack instance;
        static GameObject bmw;
        static readonly List<UnityEngine.Object> owned=new List<UnityEngine.Object>();
        public static string Status{get;private set;}="";
        public static bool Busy{get;private set;}
        bool polling;
        float nextPoll;
        public static bool Available=>bmw;
        public static bool Selected=>Available&&PlayerPrefs.GetInt(Pref,1)==1;
        public static void Select(bool selected){if(!Available)return;PlayerPrefs.SetInt(Pref,selected?1:0);PlayerPrefs.Save();}
        public static bool IsBMW(GameObject model)=>model&&model==bmw;
        public static void PickVehicle(out GameObject model,out GameObject low){
            if(Selected){model=bmw;low=null;return;}
            model=Resources.Load<GameObject>("CarModels/CruiserMid");low=Resources.Load<GameObject>("CarModels/CruiserLow");
        }
        public const float Mass=1570f,WheelRadius=.3204f,Length=4.6628f,Width=2.0325f,Height=1.345f;
        public static Vector3 CenterOfMass=>new Vector3(0,.47f,.02f);
        public static Vector3 Inertia=>new Vector3(2850,3100,740);
        public const float SpeedLimit=195f/3.6f;
        public static Vector3[] ChassisHull()=>new Vector3[]{
            new Vector3(-.74f,.14f,-2.08f),new Vector3(.74f,.14f,-2.08f),new Vector3(-.74f,.13f,2.08f),new Vector3(.74f,.13f,2.08f),
            new Vector3(-.68f,.96f,-.95f),new Vector3(.68f,.96f,-.95f),new Vector3(-.60f,1.20f,.36f),new Vector3(.60f,1.20f,.36f)};
        public static Vector3 Headlight(int i)=>new Vector3(i==0?-.62f:.62f,.59f,2.04f);
        public const string Attribution="BMW M3 GTR E46 BlackEdition — Alex.Ka. • CC BY-NC 4.0 • Noncommercial test";
        public static void Ensure(){
            if(instance)return;
            instance=new GameObject("Local vehicle asset loader").AddComponent<BMWVehiclePack>();
            DontDestroyOnLoad(instance.gameObject);
            string path=LocalPath();if(!string.IsNullOrEmpty(path)&&File.Exists(path))instance.StartCoroutine(instance.LoadPack(path,false));
        }
        static string LocalPath(){
#if UNITY_ANDROID && !UNITY_EDITOR
            try{using var unity=new AndroidJavaClass("com.unity3d.player.UnityPlayer");using var activity=unity.GetStatic<AndroidJavaObject>("currentActivity");using var bridge=new AndroidJavaClass("com.amiri.offroadupdate.VehicleImportBridge");return bridge.CallStatic<string>("getModelPath",activity);}
            catch(Exception e){Debug.LogWarning(e.Message);return "";}
#else
            return Path.Combine(Application.persistentDataPath,"BMW-M3.amcar");
#endif
        }
        public static void BeginImport(){
            Ensure();if(Busy)return;
#if UNITY_ANDROID && !UNITY_EDITOR
            try{using var unity=new AndroidJavaClass("com.unity3d.player.UnityPlayer");using var activity=unity.GetStatic<AndroidJavaObject>("currentActivity");using var bridge=new AndroidJavaClass("com.amiri.offroadupdate.VehicleImportBridge");
                bridge.CallStatic("open",activity);instance.polling=true;Busy=true;Status="Choose the BMW-M3.amcar file";
            }catch(Exception e){Status="Unable to open Android files: "+e.Message;Busy=false;}
#else
            string p=LocalPath();if(File.Exists(p))instance.StartCoroutine(instance.LoadPack(p,true));else Status="Place BMW-M3.amcar in the game's persistent data folder";
#endif
        }
        void Update(){
#if UNITY_ANDROID && !UNITY_EDITOR
            if(!polling||Time.unscaledTime<nextPoll)return;nextPoll=Time.unscaledTime+.25f;
            try{using var bridge=new AndroidJavaClass("com.amiri.offroadupdate.VehicleImportBridge");string state=bridge.CallStatic<string>("getStatus");
                if(state=="ready"){polling=false;StartCoroutine(LoadPack(LocalPath(),true));}
                else if(state=="cancelled"||state.StartsWith("error",StringComparison.Ordinal)){polling=false;Busy=false;Status=state=="cancelled"?"Import cancelled":"Unable to read the selected game asset";}
            }catch(Exception e){polling=false;Busy=false;Status="Import failed: "+e.Message;}
#endif
        }
        IEnumerator LoadPack(string path,bool selected){
            Busy=true;Status="Loading BMW model and textures…";yield return null;
            bool ok=false;
            try{Load(path);ok=true;Status="BMW ready";if(selected)Select(true);}
            catch(Exception e){Debug.LogWarning("BMW import: "+e);Status="Wrong or damaged BMW-M3.amcar file";}
            Busy=false;
            if(!ok&&!bmw)PlayerPrefs.SetInt(Pref,0);
        }
        static int Count(BinaryReader r,int min,int max){int n=r.ReadInt32();if(n<min||n>max)throw new InvalidDataException("Invalid count");return n;}
        static string Str(BinaryReader r){int n=Count(r,1,160);return Encoding.UTF8.GetString(r.ReadBytes(n));}
        static float F(BinaryReader r){float f=r.ReadSingle();if(float.IsNaN(f)||float.IsInfinity(f))throw new InvalidDataException("Invalid coordinate");return f;}
        static Vector3 V(BinaryReader r)=>new Vector3(F(r),F(r),F(r));
        static Color C(BinaryReader r)=>new Color(F(r),F(r),F(r),F(r));
        static int MaterialTexture(BinaryReader r,int count){int n=r.ReadInt32();if(n<-1||n>=count)throw new InvalidDataException("Invalid image index");return n;}
        void Load(string path){
            var file=new FileInfo(path);if(!file.Exists||file.Length!=ExpectedSize)throw new InvalidDataException("Wrong asset size");
            using(var sha=SHA256.Create())using(var stream=File.OpenRead(path)){
                string digest=BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","").ToLowerInvariant();
                if(digest!=ExpectedSha)throw new InvalidDataException("Wrong asset signature");
            }
            var newObjects=new List<UnityEngine.Object>();GameObject root=null;
            try{
                using var r=new BinaryReader(File.OpenRead(path));
                if(Encoding.ASCII.GetString(r.ReadBytes(8))!="AMCAR01\0")throw new InvalidDataException("Wrong asset header");
                int texCount=Count(r,23,23);var tex=new Texture2D[texCount];
                for(int i=0;i<texCount;i++){
                    int bytes=Count(r,32,2200000);byte[] buffer=r.ReadBytes(bytes);if(buffer.Length!=bytes)throw new EndOfStreamException();
                    var t=new Texture2D(2,2,TextureFormat.RGBA32,true,false){name="BMW source texture "+i,wrapMode=TextureWrapMode.Repeat,filterMode=FilterMode.Bilinear,anisoLevel=2};
                    newObjects.Add(t);
                    if(!ImageConversion.LoadImage(t,buffer,true)||t.width>2048||t.height>2048)throw new InvalidDataException("Texture unavailable");tex[i]=t;
                }
                int matCount=Count(r,53,53);var materials=new Material[matCount];
                var lit=Resources.Load<Material>("Materials/BMWRuntimeLit");var glass=Resources.Load<Material>("Materials/BMWRuntimeGlass");
                if(!lit||!glass)throw new InvalidDataException("Car shaders unavailable");
                for(int i=0;i<matCount;i++){
                    string name=Str(r),key=name.ToLowerInvariant();int map=MaterialTexture(r,texCount),emit=MaterialTexture(r,texCount);
                    Color color=C(r).gamma;float metallic=F(r),rough=F(r);Vector3 er=V(r);float strength=F(r);
                    int mode=Count(r,0,2);bool both=Count(r,0,1)==1;
                    bool paint=key.StartsWith("bmw_m3_gtr_e46")||key=="bodyblack";
                    bool clear=key=="windof"||key=="windor"||key=="headlightglass";
                    bool trans=clear||mode==1,clip=mode==2;
                    bool lamp=key=="headlight"||key=="taillight"||key=="midbrakelight";
                    var mat=new Material(trans?glass:lit){name=name};newObjects.Add(mat);
                    if(paint){color=new Color(.045f,.055f,.068f,1);metallic=key=="bodyblack"?.19f:.27f;rough=.56f;
                        // Retain the source albedo and real body geometry. Never
                        // inherit a relief/gloss map from the generic template.
                        foreach(string property in new[]{"_BumpMap","_ParallaxMap","_DetailNormalMap","_MetallicGlossMap"})
                            if(mat.HasProperty(property))mat.SetTexture(property,null);
                        foreach(string property in new[]{"_BumpScale","_Parallax","_DetailNormalMapScale","_SmoothnessTextureChannel","_ClearCoatMask"})
                            if(mat.HasProperty(property))mat.SetFloat(property,0);
                        foreach(string keyword in new[]{"_NORMALMAP","_PARALLAXMAP","_METALLICSPECGLOSSMAP","_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A","_CLEARCOAT","_CLEARCOATMAP"})
                            mat.DisableKeyword(keyword);
                    }
                    if(clear){color.a=key=="headlightglass"?.28f:.40f;metallic=.08f;rough=.14f;}
                    mat.SetColor("_BaseColor",color);mat.SetTexture("_BaseMap",map>=0?tex[map]:Texture2D.whiteTexture);
                    mat.SetFloat("_Metallic",Mathf.Clamp01(metallic));mat.SetFloat("_Smoothness",Mathf.Clamp01(1-rough));mat.SetFloat("_Cull",both?0:2);
                    mat.SetFloat("_AlphaClip",clip?1:0);mat.SetFloat("_Cutoff",.5f);
                    if(clip){mat.EnableKeyword("_ALPHATEST_ON");mat.renderQueue=(int)RenderQueue.AlphaTest;mat.SetOverrideTag("RenderType","TransparentCutout");}
                    else mat.DisableKeyword("_ALPHATEST_ON");
                    if(emit>=0||lamp){mat.SetTexture("_EmissionMap",emit>=0?tex[emit]:map>=0?tex[map]:Texture2D.whiteTexture);
                        mat.SetColor("_EmissionColor",lamp?Color.black:new Color(er.x,er.y,er.z,1)*Mathf.Clamp(strength,0,2.5f));mat.EnableKeyword("_EMISSION");}
                    else{mat.SetColor("_EmissionColor",Color.black);mat.DisableKeyword("_EMISSION");}
                    materials[i]=mat;
                }
                int objects=Count(r,51,51),triangles=0,vertices=0;
                root=new GameObject("BMWRuntimeCar");root.transform.SetParent(transform,false);
                var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                for(int j=0;j<objects;j++){
                    string name=Str(r);names.Add(name);Vector3 pivot=V(r);
                    int n=Count(r,3,20000);vertices+=n;var p=new Vector3[n];var normals=new Vector3[n];var uv=new Vector2[n];
                    for(int i=0;i<n;i++){p[i]=V(r);normals[i]=V(r);uv[i]=new Vector2(F(r),F(r));}
                    int subs=Count(r,1,53);var mm=new Material[subs];
                    var mesh=new Mesh{name=name};newObjects.Add(mesh);mesh.SetVertices(p);mesh.SetNormals(normals);mesh.SetUVs(0,uv);mesh.subMeshCount=subs;
                    for(int sub=0;sub<subs;sub++){
                        int mi=Count(r,0,matCount-1),ix=Count(r,3,240000);if(ix%3!=0)throw new InvalidDataException("Invalid indices");triangles+=ix/3;
                        var ids=new int[ix];for(int k=0;k<ix;k++)ids[k]=Count(r,0,n-1);
                        mesh.SetIndices(ids,MeshTopology.Triangles,sub,false);mm[sub]=materials[mi];
                    }
                    mesh.RecalculateBounds();mesh.UploadMeshData(true);
                    var go=new GameObject(name);go.transform.SetParent(root.transform,false);go.transform.localPosition=pivot;
                    go.AddComponent<MeshFilter>().sharedMesh=mesh;go.AddComponent<MeshRenderer>().sharedMaterials=mm;
                }
                if(triangles!=78930||vertices!=63592||r.BaseStream.Position!=r.BaseStream.Length)throw new InvalidDataException("Vehicle geometry verification failed");
                foreach(string k in new[]{"wheel_fl","wheel_fr","wheel_rl","wheel_rr","Steeringwheel"})if(!names.Contains(k))throw new InvalidDataException("Wheel assembly missing");
                Bounds bounds=default;bool first=true;
                foreach(var renderer in root.GetComponentsInChildren<Renderer>()){if(first){bounds=renderer.bounds;first=false;}else bounds.Encapsulate(renderer.bounds);}
                if(first||Mathf.Abs(bounds.size.z-Length)>.1f||Mathf.Abs(bounds.size.y-Height)>.08f||Mathf.Abs(bounds.size.x-Width)>.10f)throw new InvalidDataException("BMW dimensions invalid");
                root.SetActive(false);
                if(bmw)Destroy(bmw);foreach(var o in owned)if(o)Destroy(o);owned.Clear();owned.AddRange(newObjects);bmw=root;root=null;
            }catch{if(root)Destroy(root);foreach(var o in newObjects)if(o)Destroy(o);throw;}
        }
        void OnDestroy(){if(instance!=this)return;instance=null;if(bmw)Destroy(bmw);bmw=null;foreach(var o in owned)if(o)Destroy(o);owned.Clear();}
    }
}
