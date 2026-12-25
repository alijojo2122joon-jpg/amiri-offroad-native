using System;
using System.Collections.Generic;
using UnityEngine;
namespace AmiriOffroad.Native {
    // Original icon artwork and properly shaped Dari text; no system-font RTL assumption.
    public sealed class DrivingUI {
        readonly Texture2D icons=Resources.Load<Texture2D>("HUD/DrivingIcons");
        // English-only controls; the old Dari raster atlas is never loaded.
        readonly Texture2D labels=null;
        const string Prefix="amiri.native.settings.";
        public float Volume=Mathf.Clamp01(PlayerPrefs.GetFloat(Prefix+"volume",1));
        public float Sensitivity=Mathf.Clamp(PlayerPrefs.GetFloat(Prefix+"steering",1),.6f,1.6f);
        public float GasScale=Mathf.Clamp(PlayerPrefs.GetFloat(Prefix+"gasScale",1),.85f,1.4f),BrakeScale=Mathf.Clamp(PlayerPrefs.GetFloat(Prefix+"brakeScale",1),.85f,1.4f);
        public bool Sound=PlayerPrefs.GetInt(Prefix+"sound",1)!=0,Fps=PlayerPrefs.GetInt(Prefix+"fps",1)!=0,Mph=PlayerPrefs.GetInt(Prefix+"mph",0)!=0;
        public int Weather=Mathf.Clamp(PlayerPrefs.GetInt(Prefix+"weather",0),0,5),Hour=Mathf.Clamp(PlayerPrefs.GetInt(Prefix+"hour",0),0,5);
        public bool WeatherLocked{get;set;}
        public int Quality=Mathf.Clamp(PlayerPrefs.GetInt(Prefix+"quality",-1),-1,2);
        public int FrameCap=PlayerPrefs.GetInt(Prefix+"fpscap",60)==30?30:60;
        public enum Panel {Drive,Pause,Settings,Layout,Environment,MainMenu,Help}
        public Panel Page;Panel settingsBack=Panel.Pause;
        readonly Dictionary<string,Vector2> centers=new();
        readonly Dictionary<string,Rect> rectangles=new();
        readonly HashSet<string> customCenters=new();
        bool packControls;
        public int LayoutRevision{get;private set;}
        public void BeginControls(){rectangles.Clear();packControls=true;}
        public void EndControls(){if(PlayerPrefs.GetInt(Prefix+"pedal-layout-v2",0)==0){PlayerPrefs.SetInt(Prefix+"pedal-layout-v2",1);PlayerPrefs.Save();}}
        string moving;int finger=-1;Vector2 delta;
        public bool IsBlocking=>Page!=Panel.Drive;
        public bool IsControlPoint(Vector2 p){foreach(var a in rectangles.Values)if(a.Contains(p))return true;return false;}
        public void OpenSettings(Panel from){settingsBack=from;Page=Panel.Settings;}
        public void Save(){
            PlayerPrefs.SetFloat(Prefix+"volume",Volume);PlayerPrefs.SetFloat(Prefix+"steering",Sensitivity);PlayerPrefs.SetFloat(Prefix+"gasScale",GasScale);PlayerPrefs.SetFloat(Prefix+"brakeScale",BrakeScale);
            PlayerPrefs.SetInt(Prefix+"sound",Sound?1:0);PlayerPrefs.SetInt(Prefix+"fps",Fps?1:0);PlayerPrefs.SetInt(Prefix+"mph",Mph?1:0);PlayerPrefs.SetInt(Prefix+"quality",Quality);PlayerPrefs.SetInt(Prefix+"fpscap",FrameCap);if(!WeatherLocked){PlayerPrefs.SetInt(Prefix+"weather",Weather);PlayerPrefs.SetInt(Prefix+"hour",Hour);}
            foreach(var p in centers){if(!customCenters.Contains(p.Key))continue;PlayerPrefs.SetFloat(Prefix+"layout."+p.Key+".x",p.Value.x);PlayerPrefs.SetFloat(Prefix+"layout."+p.Key+".y",p.Value.y);}PlayerPrefs.Save();
        }
        static Vector2 Normalized(Vector2 p)=>new Vector2(p.x/Mathf.Max(1,Screen.width),p.y/Mathf.Max(1,Screen.height));
        static Rect At(Rect r,Vector2 p,Rect safe){
            r.width=Mathf.Min(r.width,safe.width);r.height=Mathf.Min(r.height,safe.height);
            r.center=new Vector2(Mathf.Clamp(p.x,safe.xMin+r.width/2,safe.xMax-r.width/2),Mathf.Clamp(p.y,safe.yMin+r.height/2,safe.yMax-r.height/2));return r;
        }
        bool Fits(Rect r,float gap){
            foreach(var placed in rectangles.Values){Rect padded=new Rect(placed.x-gap,placed.y-gap,placed.width+2*gap,placed.height+2*gap);if(r.Overlaps(padded))return false;}return true;
        }
        Rect FindFree(Rect wanted,Rect safe){
            float gap=safe.height*.007f;if(Fits(wanted,gap))return wanted;
            Vector2 origin=wanted.center;
            for(int attempt=0;attempt<8;attempt++){
                var xs=new List<float>{origin.x,safe.xMin+wanted.width/2,safe.xMax-wanted.width/2};
                var ys=new List<float>{origin.y,safe.yMin+wanted.height/2,safe.yMax-wanted.height/2};
                foreach(var placed in rectangles.Values){
                    xs.Add(placed.xMin-wanted.width/2-gap-.1f);xs.Add(placed.xMax+wanted.width/2+gap+.1f);
                    ys.Add(placed.yMin-wanted.height/2-gap-.1f);ys.Add(placed.yMax+wanted.height/2+gap+.1f);
                }
                Rect best=wanted;float distance=float.PositiveInfinity;
                foreach(float x in xs)foreach(float y in ys){
                    Rect candidate=At(wanted,new Vector2(x,y),safe);
                    if(!Fits(candidate,gap))continue;float d=(candidate.center-origin).sqrMagnitude;
                    if(d<distance){distance=d;best=candidate;}
                }
                if(!float.IsPositiveInfinity(distance))return best;
                wanted.width*=.85f;wanted.height*=.85f;
            }
            return At(wanted,origin,safe);
        }
        public Rect Control(string id,Rect def,Rect? oldDefault=null){
            if(!centers.TryGetValue(id,out Vector2 p)){
                Vector2 fallback=Normalized(def.center);
                string key=Prefix+"layout."+id;
                bool saved=PlayerPrefs.HasKey(key+".x")&&PlayerPrefs.HasKey(key+".y");
                p=saved?new Vector2(PlayerPrefs.GetFloat(key+".x"),PlayerPrefs.GetFloat(key+".y")):fallback;
                if(saved&&oldDefault.HasValue&&PlayerPrefs.GetInt(Prefix+"pedal-layout-v2",0)==0&&(p-Normalized(oldDefault.Value.center)).sqrMagnitude<.0001f){
                    PlayerPrefs.DeleteKey(key+".x");PlayerPrefs.DeleteKey(key+".y");saved=false;p=fallback;
                }
                if(saved){customCenters.Add(id);centers[id]=p;}
            }
            Rect safe=SafeRect();def=At(def,new Vector2(p.x*Screen.width,p.y*Screen.height),safe);
            if(packControls)def=FindFree(def,safe);
            rectangles[id]=def;return def;
        }
        public void ResetLayout(){foreach(string k in rectangles.Keys){PlayerPrefs.DeleteKey(Prefix+"layout."+k+".x");PlayerPrefs.DeleteKey(Prefix+"layout."+k+".y");}centers.Clear();customCenters.Clear();LayoutRevision++;PlayerPrefs.Save();}
        void ResetControls(){GasScale=BrakeScale=1;ResetLayout();Save();}
        void PedalSlider(Rect r,float row,ref float scale){
            scale=GUI.HorizontalSlider(new Rect(r.x,r.y+row*.42f,r.width,Mathf.Max(8,row*.20f)),scale,.85f,1.4f);
            GUI.Label(new Rect(r.x,r.y,r.width,row*.32f),Mathf.RoundToInt(scale*100)+"%",menuSub);
        }
        GUIStyle labelFallback;
        public void Label(Rect r,int i,string fallback){
            if(labels){Color old=GUI.color;GUI.color=HudSkin.Text;AtlasLabelBounds.Draw(labels,r,i,true);GUI.color=old;}
            else{if(labelFallback==null)labelFallback=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter,normal={textColor=HudSkin.Text}};labelFallback.fontSize=Mathf.Max(12,Mathf.RoundToInt(r.height*.32f));GUI.Label(r,fallback,labelFallback);}
        }
        public bool Button(Rect r,int i,string fallback,GUIStyle style=null){
            var skin=style??HudSkin.Button();skin.fontSize=Mathf.Max(12,Mathf.RoundToInt(r.height*.32f));bool hit=GUI.Button(r,labels?"":fallback,skin);if(labels)Label(new Rect(r.x+r.width*.11f,r.y+r.height*.12f,r.width*.78f,r.height*.76f),i,fallback);return hit;
        }
        public bool Icon(Rect r,int i,string fallback,bool active=false){
            var skin=HudSkin.IconButton(active);skin.fontSize=Mathf.Max(10,Mathf.RoundToInt(r.height*.22f));bool hit=GUI.Button(r,icons?"":fallback,skin);
            if(icons){var old=GUI.color;GUI.color=HudSkin.Text;Rect inner=new Rect(r.x+r.width*.20f,r.y+r.height*.20f,r.width*.60f,r.height*.60f);GUI.DrawTextureWithTexCoords(inner,icons,new Rect((i%4)/4f,1-(i/4+1)/3f,.25f,1/3f),true);GUI.color=old;}return hit;
        }
        public void PauseMenu(Action resume,Action save,Action map,Action garage,Action quit,Action menu){
            float w=Screen.width,h=Screen.height;Fill(new Rect(0,0,w,h),new Color(.018f,.035f,.043f,.77f));HudSkin.DrawCard(new Rect(w*.14f,h*.02f,w*.72f,h*.95f));Label(new Rect(w*.35f,h*.035f,w*.3f,h*.105f),0,"Pause");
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
        public void SettingsMenu(Action<int> quality,Action apply,Action garage=null){
            Rect safe=SafeRect();float w=safe.width,h=safe.height,m=h*.032f;MenuStyles(h);
            Fill(new Rect(0,0,Screen.width,Screen.height),new Color(.86f,.86f,.82f,.98f));
            Label(new Rect(safe.center.x-w*.16f,safe.y+h*.015f,w*.32f,h*.095f),5,"Settings");
            float gap=h*.035f,pw=(w-3*m-gap)*.5f,left=safe.x+m,right=left+pw+gap;
            float top=safe.y+h*.16f,row=h*.110f;
            HudSkin.DrawCard(new Rect(left,top,pw,h*.68f));HudSkin.DrawCard(new Rect(right,top,pw,h*.68f));
            float lw=pw*.48f,cw=pw*.44f;
            Rect L(int i)=>new Rect(left+m*.6f,top+i*row,lw,row*.86f);
            Rect LC(int i)=>new Rect(left+pw-cw-m*.6f,top+i*row,cw,row*.86f);
            Rect R(int i)=>new Rect(right+m*.6f,top+i*row,lw,row*.86f);
            Rect RC(int i)=>new Rect(right+pw-cw-m*.6f,top+i*row,cw,row*.86f);
            Label(L(0),8,"Sound");if(Button(LC(0),Sound?14:15,Sound?"On":"Off")){Sound=!Sound;apply();}
            Label(L(1),9,"Volume");var vol=LC(1);Volume=GUI.HorizontalSlider(new Rect(vol.x,vol.y+row*.42f,vol.width,Mathf.Max(8,row*.20f)),Volume,0,1);GUI.Label(new Rect(vol.x,vol.y,vol.width,row*.32f),Mathf.RoundToInt(Volume*100)+"%",menuSub);
            Label(L(2),10,"Steering sensitivity");var steer=LC(2);Sensitivity=GUI.HorizontalSlider(new Rect(steer.x,steer.y+row*.42f,steer.width,Mathf.Max(8,row*.20f)),Sensitivity,.6f,1.6f);GUI.Label(new Rect(steer.x,steer.y,steer.width,row*.32f),Sensitivity.ToString("0.0"),menuSub);
            Label(L(3),12,"Speed units");if(GUI.Button(LC(3),Mph?"mph":"km/h",menuAction))Mph=!Mph;
            Label(L(4),0,"Gas pedal size");PedalSlider(LC(4),row,ref GasScale);
            if(Button(new Rect(left+m*.6f,top+5*row,pw-1.2f*m,row*.82f),6,"Move controls"))Page=Panel.Layout;
            Label(R(0),11,"Graphics quality");if(Button(RC(0),Quality<0?19:16+Quality,Quality<0?"Auto":Quality==0?"Low":Quality==1?"Medium":"High")){Quality=Quality>=2?-1:Quality+1;quality(Quality);}
            Label(R(1),13,"FPS display");if(Button(RC(1),Fps?14:15,Fps?"On":"Off"))Fps=!Fps;
            Label(R(2),44,"FPS limit");if(GUI.Button(RC(2),FrameCap+" FPS",menuAction)){FrameCap=FrameCap==60?30:60;apply();}
            if(WeatherLocked){if(GUI.Button(new Rect(right+m*.6f,top+3*row,pw-1.2f*m,row*.82f),"Time of day",menuAction))Page=Panel.Environment;}
            else if(Button(new Rect(right+m*.6f,top+3*row,pw-1.2f*m,row*.82f),28,"Weather & time"))Page=Panel.Environment;
            Label(R(4),0,"Brake pedal size");PedalSlider(RC(4),row,ref BrakeScale);
            if(Button(new Rect(right+m*.6f,top+5*row,pw-1.2f*m,row*.82f),22,"Reset controls"))ResetControls();
            if(garage!=null&&Button(new Rect(safe.x+w*.12f,safe.y+h*.865f,w*.34f,h*.105f),4,"Garage")){Save();apply();garage();}
            if(Button(garage!=null?new Rect(safe.x+w*.54f,safe.y+h*.865f,w*.34f,h*.105f):new Rect(safe.center.x-w*.19f,safe.y+h*.865f,w*.38f,h*.105f),20,"Save & close")){Save();apply();Page=settingsBack;}
        }
        // Use the device's safe region; reserve the left view for the live car preview.
        public static Rect SafeRect(){
            Rect r=Screen.safeArea;return new Rect(r.x,Screen.height-r.yMax,r.width,r.height);
        }
        static void Fill(Rect r,Color color){Color old=GUI.color;GUI.color=color;GUI.DrawTexture(r,Texture2D.whiteTexture);GUI.color=old;}
        GUIStyle menuAction,menuTitle,menuSub;
        void MenuStyles(float h){
            if(menuAction==null){menuAction=new GUIStyle(HudSkin.Button()){alignment=TextAnchor.MiddleCenter,wordWrap=false};menuTitle=new GUIStyle(GUI.skin.label){fontStyle=FontStyle.Bold,alignment=TextAnchor.MiddleCenter};menuSub=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter};}
            menuAction.fontSize=Mathf.Max(14,Mathf.RoundToInt(h*.027f));menuTitle.fontSize=Mathf.Max(18,Mathf.RoundToInt(h*.043f));menuSub.fontSize=Mathf.Max(12,Mathf.RoundToInt(h*.023f));
            menuTitle.normal.textColor=HudSkin.Text;menuSub.normal.textColor=HudSkin.Muted;
        }
        bool MenuAction(Rect r,int icon,string fallback,bool primary){
            Color old=GUI.color;GUI.color=new Color(1,1,1,.98f);var action=HudSkin.Button(primary);action.fontSize=menuAction.fontSize;
            bool hit=GUI.Button(r,labels?"":fallback,action);
            if(labels){Rect label=new Rect(r.x+r.width*.12f,r.y+r.height*.12f,r.width*.76f,r.height*.76f);Label(label,icon,fallback);}
            if(primary)Fill(new Rect(r.x+r.height*.13f,r.y+r.height*.27f,Mathf.Max(2,r.height*.025f),r.height*.46f),new Color(.58f,.87f,.73f));
            GUI.color=old;return hit;
        }
        public void MainMenu(int coins,Action play,Action garage,Action quit){
            Rect safe=SafeRect();float h=safe.height,w=safe.width;MenuStyles(h);
            float panelW=Mathf.Min(w*.49f,Mathf.Max(w*.36f,h*.61f));
            float x=safe.xMax-panelW,margin=h*.035f,bw=panelW-2*margin,bh=h*.115f;
            HudSkin.DrawCard(new Rect(x-margin*.35f,safe.y+h*.015f,Screen.width-x+margin*.35f,h*.97f));
            Fill(new Rect(x-margin*.35f,safe.y,Mathf.Max(2,h*.004f),h),HudSkin.Mint);
            GUI.Label(new Rect(x+margin,safe.y+h*.04f,bw,h*.085f),"AMIRI OFFROAD",menuTitle);
            GUI.Label(new Rect(x+margin,safe.y+h*.125f,bw,h*.045f),"ISLAND  •  $ "+coins,menuSub);
            float y=safe.y+h*.205f;
            if(MenuAction(new Rect(x+margin,y,bw,bh),27,"Drive",true))play();
            y+=h*.14f;
            if(MenuAction(new Rect(x+margin,y,bw,bh),4,"Garage",false))garage();
            y+=h*.14f;
            if(MenuAction(new Rect(x+margin,y,bw,bh),5,"Settings",false))OpenSettings(Panel.MainMenu);
            y+=h*.14f;
            if(MenuAction(new Rect(x+margin,y,bw,bh),43,"Help",false))Page=Panel.Help;
            y+=h*.14f;
            if(MenuAction(new Rect(x+margin,y,bw,bh),7,"Quit",false))quit();
        }
        public void HelpMenu(){
            float w=Screen.width,h=Screen.height;HudSkin.DrawCard(new Rect(w*.15f,h*.12f,w*.7f,h*.76f));
            Label(new Rect(w*.30f,h*.16f,w*.40f,h*.12f),43,"Help");
            GUIStyle st=new GUIStyle(GUI.skin.label){fontSize=Mathf.RoundToInt(h*.032f),wordWrap=true,alignment=TextAnchor.MiddleCenter,normal={textColor=HudSkin.Text}};
            GUI.Label(new Rect(w*.22f,h*.28f,w*.56f,h*.32f),"Steer with the wheel. Hold the pedals to accelerate or brake. Select P/R/N/D on the transmission. Swipe the centre view to rotate the camera, pinch to zoom. Tap the minimap to discover places.",st);
            if(Button(new Rect(w*.37f,h*.67f,w*.26f,h*.13f),21,"Back"))Page=Panel.MainMenu;
        }
        public void EnvironmentMenu(Action apply){
            float w=Screen.width,h=Screen.height;Fill(new Rect(0,0,w,h),new Color(.018f,.035f,.043f,.81f));HudSkin.DrawCard(new Rect(w*.09f,h*.025f,w*.82f,h*.92f));
            if(WeatherLocked){MenuStyles(h);GUI.Label(new Rect(w*.30f,h*.045f,w*.40f,h*.12f),"TIME OF DAY",menuTitle);}
            else{
                Label(new Rect(w*.30f,h*.045f,w*.40f,h*.12f),28,"Weather and time");
                Label(new Rect(w*.13f,h*.19f,w*.34f,h*.16f),29,"Weather");
                string[] wx={"Auto","Clear","Rain","Snow","Fog","Sand"};if(Button(new Rect(w*.54f,h*.19f,w*.32f,h*.16f),Weather==0?19:29+Weather,wx[Weather])){Weather=(Weather+1)%6;apply();}
            }
            Label(new Rect(w*.13f,h*.41f,w*.34f,h*.16f),35,"Time");
            string[] time={"Auto","Sunrise","Day","Sunset","Dusk","Midnight"};if(Button(new Rect(w*.54f,h*.41f,w*.32f,h*.16f),Hour==0?19:35+Hour,time[Hour])){Hour=(Hour+1)%6;apply();}
            if(Button(new Rect(w*.33f,h*.73f,w*.34f,h*.13f),20,"Save & close")){Save();Page=Panel.Settings;}
        }
        void Drag(int id,Vector2 p,bool start,bool end){
            if(end){if(id==finger){finger=-1;moving=null;}return;}
            if(start&&finger==-1)foreach(var a in rectangles){if(!a.Value.Contains(p))continue;finger=id;moving=a.Key;delta=a.Value.center-p;break;}
            if(id==finger&&moving!=null){var q=p+delta;customCenters.Add(moving);Vector2 next=new Vector2(Mathf.Clamp01(q.x/Screen.width),Mathf.Clamp01(q.y/Screen.height));if(!centers.TryGetValue(moving,out Vector2 before)||!before.Equals(next)){centers[moving]=next;LayoutRevision++;}}
        }
        public void LayoutInput(){
#if ENABLE_LEGACY_INPUT_MANAGER
            for(int i=0;i<Input.touchCount;i++){var t=Input.GetTouch(i);Drag(t.fingerId,new Vector2(t.position.x,Screen.height-t.position.y),t.phase==TouchPhase.Began,t.phase==TouchPhase.Ended||t.phase==TouchPhase.Canceled);}
            if(Input.touchCount==0&&(Input.GetMouseButtonDown(0)||Input.GetMouseButton(0)||Input.GetMouseButtonUp(0)))Drag(-2,new Vector2(Input.mousePosition.x,Screen.height-Input.mousePosition.y),Input.GetMouseButtonDown(0),Input.GetMouseButtonUp(0));
#endif
        }
        public void LayoutMenu(){
            float w=Screen.width,h=Screen.height;HudSkin.DrawCard(new Rect(w*.27f,h*.015f,w*.46f,h*.12f));Label(new Rect(w*.30f,h*.02f,w*.40f,h*.10f),23,"Drag controls to position");
            foreach(var p in rectangles)GUI.Box(p.Value,p.Key); // edit mode only; no driving while dragging
            if(Button(new Rect(w*.25f,h*.81f,w*.22f,h*.12f),22,"Reset layout"))ResetLayout();
            if(Button(new Rect(w*.53f,h*.81f,w*.22f,h*.12f),20,"Save & close")){Save();Page=Panel.Settings;moving=null;finger=-1;}
        }
    }
}
