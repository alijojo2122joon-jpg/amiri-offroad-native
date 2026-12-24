using System;
using System.IO;
using UnityEngine;
namespace AmiriOffroad.Native {
    // Prebaked signed water depth in world space. A single tiny R8 texture
    // avoids camera depth textures, terrain readback and extra render passes.
    public static class CoastalWaterData {
        static Texture2D texture;
        public static void Bind(Material water,MapData source){
            if(!water)return;
            water.SetFloat("_CoastValid",0);
            if(texture){UnityEngine.Object.Destroy(texture);texture=null;}
            var asset=Resources.Load<TextAsset>("Worlds/coast-depth");
            if(!asset||source==null)return;
            try{
                byte[] blob=asset.bytes;
                using var reader=new BinaryReader(new MemoryStream(blob,false));
                if(new string(reader.ReadChars(4))!="CWD1")throw new InvalidDataException("Coastal depth format");
                int w=reader.ReadInt32(),h=reader.ReadInt32();float x=reader.ReadSingle(),z=reader.ReadSingle(),sx=reader.ReadSingle(),sz=reader.ReadSingle();
                if(w<2||h<2||w>2048||h>2048||blob.LongLength!=28L+(long)w*h||!float.IsFinite(x+z+sx+sz)||sx<=0||sz<=0||
                   x>source.X0+.01f||z>source.Z0+.01f||x+sx<source.X0+(source.Width-1)*source.Cell-.01f||z+sz<source.Z0+(source.Height-1)*source.Cell-.01f)
                    throw new InvalidDataException("Coastal depth bounds");
                byte[] pixels=reader.ReadBytes(w*h);
                bool r8=SystemInfo.SupportsTextureFormat(TextureFormat.R8);
                texture=new Texture2D(w,h,r8?TextureFormat.R8:TextureFormat.RGBA32,false,true){
                    name="Island coastal and lake signed depth",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear,anisoLevel=1
                };
                if(r8)texture.LoadRawTextureData(pixels);
                else{var c=new Color32[pixels.Length];for(int i=0;i<c.Length;i++){byte value=pixels[i];c[i]=new Color32(value,value,value,255);}texture.SetPixels32(c);}
                texture.Apply(false,true);
                water.SetTexture("_CoastDepth",texture);water.SetVector("_CoastBounds",new Vector4(x,z,1/sx,1/sz));
                water.SetVector("_CoastTexel",new Vector4(1f/w,1f/h,0,0));water.SetFloat("_CoastValid",1);
                Debug.Log($"Coastal depth ready: {w}x{h}, {(r8?"R8":"RGBA32")}");
            }catch(Exception e){
                if(texture){UnityEngine.Object.Destroy(texture);texture=null;}
                Debug.LogWarning("Coast depth unavailable: "+e.Message);
            }finally{Resources.UnloadAsset(asset);}
        }
    }
}
