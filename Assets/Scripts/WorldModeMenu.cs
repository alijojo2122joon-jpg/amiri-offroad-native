using UnityEngine;
namespace AmiriOffroad.Native {
    // Sky Journey is the only playable world. The original island is preserved in earlier source revisions only.
    public sealed class WorldModeMenu : MonoBehaviour {
        Camera backdrop;GUIStyle title,sub,eyebrow;bool friends;EquipmentGaragePanel garage;
        int cachedStage=-1;string stageCaption,startCaption;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot(){NativeUpdateGate.CheckThenLaunch(Open);}
        public static void Open(){if(!FindAnyObjectByType<WorldModeMenu>())new GameObject("Amiri world selection").AddComponent<WorldModeMenu>();}
        void Start(){BMWVehiclePack.Ensure();var go=new GameObject("Menu backdrop");go.transform.SetParent(transform,false);backdrop=go.AddComponent<Camera>();backdrop.clearFlags=CameraClearFlags.SolidColor;backdrop.backgroundColor=new Color(.76f,.81f,.78f);backdrop.cullingMask=0;}
        void Choose(bool fresh){
            if(fresh){PlayerPrefs.SetInt("amiri.sky.stage",0);PlayerPrefs.Save();}
            enabled=false;if(backdrop)backdrop.enabled=false;Destroy(gameObject);
            new GameObject("Amiri Sky Journey").AddComponent<SkyAdventureGame>();
        }
        void OnDestroy(){if(garage!=null)garage.Dispose();}
        void OnGUI(){
            if(NativeUpdateGate.IsBlocked)return;
            if(garage!=null){if(garage.Draw()){garage.Dispose();garage=null;}return;}
            if(friends){SkyFriendsSession.Open().DrawRoom(()=>Choose(false),()=>friends=false);return;}
            Rect safe=DrivingUI.SafeRect();float w=safe.width,h=safe.height;
            if(title==null){
                title=new GUIStyle(GUI.skin.label){fontStyle=FontStyle.Bold,alignment=TextAnchor.MiddleCenter,normal={textColor=HudSkin.Text}};
                sub=new GUIStyle(GUI.skin.label){wordWrap=true,alignment=TextAnchor.MiddleCenter,normal={textColor=HudSkin.Muted}};
                eyebrow=new GUIStyle(GUI.skin.label){fontStyle=FontStyle.Bold,alignment=TextAnchor.MiddleCenter,normal={textColor=HudSkin.Pine}};
            }
            HudSkin.DrawBackdrop(new Rect(0,0,Screen.width,Screen.height));
            float pw=Mathf.Min(w*.82f,h*1.42f),x=safe.center.x-pw*.5f,y=safe.y;
            float inner=pw*.74f,left=x+(pw-inner)*.5f;
            HudSkin.DrawCard(new Rect(x,y+h*.025f,pw,h*.95f));
            // Brand, current journey progress, then a clear action hierarchy.
            HudSkin.TextLabel(new Rect(left,y+h*.047f,inner,h*.043f),"AMIRI OFFROAD",eyebrow,h*.028f);
            HudSkin.TextLabel(new Rect(left,y+h*.085f,inner,h*.084f),"SKY JOURNEY",title,h*.063f);
            int saved=Mathf.Clamp(PlayerPrefs.GetInt("amiri.sky.stage",0),0,SkyStageLayout.Count-1);
            if(cachedStage!=saved){cachedStage=saved;stageCaption="STAGE "+(saved+1)+" / "+SkyStageLayout.Count;startCaption=saved>0?"CONTINUE JOURNEY":"START JOURNEY";}
            HudSkin.TextLabel(new Rect(left,y+h*.170f,inner,h*.040f),stageCaption,sub,h*.028f);
            HudSkin.Meter(new Rect(left+inner*.17f,y+h*.217f,inner*.66f,Mathf.Max(2,h*.007f)),(saved+1f)/Mathf.Max(1,SkyStageLayout.Count),HudSkin.Gas);
            bool enabledBefore=GUI.enabled;GUI.enabled=enabledBefore&&!BMWVehiclePack.Busy;
            if(HudSkin.TextButton(new Rect(left,y+h*.247f,inner,h*.080f),BMWVehiclePack.Available?(BMWVehiclePack.Selected?"BMW M3 GTR  /  CHANGE TO CRUISER":"CRUISER  /  CHANGE TO BMW"):"IMPORT BMW",false,h*.031f)){
                if(BMWVehiclePack.Available)BMWVehiclePack.Select(!BMWVehiclePack.Selected);else BMWVehiclePack.BeginImport();
            }
            GUI.enabled=enabledBefore;
            HudSkin.TextLabel(new Rect(x+pw*.065f,y+h*.331f,pw*.87f,h*.046f),BMWVehiclePack.Available?BMWVehiclePack.Attribution:"Choose your vehicle • BMW is imported locally",sub,h*.023f,7);
            if(HudSkin.TextButton(new Rect(left,y+h*.393f,inner,h*.145f),startCaption,true,h*.042f)){Choose(false);return;}
            if(HudSkin.TextButton(new Rect(left,y+h*.552f,inner,h*.087f),"ONLINE  /  PLAY WITH FRIENDS",false,h*.030f)){friends=true;return;}
            if(HudSkin.TextButton(new Rect(left,y+h*.650f,inner,h*.081f),"GARAGE",false,h*.030f)){garage=new EquipmentGaragePanel();return;}
            if(HudSkin.TextButton(new Rect(left,y+h*.744f,inner,h*.077f),"RESTART JOURNEY",false,h*.027f)){Choose(true);return;}
            if(HudSkin.TextButton(new Rect(left+inner*.28f,y+h*.833f,inner*.44f,h*.068f),"EXIT",false,h*.026f))Application.Quit();
            if(!string.IsNullOrEmpty(BMWVehiclePack.Status))HudSkin.TextLabel(new Rect(x+pw*.065f,y+h*.907f,pw*.87f,h*.045f),BMWVehiclePack.Status,sub,h*.021f,7);
        }
    }
}
