using UnityEngine;
namespace AmiriOffroad.Native {
    // Rasterized shaped Dari labels, because the default legacy GUI font does not shape Arabic reliably.
    internal static class OriginalLabels {
        static Texture2D atlas;
        public static void Draw(Rect r,int i,string fallback){
            if(!atlas)atlas=Resources.Load<Texture2D>("HUD/OriginalLabels");
            if(!atlas){GUI.Label(r,fallback);return;}
            float x=(i%4)/4f,y=1-(i/4+1)/6f;float aspect=(atlas.width/4f)/(atlas.height/6f);float rw=Mathf.Min(r.width,r.height*aspect),rh=rw/aspect;r=new Rect(r.center.x-rw*.5f,r.center.y-rh*.5f,rw,rh);
            GUI.DrawTextureWithTexCoords(r,atlas,new Rect(x,y,.25f,1/6f),true);
        }
        public static bool Button(Rect r,int i,string fallback,GUIStyle style){
            bool pressed=GUI.Button(r,"",style);Draw(new Rect(r.x+3,r.y+2,r.width-6,r.height-4),i,fallback);return pressed;
        }
    }
}

