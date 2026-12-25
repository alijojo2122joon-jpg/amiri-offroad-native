using UnityEngine;
namespace AmiriOffroad.Native {
    // English-only runtime labels; do not load the legacy Dari atlas.
    internal static class OriginalLabels {
        static GUIStyle darkFallback;
        public static void Draw(Rect r,int i,string fallback){
            if(darkFallback==null)darkFallback=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter,wordWrap=true,normal={textColor=HudSkin.Text}};
            darkFallback.fontSize=Mathf.Max(12,Mathf.RoundToInt(r.height*.33f));GUI.Label(r,fallback,darkFallback);
        }
        public static bool Button(Rect r,int i,string fallback,GUIStyle style){
            bool pressed=GUI.Button(r,"",style);Draw(new Rect(r.x+3,r.y+2,r.width-6,r.height-4),i,fallback);return pressed;
        }
    }
}
