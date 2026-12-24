using UnityEngine;
namespace AmiriOffroad.Native {
    // Code-native UI art: no additional asset download, one small static
    // texture per control shape. Aspect ratios follow the original pedal layout.
    public static class HudSkin {
        static Texture2D pedal,panel;
        public static Texture2D Pedal{get{if(!pedal)pedal=Make(80,144,true);return pedal;}}
        public static Texture2D Panel{get{if(!panel)panel=Make(64,64,false);return panel;}}
        static Texture2D Make(int width,int height,bool tread){
            var tex=new Texture2D(width,height,TextureFormat.RGBA32,false){name=tread?"Amiri rubber pedal":"Amiri control panel",filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
            var pixels=new Color32[width*height];float radius=tread?12:11;
            for(int y=0;y<height;y++)for(int x=0;x<width;x++){
                float dx=Mathf.Abs(x+.5f-width*.5f)-(width*.5f-radius-2),dy=Mathf.Abs(y+.5f-height*.5f)-(height*.5f-radius-2);
                float dist=Mathf.Sqrt(Mathf.Max(dx,0)*Mathf.Max(dx,0)+Mathf.Max(dy,0)*Mathf.Max(dy,0))+Mathf.Min(Mathf.Max(dx,dy),0)-radius;
                float alpha=1-Mathf.SmoothStep(0,1,Mathf.Clamp01(dist+.5f));
                float edge=1-Mathf.SmoothStep(0,1,Mathf.Clamp01((-dist-1.5f)/3.5f));
                float yy=y/(float)(height-1),v=.15f+.075f*yy+edge*.15f;
                if(tread&&x>10&&x<width-10&&y>10&&y<height*.67f){
                    float groove=Mathf.Abs(Mathf.Repeat(y*.145f,1)-.5f);v+=groove<.15f?.065f:groove>.38f?-.045f:0;
                }
                pixels[y*width+x]=new Color(v*.83f,v*.94f,v,alpha*.91f);
            }
            tex.SetPixels32(pixels);tex.Apply(false,true);return tex;
        }
    }
}
