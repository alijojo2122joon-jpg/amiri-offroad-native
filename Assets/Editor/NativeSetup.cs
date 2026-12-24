using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
namespace AmiriOffroad.Native.Editor {
    public static class NativeSetup {
        const string ScenePath="Assets/Scenes/Island.unity";
        const string PipelinePath="Assets/Resources/Materials/MobileURP.asset";
        [MenuItem("Amiri Offroad/1. Prepare test project")]
        public static void Prepare(){
            Directory.CreateDirectory("Assets/Scenes");Directory.CreateDirectory("Assets/Resources/Materials");AssetDatabase.Refresh();
            var videoImporter=AssetImporter.GetAtPath("Assets/Resources/Update/update-background.mp4") as VideoClipImporter;
            if(videoImporter!=null&&!videoImporter.importAudio){videoImporter.importAudio=true;videoImporter.SaveAndReimport();}
            var rd=AssetDatabase.LoadAssetAtPath<UniversalRendererData>("Assets/Resources/Materials/MobileRenderer.asset");
            if(!rd){rd=ScriptableObject.CreateInstance<UniversalRendererData>();AssetDatabase.CreateAsset(rd,"Assets/Resources/Materials/MobileRenderer.asset");}
            var urp=AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelinePath);
            if(!urp){
                urp=UniversalRenderPipelineAsset.Create(rd);
                AssetDatabase.CreateAsset(urp,PipelinePath);
            }
            urp.renderScale=.88f;urp.msaaSampleCount=1;urp.shadowDistance=0;urp.useSRPBatcher=true;
            GraphicsSettings.defaultRenderPipeline=urp;QualitySettings.renderPipeline=urp;QualitySettings.antiAliasing=0;
            var detailImporter=AssetImporter.GetAtPath("Assets/Resources/Materials/SurfaceDetail.png") as TextureImporter;
            if(detailImporter!=null){detailImporter.sRGBTexture=false;detailImporter.wrapMode=TextureWrapMode.Repeat;detailImporter.mipmapEnabled=true;detailImporter.anisoLevel=2;detailImporter.maxTextureSize=256;detailImporter.SaveAndReimport();}
            foreach(string n in new[]{"grass","soil","grav","rock","snow","n_grass","n_soil","n_grav","n_rock"}){
                var path="Assets/Resources/Materials/Original/"+n+".jpg";var imp=AssetImporter.GetAtPath(path) as TextureImporter;
                if(imp!=null){imp.sRGBTexture=!n.StartsWith("n_");imp.wrapMode=TextureWrapMode.Repeat;imp.mipmapEnabled=true;imp.anisoLevel=4;imp.maxTextureSize=1024;imp.textureCompression=TextureImporterCompression.Compressed;imp.SaveAndReimport();}
            }
            var woodImporter=AssetImporter.GetAtPath("Assets/Resources/Woodland/OriginalWoodland.png") as TextureImporter;
            if(woodImporter!=null){woodImporter.sRGBTexture=true;woodImporter.alphaIsTransparency=true;woodImporter.mipmapEnabled=true;woodImporter.wrapMode=TextureWrapMode.Clamp;woodImporter.maxTextureSize=1024;woodImporter.textureCompression=TextureImporterCompression.Compressed;woodImporter.SaveAndReimport();}
            MaterialAsset("OriginalWoodland","Amiri/OriginalWoodland",Color.white);
            var woodMat=AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Materials/OriginalWoodland.mat");
            var woodTex=AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Resources/Woodland/OriginalWoodland.png");
            if(!woodMat||!woodTex)throw new System.Exception("Original woodland texture missing");
            woodMat.SetTexture("_MainTex",woodTex);EditorUtility.SetDirty(woodMat);
            MaterialAsset("Terrain","Amiri/MobileVertexColor",Color.white);
            foreach(string name in new[]{"SkyPebbleAlbedo","SkyPebbleNormal"}){
                var pebbleImporter=AssetImporter.GetAtPath("Assets/Resources/Materials/"+name+".png") as TextureImporter;
                if(pebbleImporter!=null){pebbleImporter.sRGBTexture=name=="SkyPebbleAlbedo";pebbleImporter.wrapMode=TextureWrapMode.Repeat;pebbleImporter.mipmapEnabled=true;pebbleImporter.anisoLevel=4;pebbleImporter.maxTextureSize=512;pebbleImporter.textureCompression=TextureImporterCompression.Compressed;pebbleImporter.SaveAndReimport();}
            }
            var terrainMat=AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Materials/Terrain.mat");
            var pebbleColor=AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Resources/Materials/SkyPebbleAlbedo.png");
            var pebbleNormal=AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Resources/Materials/SkyPebbleNormal.png");
            if(!terrainMat||!pebbleColor||!pebbleNormal)throw new System.Exception("Stone trail textures missing");
            terrainMat.SetTexture("_SkyPebbles",pebbleColor);terrainMat.SetTexture("_SkyPebbleNormal",pebbleNormal);EditorUtility.SetDirty(terrainMat);
            MaterialAsset("SkyTrailGrass","Amiri/SkyTrailGrass",Color.white);
            var woodGrainImporter=AssetImporter.GetAtPath("Assets/Resources/Materials/SkyWeatheredWood.png") as TextureImporter;
            if(woodGrainImporter!=null){woodGrainImporter.sRGBTexture=true;woodGrainImporter.wrapMode=TextureWrapMode.Repeat;woodGrainImporter.mipmapEnabled=true;woodGrainImporter.anisoLevel=4;woodGrainImporter.maxTextureSize=512;woodGrainImporter.textureCompression=TextureImporterCompression.Compressed;woodGrainImporter.SaveAndReimport();}
            var weatheredWood=AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Resources/Materials/SkyWeatheredWood.png");
            if(!weatheredWood)throw new System.Exception("Weathered plank texture missing");
            terrainMat.SetTexture("_SkyWood",weatheredWood);EditorUtility.SetDirty(terrainMat);
            MaterialAsset("Road","Amiri/MobileRoad",new Color(.48f,.39f,.28f));
            var waterImporter=AssetImporter.GetAtPath("Assets/Resources/Materials/Original/WaterRipples.png") as TextureImporter;
            if(waterImporter!=null){waterImporter.sRGBTexture=false;waterImporter.wrapMode=TextureWrapMode.Repeat;waterImporter.mipmapEnabled=true;waterImporter.maxTextureSize=256;waterImporter.textureCompression=TextureImporterCompression.Uncompressed;waterImporter.SaveAndReimport();}
            MaterialAsset("Water","Amiri/OriginalIslandWater",new Color(.122f,.372f,.478f,.86f));
            var waterMat=AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Materials/Water.mat");
            var ripples=AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Resources/Materials/Original/WaterRipples.png");
            if(!waterMat||!ripples)throw new System.Exception("Original water material missing");waterMat.SetTexture("_Ripples",ripples);EditorUtility.SetDirty(waterMat);
            MaterialAsset("Sky","Amiri/MobileSky",Color.white);
            MaterialAsset("CarShadow","Amiri/MobileContactShadow",Color.white);
            // Keep the runtime car materials in Resources so URP variants are
            // available without placing any third-party model in the game repo.
            MaterialAsset("BMWRuntimeLit","Universal Render Pipeline/Lit",Color.white);
            MaterialAsset("BMWRuntimeGlass","Universal Render Pipeline/Lit",Color.white);
            var bmwGlass=AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Materials/BMWRuntimeGlass.mat");
            bmwGlass.SetFloat("_Surface",1);bmwGlass.SetFloat("_Blend",0);
            bmwGlass.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha);bmwGlass.SetFloat("_DstBlend",(float)BlendMode.OneMinusSrcAlpha);
            bmwGlass.SetFloat("_SrcBlendAlpha",(float)BlendMode.One);bmwGlass.SetFloat("_DstBlendAlpha",(float)BlendMode.OneMinusSrcAlpha);
            bmwGlass.SetFloat("_ZWrite",0);bmwGlass.SetFloat("_Cull",0);
            bmwGlass.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");bmwGlass.SetOverrideTag("RenderType","Transparent");
            bmwGlass.renderQueue=(int)RenderQueue.Transparent;EditorUtility.SetDirty(bmwGlass);
            var bmwLit=AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Materials/BMWRuntimeLit.mat");
            bmwLit.EnableKeyword("_EMISSION");bmwLit.SetColor("_EmissionColor",Color.black);EditorUtility.SetDirty(bmwLit);
            MaterialAsset("WeatherParticle","Amiri/WeatherParticle",Color.white);
            MaterialAsset("WindshieldWeather","Amiri/WindshieldWeather",Color.white);
            MaterialAsset("CarSnowOverlay","Amiri/CarSnowOverlay",Color.white);
            MaterialAsset("RearLampLens","Amiri/RearLampLens",Color.white);
            MaterialAsset("TireTrail","Amiri/TireTrail",Color.white);
            MaterialAsset("VolumeSnow","Amiri/VolumeSnow",Color.white);
            MaterialAsset("Waterfall","Amiri/IslandWaterfall",new Color(.66f,.86f,.91f,1));
            MaterialAsset("ForestStream","Amiri/ForestStream",new Color(.19f,.47f,.44f,1));
            MaterialAsset("ForestAtmosphere","Amiri/ForestAtmosphere",Color.white);
            MaterialAsset("CloudOcean","Amiri/CloudOcean",Color.white);
            var crystalImporter=AssetImporter.GetAtPath("Assets/Resources/Materials/SkyWaterDetail.png") as TextureImporter;
            if(crystalImporter!=null){crystalImporter.sRGBTexture=false;crystalImporter.wrapMode=TextureWrapMode.Repeat;crystalImporter.mipmapEnabled=true;crystalImporter.anisoLevel=2;crystalImporter.maxTextureSize=256;crystalImporter.textureCompression=TextureImporterCompression.Compressed;crystalImporter.SaveAndReimport();}
            MaterialAsset("SkyCrystalWater","Amiri/SkyCrystalWater",Color.white);
            var crystal=AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Materials/SkyCrystalWater.mat");
            var crystalDetail=AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Resources/Materials/SkyWaterDetail.png");
            if(!crystal||!crystalDetail||!ripples)throw new System.Exception("Sky crystal water textures missing");
            crystal.SetTexture("_Ripples",ripples);crystal.SetTexture("_CausticFoam",crystalDetail);EditorUtility.SetDirty(crystal);
            MaterialAsset("SkyWaterWake","Amiri/SkyWaterWake",Color.white);
            var wake=AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Materials/SkyWaterWake.mat");
            wake.SetTexture("_CausticFoam",crystalDetail);EditorUtility.SetDirty(wake);
            MaterialAsset("SkyWaterSpray","Amiri/SkyWaterSpray",Color.white);
            // Shared mobile river and hanging water also use the seamless packed field.
            foreach(string matName in new[]{"ForestStream","Waterfall"}){
                var flow=AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Materials/"+matName+".mat");
                if(flow&&flow.HasProperty("_CausticFoam")){flow.SetTexture("_CausticFoam",crystalDetail);EditorUtility.SetDirty(flow);}
            }
            MaterialAsset("CoastalLimestone","Amiri/CoastalLimestone",new Color(.92f,.93f,.91f,1));
            MaterialAsset("IslandBeacon","Amiri/OriginalIslandBeacon",new Color(1,.79f,.29f,.30f));
            // Ensure imported FBX materials use a supported URP shader, keeping imported textures.
            foreach(string fbx in new[]{"CruiserMid","CruiserLow"}){
                string path="Assets/Resources/CarModels/"+fbx+".fbx";
                var importer=AssetImporter.GetAtPath(path) as ModelImporter;
                if(importer!=null){
                    importer.materialImportMode=ModelImporterMaterialImportMode.ImportViaMaterialDescription;importer.isReadable=false;importer.SaveAndReimport();
                    if(AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Resources/CarTextures/"+fbx+"/materials.json")!=null){OriginalCruiserMaterials.Apply(importer,fbx);continue;}
                    string folder="Assets/Resources/Materials/"+fbx;if(!AssetDatabase.IsValidFolder(folder))AssetDatabase.CreateFolder("Assets/Resources/Materials",fbx);
                    foreach(var source in AssetDatabase.LoadAllAssetsAtPath(path)){
                        if(source is not Material old)continue;
                        string clean=old.name.Replace('/','_').Replace('\\','_').Replace(':','_');
                        string dst=folder+"/"+clean+".mat";var mat=AssetDatabase.LoadAssetAtPath<Material>(dst);
                        if(!mat){
                            mat=new Material(Shader.Find("Universal Render Pipeline/Lit")){name=old.name};
                            if(old.HasProperty("_BaseMap"))mat.SetTexture("_BaseMap",old.GetTexture("_BaseMap"));else if(old.HasProperty("_MainTex"))mat.SetTexture("_BaseMap",old.GetTexture("_MainTex"));
                            if(old.HasProperty("_BaseColor"))mat.SetColor("_BaseColor",old.GetColor("_BaseColor"));else if(old.HasProperty("_Color"))mat.SetColor("_BaseColor",old.GetColor("_Color"));
                            if(old.HasProperty("_BumpMap")){var normal=old.GetTexture("_BumpMap");if(normal){mat.SetTexture("_BumpMap",normal);mat.EnableKeyword("_NORMALMAP");}}
                            mat.SetFloat("_Smoothness",.28f);AssetDatabase.CreateAsset(mat,dst);
                        }
                        string n=old.name.ToLowerInvariant();
                        bool paint=n=="material_32"||n.Contains("smallspecmap__paint")||n.Contains("roof_paint");
                        if(paint){mat.SetColor("_BaseColor",new Color(.114f,.373f,.769f));mat.SetFloat("_Metallic",.48f);mat.SetFloat("_Smoothness",.68f);EditorUtility.SetDirty(mat);}
                        importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material),old.name),mat);
                    }
                    importer.SaveAndReimport();
                }
            }
            PlayerSettings.productName="Amiri Offroad Native";PlayerSettings.companyName="Amiri";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android,"com.amiri.offroadnative");
            PlayerSettings.defaultInterfaceOrientation=UIOrientation.LandscapeLeft;
            PlayerSettings.Android.minSdkVersion=AndroidSdkVersions.AndroidApiLevel23;
            // Pin the intended Android target API for compatibility testing; do not auto-select the builder's newest SDK.
            PlayerSettings.Android.targetSdkVersion=AndroidSdkVersions.AndroidApiLevel35;
            PlayerSettings.Android.forceInternetPermission=true;
            PlayerSettings.Android.targetArchitectures=AndroidArchitecture.ARM64;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android,ScriptingImplementation.IL2CPP);
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            EditorSceneManager.SaveScene(scene,ScenePath);EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(ScenePath,true)};
            AssetDatabase.SaveAssets();Debug.Log("Island test project prepared. Press Play; build Android using menu 2.");
        }
        static void MaterialAsset(string name,string shader,Color color){
            string path="Assets/Resources/Materials/"+name+".mat";var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
            var sh=Shader.Find(shader);if(!sh)throw new System.Exception("Shader not found: "+shader);if(!mat){mat=new Material(sh);AssetDatabase.CreateAsset(mat,path);}else if(mat.shader!=sh)mat.shader=sh;
            if(mat.HasProperty("_Tint"))mat.SetColor("_Tint",color);
            if(mat.HasProperty("_Detail")){var detail=AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Resources/Materials/SurfaceDetail.png");if(detail)mat.SetTexture("_Detail",detail);}
            string[] props={"_Grass","_Soil","_Gravel","_Rock","_Snow","_NGrass","_NSoil","_NGravel","_NRock"};
            string[] names={"grass","soil","grav","rock","snow","n_grass","n_soil","n_grav","n_rock"};
            for(int i=0;i<props.Length;i++)if(mat.HasProperty(props[i])){var tex=AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Resources/Materials/Original/"+names[i]+".jpg");if(tex)mat.SetTexture(props[i],tex);}
            if(mat.HasProperty("_RoadDetail"))mat.SetFloat("_RoadDetail",name=="Road"?1:0);
            EditorUtility.SetDirty(mat);
        }
        [MenuItem("Amiri Offroad/2. Build Android test APK")]
        public static void BuildApk(){
            if(!File.Exists(ScenePath))Prepare();
            if(!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android,BuildTarget.Android))throw new System.Exception("Install Android Build Support with SDK, NDK, and OpenJDK through Unity Hub.");
            Directory.CreateDirectory("Builds");EditorUserBuildSettings.buildAppBundle=false;
            var result=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=new[]{ScenePath},locationPathName="Builds/AmiriOffroad-Island-Test.apk",target=BuildTarget.Android,options=BuildOptions.Development});
            if(result.summary.result!=UnityEditor.Build.Reporting.BuildResult.Succeeded)throw new System.Exception("Android test build failed: "+result.summary.result);
            Debug.Log("Test APK built: Builds/AmiriOffroad-Island-Test.apk");
        }
    }
}

