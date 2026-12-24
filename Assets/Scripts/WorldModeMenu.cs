using UnityEngine;
namespace AmiriOffroad.Native {
    // Mode chooser loads no map. Original free island remains available; the
    // Sky Journey is a new self-contained campaign and has independent progress.
    public sealed class WorldModeMenu : MonoBehaviour {
        Camera backdrop;GUIStyle title,sub,action,active;
        public static void Open(){if(!FindAnyObjectByType<WorldModeMenu>())new GameObject("Amiri world selection").AddComponent<WorldModeMenu>();}
        void Start(){var go=new GameObject("Menu backdrop");go.transform.SetParent(transform,false);backdrop=go.AddComponent<Camera>();backdrop.clearFlags=CameraClearFlags.SolidColor;backdrop.backgroundColor=new Color(.76f,.81f,.78f);backdrop.cullingMask=0;}
        void Choose(bool sky,bool fresh){
            if(fresh){PlayerPrefs.SetInt("amiri.sky.stage",0);PlayerPrefs.Save();}
            enabled=false;if(backdrop)backdrop.enabled=false;Destroy(gameObject);
            if(sky)new GameObject("Amiri Sky Journey").AddComponent<SkyAdventureGame>();else new GameObject("Amiri Offroad | Island free drive").AddComponent<IslandGame>();
        }
        void OnGUI(){
            if(NativeUpdateGate.IsBlocked)return;
            Rect safe=DrivingUI.SafeRect();float w=safe.width,h=safe.height;
            if(title==null){title=new GUIStyle(GUI.skin.label){fontStyle=FontStyle.Bold,alignment=TextAnchor.MiddleCenter,normal={textColor=HudSkin.Text}};sub=new GUIStyle(GUI.skin.label){wordWrap=true,alignment=TextAnchor.MiddleCenter,normal={textColor=HudSkin.Muted}};action=new GUIStyle(HudSkin.Button()){alignment=TextAnchor.MiddleCenter,fontStyle=FontStyle.Bold};active=new GUIStyle(HudSkin.Button(true)){alignment=TextAnchor.MiddleCenter,fontStyle=FontStyle.Bold};}
            title.fontSize=Mathf.RoundToInt(h*.066f);sub.fontSize=Mathf.Max(12,Mathf.RoundToInt(h*.029f));action.fontSize=Mathf.Max(14,Mathf.RoundToInt(h*.033f));
            float pw=Mathf.Min(w*.70f,h*1.30f),x=safe.center.x-pw*.5f,y=safe.y;
            HudSkin.DrawCard(new Rect(x,y+h*.055f,pw,h*.89f));
            GUI.Label(new Rect(x,y+h*.10f,pw,h*.098f),"AMIRI  /  SKY JOURNEY",title);
            GUI.Label(new Rect(x+pw*.1f,y+h*.205f,pw*.8f,h*.095f),"Cross the clouds. Discover the floating worlds.",sub);
            int saved=Mathf.Clamp(PlayerPrefs.GetInt("amiri.sky.stage",0),0,2);
            active.fontSize=action.fontSize;
            if(GUI.Button(new Rect(x+pw*.14f,y+h*.325f,pw*.72f,h*.15f),saved>0?"CONTINUE SKY JOURNEY  •  STAGE "+(saved+1):"START SKY JOURNEY",active)){Choose(true,false);return;}
            if(GUI.Button(new Rect(x+pw*.14f,y+h*.50f,pw*.72f,h*.115f),"RESTART JOURNEY",action)){Choose(true,true);return;}
            if(GUI.Button(new Rect(x+pw*.14f,y+h*.635f,pw*.72f,h*.115f),"FREE DRIVE  /  ORIGINAL ISLAND",action)){Choose(false,false);return;}
            if(GUI.Button(new Rect(x+pw*.14f,y+h*.77f,pw*.72f,h*.105f),"EXIT",action))Application.Quit();
        }
    }
}
