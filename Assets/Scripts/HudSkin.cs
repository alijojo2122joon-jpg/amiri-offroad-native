using UnityEngine;
namespace AmiriOffroad.Native {
    // Purpose-built dashboard skin. All images are cached tiny procedural textures,
    // with legible restrained contrast and no runtime external art or post effects.
    public static class HudSkin {
        static Texture2D pedal,pedalDown,round,roundOn,roundDown,pill,pillOn,pillDown,card;
        static GUIStyle iconNormal,iconOn,buttonNormal,buttonOn,cardStyle;
        public static readonly Color Text=new Color(.13f,.19f,.17f,1);
        public static readonly Color Muted=new Color(.29f,.36f,.33f,1);
        public static readonly Color Mint=new Color(.66f,.88f,.79f,1);
        public static readonly Color Ivory=new Color(.91f,.90f,.86f,1);
        static readonly Color Shadow=new Color(.13f,.20f,.17f,1);
        public static Texture2D Pedal=>pedal?pedal:(pedal=Make(96,160,20,0));
        public static Texture2D PedalDown=>pedalDown?pedalDown:(pedalDown=Make(96,160,20,1));
        public static Texture2D Panel=>pill?pill:(pill=Make(96,56,18,2));
        static Texture2D Round=>round?round:(round=Make(96,96,44,2));
        static Texture2D RoundOn=>roundOn?roundOn:(roundOn=Make(96,96,44,3));
        static Texture2D RoundDown=>roundDown?roundDown:(roundDown=Make(96,96,44,4));
        static Texture2D PillOn=>pillOn?pillOn:(pillOn=Make(96,56,18,3));
        static Texture2D PillDown=>pillDown?pillDown:(pillDown=Make(96,56,18,4));
        static Texture2D Card=>card?card:(card=Make(128,96,14,5));
        static float Distance(float x,float y,float w,float h,float radius,float margin){
            float dx=Mathf.Abs(x-w*.5f)-(w*.5f-margin-radius),dy=Mathf.Abs(y-h*.5f)-(h*.5f-margin-radius);
            return Mathf.Sqrt(Mathf.Max(dx,0)*Mathf.Max(dx,0)+Mathf.Max(dy,0)*Mathf.Max(dy,0))+Mathf.Min(Mathf.Max(dx,dy),0)-radius;
        }
        static float Soft(float a,float b,float x)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,x));
        static Texture2D Make(int w,int h,float radius,int mode){
            var tex=new Texture2D(w,h,TextureFormat.RGBA32,false){name="Amiri ceramic UI "+mode,filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
            var px=new Color32[w*h];bool tread=mode<=1,selected=mode==3,pressed=mode==1||mode==4,cardMode=mode==5;
            float margin=cardMode?5.5f:7f;radius=Mathf.Min(radius,Mathf.Min(w,h)*.5f-margin);
            for(int y=0;y<h;y++)for(int x=0;x<w;x++){
                float xx=x+.5f,yy=y+.5f,sd=Distance(xx,yy,w,h,radius,margin+(pressed?1f:0));
                float body=1-Soft(-.5f,.5f,sd);
                float sh=Distance(xx-2.6f,yy+3.8f,w,h,radius,margin);
                float shadow=(1-Soft(-.7f,5.6f,sh))*(pressed?.23f:.51f);
                float top=Soft(0,1,yy/h*.72f+(1-xx/w)*.28f);
                Color bottom=selected?new Color(.49f,.75f,.63f):new Color(.76f,.76f,.71f);
                Color light=selected?new Color(.85f,.97f,.88f):new Color(.99f,.98f,.95f);
                if(cardMode){bottom=new Color(.85f,.84f,.80f);light=new Color(.98f,.97f,.93f);}
                if(pressed){bottom=new Color(.59f,.79f,.69f);light=new Color(.83f,.92f,.86f);}
                Color c=Color.Lerp(bottom,light,top);
                float edge=1-Soft(.4f,3.8f,-sd);
                Color rim=Color.Lerp(new Color(.49f,.55f,.49f),new Color(1,1,.97f),pressed?1-top:top);
                if(selected){rim=Color.Lerp(new Color(.37f,.67f,.54f),new Color(.94f,1,.95f),top);}
                c=Color.Lerp(c,rim,edge*.86f);
                if(selected){
                    float focus=(1-Soft(.6f,2.4f,Mathf.Abs(sd+3.2f)));
                    c=Color.Lerp(c,new Color(.66f,.96f,.80f),focus*.65f);
                }
                if(tread){
                    float fx=xx/w,fy=yy/h;
                    float groove=Mathf.Abs(Mathf.Repeat(fy*13f+(fx-.5f)*.34f,1)-.5f);
                    float ridged=1-Soft(.10f,.26f,groove);
                    if(fx>.16f&&fx<.84f&&fy>.13f&&fy<.78f)c=Color.Lerp(c,new Color(.39f,.48f,.44f),ridged*.30f);
                    float chamfer=1-Soft(.6f,1.9f,Mathf.Abs(sd+4));
                    c=Color.Lerp(c,new Color(.99f,.99f,.95f),chamfer*.60f);
                }
                // Alpha-composite a soft offset shadow into the padded texture so
                // the embossed affordance follows the button without extra draws.
                float ba=body*(cardMode?.98f:.97f),sa=shadow*(1-ba),alpha=ba+sa;
                Color result=alpha>.0001f?(c*ba+Shadow*sa)/alpha:Color.clear;
                result.a=alpha;px[y*w+x]=result;
            }
            tex.SetPixels32(px);tex.Apply(false,true);return tex;
        }
        static GUIStyle Style(Texture2D normal,Texture2D active,bool slice){
            var s=new GUIStyle(GUIStyle.none){alignment=TextAnchor.MiddleCenter,fontStyle=FontStyle.Bold,wordWrap=false};
            s.normal.background=normal;s.hover.background=normal;s.focused.background=normal;s.active.background=active;s.onNormal.background=normal;s.onActive.background=active;
            s.normal.textColor=Text;s.hover.textColor=Text;s.active.textColor=Text;s.focused.textColor=Text;s.onNormal.textColor=Text;s.onActive.textColor=Text;
            s.border=slice?new RectOffset(20,20,20,20):new RectOffset(0,0,0,0);
            s.padding=new RectOffset(6,6,3,3);return s;
        }
        public static GUIStyle IconButton(bool on){if(on){if(iconOn==null)iconOn=Style(RoundOn,RoundDown,false);return iconOn;}if(iconNormal==null)iconNormal=Style(Round,RoundDown,false);return iconNormal;}
        public static GUIStyle Button(bool on=false){if(on){if(buttonOn==null)buttonOn=Style(PillOn,PillDown,true);return buttonOn;}if(buttonNormal==null)buttonNormal=Style(Panel,PillDown,true);return buttonNormal;}
        public static void DrawCard(Rect r){if(cardStyle==null){cardStyle=Style(Card,Card,true);}GUI.Box(r,GUIContent.none,cardStyle);}
        public static void Fill(Rect r,Color color){Color old=GUI.color;GUI.color=color;GUI.DrawTexture(r,Texture2D.whiteTexture);GUI.color=old;}
        public static void Meter(Rect r,float value,Color color){
            Fill(r,new Color(.47f,.54f,.49f,.67f));if(value>0)Fill(new Rect(r.x,r.y,r.width*Mathf.Clamp01(value),r.height),color);
        }
    }
}
