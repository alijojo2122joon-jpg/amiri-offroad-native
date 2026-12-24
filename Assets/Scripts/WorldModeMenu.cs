using UnityEngine;
namespace AmiriOffroad.Native {
    // Sky Journey is the only playable world. The original island is preserved in earlier source revisions only.
    public sealed class WorldModeMenu : MonoBehaviour {
        Camera backdrop;GUIStyle title,sub,action,active;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot(){NativeUpdateGate.CheckThenLaunch(Open);}
        public static void Open(){if(!FindAnyObjectByType<WorldModeMenu>())new GameObject("Amiri world selection").AddComponent<WorldModeMenu>();}
        void Start(){var go=new GameObject("Menu backdrop");go.transform.SetParent(transform,false);backdrop=go.AddComponent<Camera>();backdrop.clearFlags=CameraClearFlags.SolidColor;backdrop.backgroundColor=new Color(.76f,.81f,.78f);backdrop.cullingMask=0;}
        void Choose(bool fresh){
            if(fresh){PlayerPrefs.SetInt("amiri.sky.stage",0);PlayerPrefs.Save();}
            enabled=false;if(backdrop)backdrop.enabled=false;Destroy(gameObject);
            new GameObject("Amiri Sky Journey").AddComponent<SkyAdventureGame>();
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
            if(GUI.Button(new Rect(x+pw*.14f,y+h*.33f,pw*.72f,h*.17f),saved>0?"CONTINUE SKY JOURNEY  •  STAGE "+(saved+1):"START SKY JOURNEY",active)){Choose(false);return;}
            if(GUI.Button(new Rect(x+pw*.14f,y+h*.53f,pw*.72f,h*.125f),"RESTART JOURNEY",action)){Choose(true);return;}
            if(GUI.Button(new Rect(x+pw*.14f,y+h*.69f,pw*.72f,h*.125f),"EXIT",action))Application.Quit();
        }
    }
}
