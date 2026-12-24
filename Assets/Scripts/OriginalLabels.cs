using UnityEngine;
namespace AmiriOffroad.Native {
    // Rasterized shaped Dari labels, because the default legacy GUI font does not shape Arabic reliably.
    internal static class OriginalLabels {
        static Texture2D atlas;static GUIStyle darkFallback;
        public static void Draw(Rect r,int i,string fallback){
            if(!atlas)atlas=Resources.Load<Texture2D>("HUD/OriginalLabels");
            if(!atlas){if(darkFallback==null)darkFallback=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter,normal={textColor=HudSkin.Text}};darkFallback.fontSize=Mathf.Max(12,Mathf.RoundToInt(r.height*.34f));GUI.Label(r,fallback,darkFallback);return;}
            Color old=GUI.color;GUI.color=HudSkin.Text;AtlasLabelBounds.Draw(atlas,r,i,false);GUI.color=old;
        }
        public static bool Button(Rect r,int i,string fallback,GUIStyle style){
            bool pressed=GUI.Button(r,"",style);Draw(new Rect(r.x+3,r.y+2,r.width-6,r.height-4),i,fallback);return pressed;
        }
    }
}

