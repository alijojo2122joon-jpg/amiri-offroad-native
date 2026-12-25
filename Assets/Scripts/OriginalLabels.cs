using UnityEngine;
namespace AmiriOffroad.Native {
    // English-only runtime labels; do not load the legacy Dari atlas.
    internal static class OriginalLabels {
        static GUIStyle darkFallback;
        public static void Draw(Rect r,int i,string fallback){
            if(darkFallback==null)darkFallback=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter,wordWrap=false,normal={textColor=HudSkin.Text}};
            HudSkin.TextLabel(r,fallback,darkFallback,r.height*.33f,6);
        }
        public static bool Button(Rect r,int i,string fallback,GUIStyle style){
            bool pressed=GUI.Button(r,"",style);Draw(new Rect(r.x+3,r.y+2,r.width-6,r.height-4),i,fallback);return pressed;
        }
    }
}
