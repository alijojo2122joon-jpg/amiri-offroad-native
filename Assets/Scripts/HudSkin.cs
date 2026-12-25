using UnityEngine;
namespace AmiriOffroad.Native {
    // Purpose-built dashboard skin. All images are cached tiny procedural textures,
    // with legible restrained contrast and no runtime external art or post effects.
    public static class HudSkin {
        static readonly RectOffset NoMargin=new RectOffset(0,0,0,0);
        static Texture2D pedal,pedalDown,pedalBrakeDown,round,roundOn,roundDown,pill,pillOn,pillDown,card,inset,backdrop;
        static GUIStyle iconNormal,iconOn,buttonNormal,buttonOn,cardStyle,sliderTrack,sliderThumb,chipLabel;
        static readonly GUIContent measure=new GUIContent();
        public static readonly Color Text=new Color(.13f,.19f,.17f,1);
        public static readonly Color Muted=new Color(.29f,.36f,.33f,1);
        public static readonly Color Mint=new Color(.66f,.88f,.79f,1);
        public static readonly Color Ivory=new Color(.91f,.90f,.86f,1);
        public static readonly Color Pine=new Color(.12f,.29f,.23f,1);
        public static readonly Color Brake=new Color(.86f,.31f,.24f,1);
        public static readonly Color Gas=new Color(.24f,.66f,.46f,1);
        static readonly Color Shadow=new Color(.13f,.20f,.17f,1);
        public static Texture2D Pedal=>pedal?pedal:(pedal=Make(96,160,20,0));
        public static Texture2D PedalDown=>pedalDown?pedalDown:(pedalDown=Make(96,160,20,1));
        public static Texture2D PedalBrakeDown=>pedalBrakeDown?pedalBrakeDown:(pedalBrakeDown=Make(96,160,20,6));
        static Texture2D Inset=>inset?inset:(inset=Make(96,32,15,7));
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
            var px=new Color32[w*h];bool brake=mode==6,well=mode==7,tread=mode<=1||brake,selected=mode==3,pressed=mode==1||mode==4||brake||well,cardMode=mode==5;
            float margin=cardMode?5.5f:well?3f:7f;radius=Mathf.Min(radius,Mathf.Min(w,h)*.5f-margin);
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
                if(brake){bottom=new Color(.82f,.56f,.47f);light=new Color(.99f,.84f,.75f);}
                if(well){bottom=new Color(.74f,.77f,.71f);light=new Color(.56f,.64f,.58f);}
                Color c=Color.Lerp(bottom,light,top);
                float edge=1-Soft(.4f,3.8f,-sd);
                // Fine second bevel inside the ceramic lip; wider highlights remain readable on bright snow.
                float fine=(1-Soft(.35f,1.65f,Mathf.Abs(sd+4.35f)));
                c=Color.Lerp(c,new Color(1,1,.96f),fine*(well?.09f:.30f)*top);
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
            s.padding=new RectOffset(6,6,3,3);s.clipping=TextClipping.Clip;return s;
        }
        public static GUIStyle IconButton(bool on){if(on){if(iconOn==null)iconOn=Style(RoundOn,RoundDown,false);return iconOn;}if(iconNormal==null)iconNormal=Style(Round,RoundDown,false);return iconNormal;}
        public static GUIStyle Button(bool on=false){if(on){if(buttonOn==null)buttonOn=Style(PillOn,PillDown,true);return buttonOn;}if(buttonNormal==null)buttonNormal=Style(Panel,PillDown,true);return buttonNormal;}
        public static void DrawCard(Rect r){if(cardStyle==null){cardStyle=Style(Card,Card,true);}GUI.Box(r,GUIContent.none,cardStyle);}
        // Measure actual glyph widths without allocating GUIContent per draw. The
        // calling code can give every caption the same baseline and still fit small screens.
        public static void FitFont(GUIStyle style,Rect rect,string caption,float desired,float min=8){
            if(style==null)return;
            int f=Mathf.Max(1,Mathf.FloorToInt(Mathf.Min(desired,rect.height*.76f)));
            int floor=Mathf.Max(1,Mathf.Min(f,Mathf.RoundToInt(min)));
            measure.text=caption??string.Empty;
            float allowed=Mathf.Max(1,rect.width-2*Mathf.Max(3,rect.height*.07f));
            style.fontSize=f;
            Vector2 size=style.CalcSize(measure);
            if(size.x>allowed&&f>floor){f=Mathf.Clamp(Mathf.FloorToInt(f*allowed/Mathf.Max(1,size.x)),floor,f);style.fontSize=f;}
            while(f>floor&&style.CalcSize(measure).x>allowed)style.fontSize=--f;
        }
        public static void TextLabel(Rect r,string caption,GUIStyle style,float desired,float min=8){
            FitFont(style,r,caption,desired,min);GUI.Label(r,caption,style);
        }
        public static bool TextButton(Rect r,string caption,bool on=false,float desired=0){
            GUIStyle s=Button(on);FitFont(s,r,caption,desired>0?desired:r.height*.32f);return GUI.Button(r,caption,s);
        }
        public static float Slider(Rect r,float value,float min,float max){
            if(sliderTrack==null){sliderTrack=Style(Inset,Inset,true);sliderTrack.border=new RectOffset(12,12,12,12);sliderThumb=Style(Round,RoundDown,false);}
            float sz=Mathf.Max(12,Mathf.Min(r.height,r.width*.27f));
            sliderTrack.fixedHeight=sz*.56f;
            sliderTrack.margin=NoMargin;
            sliderThumb.fixedHeight=sliderThumb.fixedWidth=sz;
            // Unity draws the custom recessed rail/raised thumb in the supplied touch region.
            return GUI.HorizontalSlider(r,value,min,max,sliderTrack,sliderThumb);
        }
        public static void Chip(Rect r,string caption,bool on=false){
            if(chipLabel==null)chipLabel=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter,fontStyle=FontStyle.Bold,normal={textColor=Text},clipping=TextClipping.Clip};
            GUI.DrawTexture(r,on?PillOn:Panel,ScaleMode.StretchToFill,true);
            TextLabel(r,caption,chipLabel,r.height*.36f,7);
        }
        public static void SectionLine(Rect r){Fill(r,new Color(.40f,.46f,.40f,.28f));}
        public static void DrawBackdrop(Rect rect){
            if(!backdrop){
                const int W=192,H=108;backdrop=new Texture2D(W,H,TextureFormat.RGBA32,false){name="Amiri calm mountain backdrop",filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
                var pixels=new Color32[W*H];
                for(int y=0;y<H;y++)for(int x=0;x<W;x++){
                    float u=(float)x/(W-1),v=(float)y/(H-1);
                    Color c=Color.Lerp(new Color(.65f,.73f,.68f),new Color(.89f,.91f,.85f),v);
                    float far=.29f+.055f*Mathf.Sin(u*14f)+.035f*Mathf.Sin(u*31f+1.9f);
                    float near=.13f+.036f*Mathf.Sin(u*18f+.7f)+.025f*Mathf.Sin(u*41f);
                    c=Color.Lerp(c,new Color(.39f,.54f,.48f),(1-Soft(far-.015f,far+.015f,v))*.29f);
                    c=Color.Lerp(c,new Color(.31f,.43f,.37f),(1-Soft(near-.015f,near+.015f,v))*.37f);
                    pixels[y*W+x]=c;
                }
                backdrop.SetPixels32(pixels);backdrop.Apply(false,true);
            }
            GUI.DrawTexture(rect,backdrop,ScaleMode.StretchToFill,true);
        }
        public static void Fill(Rect r,Color color){Color old=GUI.color;GUI.color=color;GUI.DrawTexture(r,Texture2D.whiteTexture);GUI.color=old;}
        public static void Meter(Rect r,float value,Color color){
            Fill(r,new Color(.29f,.37f,.32f,.60f));if(value>0){Rect bar=new Rect(r.x,r.y,r.width*Mathf.Clamp01(value),r.height);Fill(bar,color);Fill(new Rect(bar.x,bar.y,bar.width,Mathf.Max(1,bar.height*.22f)),new Color(1,1,.96f,.30f));}
        }
    }
}
