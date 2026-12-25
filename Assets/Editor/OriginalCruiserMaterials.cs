using System;
using System.IO;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
namespace AmiriOffroad.Native.Editor {
    // Original GLB embedded JPEGs, material factors and name mapping, not
    // generic gray FBX fallback. Numeric prefixes are mandatory on Windows:
    // the GLB has both "material" (opaque texture) and "Material" (glass).
    public static class OriginalCruiserMaterials {
        [Serializable] sealed class Profiles {public Profile[] materials;}
        [Serializable] sealed class Profile {
            public string name,texture;public float[] rgba;public float roughness,metallic;public bool transparent,doubleSided;
        }
        static string Normalize(string name)=>name.Replace(".", "_").Replace(" ", "_").ToLowerInvariant();
        // The original door map is albedo/decal only. A uniform satin
        // clearcoat keeps its graphic and authentic panel seams but prevents
        // a sharp sky/ground highlight from making the side look dented.
        internal static void ConfigurePaintMaterial(Material mat){
            mat.SetFloat("_Metallic",.19f);mat.SetFloat("_Smoothness",.39f);
            mat.SetFloat("_EnvironmentReflections",1);mat.DisableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            foreach(string name in new[]{"_BumpMap","_ParallaxMap","_DetailNormalMap","_MetallicGlossMap"})
                if(mat.HasProperty(name))mat.SetTexture(name,null);
            foreach(string name in new[]{"_BumpScale","_Parallax","_DetailNormalMapScale","_SmoothnessTextureChannel","_ClearCoatMask"})
                if(mat.HasProperty(name))mat.SetFloat(name,0);
            foreach(string key in new[]{"_NORMALMAP","_PARALLAXMAP","_METALLICSPECGLOSSMAP","_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A","_CLEARCOAT","_CLEARCOATMAP"})
                mat.DisableKeyword(key);
        }
        public static void Apply(ModelImporter importer,string model){
            string src="Assets/Resources/CarTextures/"+model+"/";
            var profileAsset=AssetDatabase.LoadAssetAtPath<TextAsset>(src+"materials.json");
            if(!profileAsset)return;
            var profiles=JsonUtility.FromJson<Profiles>(profileAsset.text);if(profiles==null||profiles.materials==null)return;
            string dir="Assets/Resources/Materials/"+model;
            if(!AssetDatabase.IsValidFolder(dir))AssetDatabase.CreateFolder("Assets/Resources/Materials",model);
            var originalNames=new HashSet<string>(StringComparer.Ordinal);
            foreach(var pair in importer.GetExternalObjectMap())if(pair.Key.type==typeof(Material))originalNames.Add(pair.Key.name);
            foreach(var a in AssetDatabase.LoadAllAssetsAtPath(importer.assetPath))if(a is Material old)originalNames.Add(old.name);
            var mappings=new Dictionary<string,Material>(StringComparer.Ordinal);int n=0;
            foreach(Profile p in profiles.materials){
                int index=n++;string path=dir+"/Original_"+index.ToString("D2")+".mat";
                var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
                if(!mat){var shader=Shader.Find("Universal Render Pipeline/Lit");if(!shader)throw new Exception("URP Lit unavailable");mat=new Material(shader);AssetDatabase.CreateAsset(mat,path);}
                mat.name=p.name;
                string lower=p.name.ToLowerInvariant();bool paint=lower=="material_32"||lower.Contains("smallspecmap__paint")||lower.Contains("roof_paint");
                bool glass=p.transparent;Color baseColor=p.rgba!=null&&p.rgba.Length==4?new Color(p.rgba[0],p.rgba[1],p.rgba[2],p.rgba[3]):Color.white;
                // glTF factors are linear; keep the corresponding sRGB inspector value.
                baseColor=baseColor.gamma;
                if(paint){ColorUtility.TryParseHtmlString("#1d5fc4",out baseColor);ConfigurePaintMaterial(mat);}
                else{mat.SetFloat("_Metallic",Mathf.Clamp01(p.metallic));mat.SetFloat("_Smoothness",Mathf.Clamp01(1-p.roughness));}
                if(glass){ColorUtility.TryParseHtmlString("#5d7380",out baseColor);baseColor.a=.30f;mat.SetFloat("_Metallic",.08f);mat.SetFloat("_Smoothness",.86f);mat.SetFloat("_EnvironmentReflections",1);mat.DisableKeyword("_ENVIRONMENTREFLECTIONS_OFF");}
                else baseColor.a=1;
                mat.SetColor("_BaseColor",baseColor);
                Texture2D tex=null;
                if(!glass&&!string.IsNullOrEmpty(p.texture)){
                    string file=src+p.texture+".jpg";tex=AssetDatabase.LoadAssetAtPath<Texture2D>(file);if(!tex){file=src+p.texture+".png";tex=AssetDatabase.LoadAssetAtPath<Texture2D>(file);}
                    if(tex){var ti=AssetImporter.GetAtPath(file) as TextureImporter;if(ti!=null){ti.sRGBTexture=true;ti.mipmapEnabled=true;ti.anisoLevel=4;ti.maxTextureSize=2048;ti.textureCompression=TextureImporterCompression.Compressed;ti.SaveAndReimport();tex=AssetDatabase.LoadAssetAtPath<Texture2D>(file);}}
                }
                mat.SetTexture("_BaseMap",tex);mat.SetFloat("_Cull",0);
                mat.SetFloat("_Surface",glass?1:0);mat.SetFloat("_Blend",0);
                mat.SetFloat("_SrcBlend",glass?(float)BlendMode.SrcAlpha:(float)BlendMode.One);
                mat.SetFloat("_DstBlend",glass?(float)BlendMode.OneMinusSrcAlpha:(float)BlendMode.Zero);
                mat.SetFloat("_SrcBlendAlpha",(float)BlendMode.One);
                mat.SetFloat("_DstBlendAlpha",glass?(float)BlendMode.OneMinusSrcAlpha:(float)BlendMode.Zero);
                mat.SetFloat("_ZWrite",glass?0:1);mat.SetFloat("_AlphaClip",0);
                mat.SetOverrideTag("RenderType",glass?"Transparent":"Opaque");mat.renderQueue=glass?(int)RenderQueue.Transparent:(int)RenderQueue.Geometry;
                if(glass)mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");else mat.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.DisableKeyword("_ALPHATEST_ON");mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                bool lamp=lower=="flsh"||lower=="ligh"||lower=="glass_tail_light"||lower=="xt_5_red"||lower.Contains("generic_detail2")||lower.Contains("vehiclelights128");
                if(lamp){mat.EnableKeyword("_EMISSION");mat.SetTexture("_EmissionMap",tex);mat.SetColor("_EmissionColor",Color.black);}
                EditorUtility.SetDirty(mat);mappings[p.name]=mat;importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material),p.name),mat);
            }
            // All exact original named surfaces are mapped even if FBX extraction
            // previously exposed only opaque imported proxy materials.
            // Blender/FBX may replace punctuation. Only use an alias if the
            // normalized name identifies exactly one original surface.
            foreach(string old in originalNames){if(mappings.ContainsKey(old))continue;Material found=null;int matches=0;string k=Normalize(old);
                foreach(var pair in mappings)if(Normalize(pair.Key)==k){found=pair.Value;matches++;}
                if(matches==1)importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material),old),found);
                else Debug.LogWarning("Original Cruiser material unmatched or ambiguous: "+old);
            }
            AssetDatabase.SaveAssets();importer.SaveAndReimport();
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(importer.assetPath);
            var used=new HashSet<Material>();int textured=0,glassCount=0;
            if(prefab)foreach(var renderer in prefab.GetComponentsInChildren<Renderer>(true))foreach(var m in renderer.sharedMaterials){
                if(!m||!used.Add(m))continue;if(m.HasProperty("_BaseMap")&&m.GetTexture("_BaseMap"))textured++;
                if(m.HasProperty("_Surface")&&m.GetFloat("_Surface")>.5f)glassCount++;
            }
            Debug.Log("Original material mappings for "+model+": "+n+", used="+used.Count+", textured="+textured+", transparent="+glassCount);
            if(textured==0||glassCount==0)throw new Exception("Original Cruiser remap incomplete: "+model+" (missing textures or transparent glass; inspect importer names)");
        }
    }
}
