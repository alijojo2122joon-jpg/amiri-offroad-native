using UnityEngine;
namespace AmiriOffroad.Native {
    // Shared 9-slice textures: one small texture per HUD state, no per-frame mesh creation.
    internal static class MobileHud {
        static Texture2D normal,pressed,panel;
        static GUIStyle buttonStyle,panelStyle,smallStyle,activeStyle;
        static Texture2D Card(Color fill,Color rim,int radius=13){
            const int n=48;var tex=new Texture2D(n,n,TextureFormat.RGBA32,false);
            var pixels=new Color32[n*n];
            for(int y=0;y<n;y++)for(int x=0;x<n;x++){
                float dx=Mathf.Max(Mathf.Abs(x-(n-1)*.5f)-((n-1)*.5f-radius),0);
                float dy=Mathf.Max(Mathf.Abs(y-(n-1)*.5f)-((n-1)*.5f-radius),0);
                float dist=radius-Mathf.Sqrt(dx*dx+dy*dy);
                Color c=Color.Lerp(rim,fill,Mathf.Clamp01((dist-1.4f)/2.0f));
                c.a*=Mathf.Clamp01(dist+.1f);pixels[y*n+x]=c;
            }
            tex.SetPixels32(pixels);tex.Apply(false,true);tex.filterMode=FilterMode.Bilinear;tex.wrapMode=TextureWrapMode.Clamp;tex.hideFlags=HideFlags.DontSave;
            return tex;
        }
        static GUIStyle MakeStyle(Texture2D bg,Texture2D active){
            var st=new GUIStyle(GUI.skin.button){normal={background=bg,textColor=new Color(.94f,.97f,.98f)},hover={background=bg,textColor=Color.white},active={background=active,textColor=Color.white},focused={background=bg,textColor=Color.white},border=new RectOffset(14,14,14,14),alignment=TextAnchor.MiddleCenter,fontStyle=FontStyle.Bold,padding=new RectOffset(8,8,4,4)};
            return st;
        }
        public static void Ensure(){
            if(buttonStyle!=null)return;
            normal=Card(new Color(.06f,.10f,.12f,.78f),new Color(.72f,.81f,.81f,.36f));
            pressed=Card(new Color(.04f,.46f,.37f,.92f),new Color(.48f,1,.82f,.86f));
            panel=Card(new Color(.035f,.055f,.07f,.86f),new Color(.58f,.72f,.70f,.27f));
            buttonStyle=MakeStyle(normal,pressed);activeStyle=MakeStyle(pressed,pressed);
            panelStyle=new GUIStyle(GUI.skin.box){normal={background=panel},border=new RectOffset(14,14,14,14)};
            smallStyle=new GUIStyle(GUI.skin.label){normal={textColor=new Color(.76f,.86f,.86f)},fontStyle=FontStyle.Normal};
        }
        public static GUIStyle Button(int font){Ensure();buttonStyle.fontSize=font;return buttonStyle;}
        public static GUIStyle Label(int font){Ensure();smallStyle.fontSize=font;return smallStyle;}
        public static void Panel(Rect r){Ensure();GUI.Box(r,GUIContent.none,panelStyle);}
        public static void Control(Rect r,string text,bool held,int font){
            Ensure();var style=held?activeStyle:buttonStyle;style.fontSize=font;GUI.Box(r,text,style);
        }
    }
}
