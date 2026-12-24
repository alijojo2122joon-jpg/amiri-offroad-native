using System;
using System.Collections.Generic;
using UnityEngine;
namespace AmiriOffroad.Native {
    // Original icon artwork and properly shaped Dari text; no system-font RTL assumption.
    public sealed class DrivingUI {
        readonly Texture2D icons=Resources.Load<Texture2D>("HUD/DrivingIcons");
        readonly Texture2D labels=Resources.Load<Texture2D>("HUD/DrivingLabels");
        const string Prefix="amiri.native.settings.";
        public float Volume=Mathf.Clamp01(PlayerPrefs.GetFloat(Prefix+"volume",1));
        public float Sensitivity=Mathf.Clamp(PlayerPrefs.GetFloat(Prefix+"steering",1),.6f,1.6f);
        public bool Sound=PlayerPrefs.GetInt(Prefix+"sound",1)!=0,Fps=PlayerPrefs.GetInt(Prefix+"fps",1)!=0,Mph=PlayerPrefs.GetInt(Prefix+"mph",0)!=0;
        public int Weather=Mathf.Clamp(PlayerPrefs.GetInt(Prefix+"weather",0),0,5),Hour=Mathf.Clamp(PlayerPrefs.GetInt(Prefix+"hour",0),0,5);
        public int Quality=Mathf.Clamp(PlayerPrefs.GetInt(Prefix+"quality",-1),-1,2);
        public enum Panel {Drive,Pause,Settings,Layout,Environment,MainMenu,Help}
        public Panel Page;Panel settingsBack=Panel.Pause;
        readonly Dictionary<string,Vector2> centers=new();
        readonly Dictionary<string,Rect> rectangles=new();
        string moving;int finger=-1;Vector2 delta;
        public bool IsBlocking=>Page!=Panel.Drive;
        public bool IsControlPoint(Vector2 p){foreach(var a in rectangles.Values)if(a.Contains(p))return true;return false;}
        public void OpenSettings(Panel from){settingsBack=from;Page=Panel.Settings;}
        public void Save(){
            PlayerPrefs.SetFloat(Prefix+"volume",Volume);PlayerPrefs.SetFloat(Prefix+"steering",Sensitivity);
            PlayerPrefs.SetInt(Prefix+"sound",Sound?1:0);PlayerPrefs.SetInt(Prefix+"fps",Fps?1:0);PlayerPrefs.SetInt(Prefix+"mph",Mph?1:0);PlayerPrefs.SetInt(Prefix+"quality",Quality);PlayerPrefs.SetInt(Prefix+"weather",Weather);PlayerPrefs.SetInt(Prefix+"hour",Hour);
            foreach(var p in centers){PlayerPrefs.SetFloat(Prefix+"layout."+p.Key+".x",p.Value.x);PlayerPrefs.SetFloat(Prefix+"layout."+p.Key+".y",p.Value.y);}PlayerPrefs.Save();
        }
        public Rect Control(string id,Rect def){
            if(!centers.TryGetValue(id,out var p)){
                p=new Vector2(PlayerPrefs.GetFloat(Prefix+"layout."+id+".x",def.center.x/Screen.width),PlayerPrefs.GetFloat(Prefix+"layout."+id+".y",def.center.y/Screen.height));centers[id]=p;
            }
            def.center=new Vector2(Mathf.Clamp(p.x*Screen.width,def.width/2,Screen.width-def.width/2),Mathf.Clamp(p.y*Screen.height,def.height/2,Screen.height-def.height/2));
            rectangles[id]=def;return def;
        }
        public void ResetLayout(){foreach(string k in rectangles.Keys){PlayerPrefs.DeleteKey(Prefix+"layout."+k+".x");PlayerPrefs.DeleteKey(Prefix+"layout."+k+".y");}centers.Clear();PlayerPrefs.Save();}
        public void Label(Rect r,int i,string fallback){
            if(labels){int col=i%5,row=i/5;GUI.DrawTextureWithTexCoords(r,labels,new Rect(col/5f,1-(row+1)/9f,.2f,1/9f),true);}
            else GUI.Label(r,fallback);
        }
        public bool Button(Rect r,int i,string fallback,GUIStyle style=null){
            bool hit=GUI.Button(r,labels?"":fallback,style??GUI.skin.button);if(labels)Label(new Rect(r.x+6,r.y+2,r.width-12,r.height-4),i,fallback);return hit;
        }
        public bool Icon(Rect r,int i,string fallback,bool active=false){
            var old=GUI.color;if(active)GUI.color=new Color(.62f,1,.70f);
            bool hit=GUI.Button(r,icons?"":fallback);if(icons){Rect inner=new(r.x+r.width*.12f,r.y+r.height*.12f,r.width*.76f,r.height*.76f);GUI.DrawTextureWithTexCoords(inner,icons,new Rect((i%4)/4f,1-(i/4+1)/3f,.25f,1/3f),true);}GUI.color=old;return hit;
        }
        public void PauseMenu(Action resume,Action save,Action map,Action garage,Action quit,Action menu){
            float w=Screen.width,h=Screen.height;GUI.Box(new Rect(0,0,w,h),"");Label(new Rect(w*.35f,h*.02f,w*.3f,h*.10f),0,"Pause");
            float x=w*.18f,bw=w*.31f,bh=h*.15f,gap=w*.02f;
            if(Button(new Rect(x,h*.16f,bw,bh),1,"Resume"))resume();
            if(Button(new Rect(x+bw+gap,h*.16f,bw,bh),2,"Save"))save();
            if(Button(new Rect(x,h*.34f,bw,bh),3,"Map"))map();
            if(Button(new Rect(x+bw+gap,h*.34f,bw,bh),4,"Garage"))garage();
            if(Button(new Rect(x,h*.52f,bw,bh),5,"Settings"))OpenSettings(Panel.Pause);
            if(Button(new Rect(x+bw+gap,h*.52f,bw,bh),6,"Move controls"))Page=Panel.Layout;
            if(Button(new Rect(x,h*.74f,bw,bh),41,"Main menu"))menu();
            if(Button(new Rect(x+bw+gap,h*.74f,bw,bh),7,"Quit"))quit();
        }
        public void SettingsMenu(Action<int> quality,Action apply){
            float w=Screen.width,h=Screen.height,x=w*.15f,r=w*.57f,lw=w*.30f,bh=h*.105f,y=h*.11f;
            GUI.Box(new Rect(0,0,w,h),"");Label(new Rect(w*.37f,0,w*.26f,h*.10f),5,"Settings");
            Label(new Rect(x,y,lw,bh),8,"Sound");if(Button(new Rect(r,y,w*.26f,bh),Sound?14:15,Sound?"On":"Off")){Sound=!Sound;apply();}y+=bh;
            Label(new Rect(x,y,lw,bh),9,"Volume");Volume=GUI.HorizontalSlider(new Rect(r,y+bh*.42f,w*.22f,bh*.23f),Volume,0,1);GUI.Label(new Rect(w*.81f,y,w*.12f,bh),Mathf.RoundToInt(Volume*100)+"%");y+=bh;
            Label(new Rect(x,y,lw,bh),10,"Steering sensitivity");Sensitivity=GUI.HorizontalSlider(new Rect(r,y+bh*.42f,w*.22f,bh*.23f),Sensitivity,.6f,1.6f);GUI.Label(new Rect(w*.81f,y,w*.12f,bh),Sensitivity.ToString("0.0"));y+=bh;
            Label(new Rect(x,y,lw,bh),11,"Graphics quality");
            if(Button(new Rect(r,y,w*.26f,bh),Quality<0?19:16+Quality,Quality<0?"Auto":Quality==0?"Low":Quality==1?"Medium":"High")){Quality=Quality>=2?-1:Quality+1;quality(Quality);}y+=bh;
            Label(new Rect(x,y,lw,bh),12,"Speed units");if(GUI.Button(new Rect(r,y,w*.26f,bh),Mph?"mph":"km/h"))Mph=!Mph;y+=bh;
            Label(new Rect(x,y,lw,bh),13,"FPS");if(Button(new Rect(r,y,w*.26f,bh),Fps?14:15,Fps?"On":"Off"))Fps=!Fps;y+=bh;
            if(Button(new Rect(x,y,w*.33f,bh),6,"Move controls"))Page=Panel.Layout;
            if(Button(new Rect(w*.41f,h*.89f,w*.20f,h*.09f),28,"Weather & time"))Page=Panel.Environment;
            if(Button(new Rect(r,y,w*.26f,bh),20,"Save & close")){Save();apply();Page=settingsBack;}
        }
        public void MainMenu(int coins,Action play,Action garage,Action quit){
            float w=Screen.width,h=Screen.height;GUI.color=new Color(.10f,.15f,.18f,.91f);GUI.DrawTexture(new Rect(w*.66f,0,w*.34f,h),Texture2D.whiteTexture);GUI.color=Color.white;
            Label(new Rect(w*.69f,h*.055f,w*.28f,h*.13f),42,"Amiri Offroad");
            GUIStyle title=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter,fontSize=Mathf.RoundToInt(h*.03f)};GUI.Label(new Rect(w*.69f,h*.185f,w*.28f,h*.055f),"AMIRI OFFROAD   •   "+coins,title);
            float x=w*.69f,bw=w*.28f,bh=h*.105f;
            if(Button(new Rect(x,h*.27f,bw,bh),27,"Free island"))play();
            if(Button(new Rect(x,h*.40f,bw,bh),4,"Garage"))garage();
            if(Button(new Rect(x,h*.53f,bw,bh),5,"Settings"))OpenSettings(Panel.MainMenu);
            if(Button(new Rect(x,h*.66f,bw,bh),43,"Help"))Page=Panel.Help;
            if(Button(new Rect(x,h*.79f,bw,bh),7,"Quit"))quit();
        }
        public void HelpMenu(){
            float w=Screen.width,h=Screen.height;GUI.Box(new Rect(w*.15f,h*.12f,w*.7f,h*.76f),"");
            Label(new Rect(w*.30f,h*.16f,w*.40f,h*.12f),43,"Help");
            GUIStyle st=new GUIStyle(GUI.skin.label){fontSize=Mathf.RoundToInt(h*.032f),wordWrap=true,alignment=TextAnchor.MiddleCenter};
            GUI.Label(new Rect(w*.22f,h*.28f,w*.56f,h*.32f),"Steer with the wheel. Hold the pedals to accelerate or brake. Select P/R/N/D on the transmission. Swipe the centre view to rotate the camera, pinch to zoom. Tap the minimap to discover places.",st);
            if(Button(new Rect(w*.37f,h*.67f,w*.26f,h*.13f),21,"Back"))Page=Panel.MainMenu;
        }
        public void EnvironmentMenu(Action apply){
            float w=Screen.width,h=Screen.height;GUI.Box(new Rect(0,0,w,h),"");
            Label(new Rect(w*.30f,h*.025f,w*.40f,h*.12f),28,"Weather and time");
            Label(new Rect(w*.13f,h*.19f,w*.34f,h*.16f),29,"Weather");
            string[] wx={"Auto","Clear","Rain","Snow","Fog","Sand"};if(Button(new Rect(w*.54f,h*.19f,w*.32f,h*.16f),Weather==0?19:29+Weather,wx[Weather])){Weather=(Weather+1)%6;apply();}
            Label(new Rect(w*.13f,h*.41f,w*.34f,h*.16f),35,"Time");
            string[] time={"Auto","Sunrise","Day","Sunset","Dusk","Midnight"};if(Button(new Rect(w*.54f,h*.41f,w*.32f,h*.16f),Hour==0?19:35+Hour,time[Hour])){Hour=(Hour+1)%6;apply();}
            if(Button(new Rect(w*.33f,h*.73f,w*.34f,h*.13f),20,"Save & close")){Save();Page=Panel.Settings;}
        }
        void Drag(int id,Vector2 p,bool start,bool end){
            if(end){if(id==finger){finger=-1;moving=null;}return;}
            if(start&&finger==-1)foreach(var a in rectangles){if(!a.Value.Contains(p))continue;finger=id;moving=a.Key;delta=a.Value.center-p;break;}
            if(id==finger&&moving!=null){var q=p+delta;centers[moving]=new Vector2(Mathf.Clamp01(q.x/Screen.width),Mathf.Clamp01(q.y/Screen.height));}
        }
        public void LayoutInput(){
#if ENABLE_LEGACY_INPUT_MANAGER
            for(int i=0;i<Input.touchCount;i++){var t=Input.GetTouch(i);Drag(t.fingerId,new Vector2(t.position.x,Screen.height-t.position.y),t.phase==TouchPhase.Began,t.phase==TouchPhase.Ended||t.phase==TouchPhase.Canceled);}
            if(Input.touchCount==0&&(Input.GetMouseButtonDown(0)||Input.GetMouseButton(0)||Input.GetMouseButtonUp(0)))Drag(-2,new Vector2(Input.mousePosition.x,Screen.height-Input.mousePosition.y),Input.GetMouseButtonDown(0),Input.GetMouseButtonUp(0));
#endif
        }
        public void LayoutMenu(){
            float w=Screen.width,h=Screen.height;Label(new Rect(w*.30f,h*.02f,w*.40f,h*.10f),23,"Drag controls to position");
            foreach(var p in rectangles)GUI.Box(p.Value,p.Key); // edit mode only; no driving while dragging
            if(Button(new Rect(w*.25f,h*.81f,w*.22f,h*.12f),22,"Reset layout"))ResetLayout();
            if(Button(new Rect(w*.53f,h*.81f,w*.22f,h*.12f),20,"Save & close")){Save();Page=Panel.Settings;moving=null;finger=-1;}
        }
    }
}
