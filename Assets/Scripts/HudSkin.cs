using UnityEngine;
namespace AmiriOffroad.Native {
    // Purpose-built dashboard skin. All images are cached tiny procedural textures,
    // with legible restrained contrast and no runtime external art or post effects.
    public static class HudSkin {
        static Texture2D pedal,pedalDown,round,roundOn,roundDown,pill,pillOn,pillDown,card;
        static GUIStyle iconNormal,iconOn,buttonNormal,buttonOn,cardStyle;
        static readonly Color Ink=new Color(.035f,.055f,.066f,.88f);
        static readonly Color Top=new Color(.15f,.205f,.218f,.90f);
        static readonly Color Edge=new Color(.44f,.56f,.58f,.72f);
        static readonly Color Mint=new Color(.41f,.84f,.72f,.98f);
        static readonly Color White=new Color(.91f,.96f,.95f,1);
        public static Texture2D Pedal=>pedal?pedal:(pedal=Make(96,160,20,0));
        public static Texture2D PedalDown=>pedalDown?pedalDown:(pedalDown=Make(96,160,20,1));
        public static Texture2D Panel=>pill?pill:(pill=Make(96,56,18,2));
        static Texture2D Round=>round?round:(round=Make(96,96,44,2));
        static Texture2D RoundOn=>roundOn?roundOn:(roundOn=Make(96,96,44,3));
        static Texture2D RoundDown=>roundDown?roundDown:(roundDown=Make(96,96,44,4));
        static Texture2D PillOn=>pillOn?pillOn:(pillOn=Make(96,56,18,3));
        static Texture2D PillDown=>pillDown?pillDown:(pillDown=Make(96,56,18,4));
        static Texture2D Card=>card?card:(card=Make(128,96,14,5));
        static Texture2D Make(int w,int h,float radius,int mode){
            var tex=new Texture2D(w,h,TextureFormat.RGBA32,false){name="Amiri dash skin "+mode,filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
            var px=new Color32[w*h];bool tread=mode<=1,selected=mode==3,pressed=mode==1||mode==4;
            for(int y=0;y<h;y++)for(int x=0;x<w;x++){
                float dx=Mathf.Abs(x+.5f-w*.5f)-(w*.5f-radius-2),dy=Mathf.Abs(y+.5f-h*.5f)-(h*.5f-radius-2);
                float sd=Mathf.Sqrt(Mathf.Max(dx,0)*Mathf.Max(dx,0)+Mathf.Max(dy,0)*Mathf.Max(dy,0))+Mathf.Min(Mathf.Max(dx,dy),0)-radius;
                float alpha=1-Mathf.SmoothStep(0,1,Mathf.Clamp01(sd+.55f));
                float line=1-Mathf.SmoothStep(0,1,Mathf.Clamp01((-sd-.65f)/2.1f));
                float yy=y/(float)(h-1),gloss=Mathf.SmoothStep(0,1,yy);
                Color c=Color.Lerp(Ink,Top,gloss*.72f);
                if(mode==5)c=Color.Lerp(new Color(.027f,.045f,.055f,.90f),new Color(.095f,.145f,.156f,.93f),gloss*.60f);
                if(selected)c=Color.Lerp(new Color(.04f,.16f,.16f,.95f),new Color(.18f,.39f,.35f,.97f),gloss*.55f);
                if(pressed)c=Color.Lerp(c,new Color(.16f,.31f,.29f,.98f),.65f);
                if(tread){
                    float fx=x/(float)(w-1),fy=y/(float)(h-1);
                    float grip=Mathf.Abs(Mathf.Repeat(fy*13f+(fx-.5f)*.34f,1)-.5f);
                    float ridged=1-Mathf.SmoothStep(.15f,.30f,grip);
                    if(fx>.16f&&fx<.84f&&fy>.13f&&fy<.78f)c=Color.Lerp(c,new Color(.32f,.38f,.38f,.94f),ridged*.30f);
                    float metallic=1-Mathf.SmoothStep(.6f,2.1f,Mathf.Abs(sd+4));
                    c=Color.Lerp(c,new Color(.61f,.69f,.68f,.9f),metallic*.55f);
                }
                c=Color.Lerp(c,selected?Mint:Edge,line*(mode==5?.40f:.76f));
                c.a*=alpha;px[y*w+x]=c;
            }
            tex.SetPixels32(px);tex.Apply(false,true);return tex;
        }
        static GUIStyle Style(Texture2D normal,Texture2D active,bool slice){
            var s=new GUIStyle(GUIStyle.none){alignment=TextAnchor.MiddleCenter,fontStyle=FontStyle.Bold,wordWrap=false};
            s.normal.background=normal;s.hover.background=normal;s.focused.background=normal;s.active.background=active;s.onNormal.background=normal;s.onActive.background=active;
            s.normal.textColor=White;s.hover.textColor=White;s.active.textColor=Color.white;s.focused.textColor=White;s.onNormal.textColor=White;s.onActive.textColor=White;
            s.border=slice?new RectOffset(20,20,20,20):new RectOffset(0,0,0,0);
            s.padding=new RectOffset(6,6,3,3);return s;
        }
        public static GUIStyle IconButton(bool on){if(on){if(iconOn==null)iconOn=Style(RoundOn,RoundDown,false);return iconOn;}if(iconNormal==null)iconNormal=Style(Round,RoundDown,false);return iconNormal;}
        public static GUIStyle Button(bool on=false){if(on){if(buttonOn==null)buttonOn=Style(PillOn,PillDown,true);return buttonOn;}if(buttonNormal==null)buttonNormal=Style(Panel,PillDown,true);return buttonNormal;}
        public static void DrawCard(Rect r){if(cardStyle==null){cardStyle=Style(Card,Card,true);}GUI.Box(r,GUIContent.none,cardStyle);}
        public static void Fill(Rect r,Color color){Color old=GUI.color;GUI.color=color;GUI.DrawTexture(r,Texture2D.whiteTexture);GUI.color=old;}
        public static void Meter(Rect r,float value,Color color){
            Fill(r,new Color(.30f,.39f,.40f,.60f));if(value>0)Fill(new Rect(r.x,r.y,r.width*Mathf.Clamp01(value),r.height),color);
        }
    }
}
