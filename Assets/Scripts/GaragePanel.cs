using UnityEngine;
namespace AmiriOffroad.Native {
    // Original game garage: free pre-release upgrades and tire adjustment, persistent between sessions.
    public sealed class GaragePanel:MonoBehaviour {
        VehicleMotor motor;int tab;GUIStyle heading,small,button;public bool IsOpen{get;private set;}
        public void Init(VehicleMotor m){motor=m;}
        public void Open(){if(motor)IsOpen=true;} public void Close(){IsOpen=false;}
        void Style(float h){if(heading==null){heading=new GUIStyle(GUI.skin.label){fontStyle=FontStyle.Bold,normal={textColor=HudSkin.Text}};small=new GUIStyle(GUI.skin.label){normal={textColor=HudSkin.Muted}};button=new GUIStyle(HudSkin.Button()){fontStyle=FontStyle.Bold};}heading.fontSize=Mathf.RoundToInt(h*.043f);small.fontSize=Mathf.RoundToInt(h*.026f);button.fontSize=Mathf.RoundToInt(h*.027f);}
        void Panel(Rect r,Color c){var old=GUI.color;GUI.color=c;GUI.DrawTexture(r,Texture2D.whiteTexture);GUI.color=old;}
        public void Draw(int coins){
            if(!IsOpen||!motor||motor.Tuning==null)return;float w=Screen.width,h=Screen.height;Style(h);var t=motor.Tuning;
            var safe=DrivingUI.SafeRect();float pw=safe.width*.42f,x=safe.xMax-pw-safe.height*.02f,hh=safe.height*.90f,y=safe.y+safe.height*.05f;HudSkin.DrawCard(new Rect(x,y,pw,hh));
            OriginalLabels.Draw(new Rect(x+14,y+8,pw*.55f,h*.07f),0,"GARAGE");GUI.Label(new Rect(x+pw*.62f,y+10,pw*.37f,h*.05f),"LC100",heading);
            GUI.Label(new Rect(x+14,y+h*.08f,pw-28,h*.05f),$"{coins} COINS   |   TEST: FREE",small);
            string[] tabs={"UPGRADES","PAINT","TIRE PRESSURE"};
            for(int i=0;i<tabs.Length;i++){var old=GUI.color;GUI.color=Color.white;button.normal.background=HudSkin.Button(tab==i).normal.background;button.active.background=HudSkin.Button(tab==i).active.background;if(OriginalLabels.Button(new Rect(x+10+i*(pw-20)/3,y+h*.15f,(pw-20)/3-3,h*.065f),i+1,tabs[i],button))tab=i;GUI.color=old;}
            button.normal.background=HudSkin.Button().normal.background;button.active.background=HudSkin.Button().active.background;float top=y+h*.25f,row=h*.118f;
            if(tab==0){string[] names={"ENGINE","SUSPENSION","TIRES","BRAKES"};for(int i=0;i<4;i++){float yy=top+i*row;OriginalLabels.Draw(new Rect(x+14,yy,pw*.40f,h*.055f),i+4,names[i]);GUI.Label(new Rect(x+14,yy+h*.038f,pw*.44f,h*.05f),$"LEVEL {t.Level(i)}/3",small);float bx=x+pw*.57f;GUI.enabled=t.Level(i)<3;if(OriginalLabels.Button(new Rect(bx,yy,pw*.38f,h*.075f),t.Level(i)<3?12:13,t.Level(i)<3?"FREE":"MAX",button)){t.Upgrade(i);motor.ApplyTuning();}GUI.enabled=true;}}
            else if(tab==1){OriginalLabels.Draw(new Rect(x+14,top,pw*.6f,h*.05f),9,"BODY COLOR");DrawColors(CarTuning.Paints,t.Paint,x+14,top+h*.055f,pw-28,h*.07f,i=>{t.SetPaint(i);motor.ApplyTuning();});float yy=top+h*.30f;OriginalLabels.Draw(new Rect(x+14,yy,pw*.6f,h*.05f),10,"RIM COLOR");DrawColors(CarTuning.Rims,t.Rim,x+14,yy+h*.055f,pw-28,h*.07f,i=>{t.SetRim(i);motor.ApplyTuning();});}
            else {OriginalLabels.Draw(new Rect(x+14,top,pw*.58f,h*.07f),8,"TYRE PRESSURE");GUI.Label(new Rect(x+pw*.68f,top,pw*.29f,h*.07f),$"{Mathf.RoundToInt(t.Pressure*100)}%",heading);float p=GUI.HorizontalSlider(new Rect(x+14,top+h*.11f,pw-28,h*.08f),t.Pressure,.55f,1f);if(Mathf.Abs(Mathf.Round(p*20)/20-t.Pressure)>.001f){t.SetPressure(p);motor.ApplyTuning();}GUI.Label(new Rect(x+14,top+h*.19f,pw-28,h*.06f),"Lower pressure improves loose-surface grip.",small);}
            if(OriginalLabels.Button(new Rect(x+14,y+hh-h*.105f,pw-28,h*.08f),11,"BACK TO DRIVE",button))Close();
        }
        static void DrawColors(string[] colors,int picked,float x,float y,float width,float height,System.Action<int> set){
            const int columns=6;float cell=width/columns;for(int i=0;i<colors.Length;i++){var old=GUI.color;ColorUtility.TryParseHtmlString(colors[i],out var c);GUI.color=Color.white;Rect r=new(x+(i%columns)*cell,y+(i/columns)*height,cell-5,height-5);if(GUI.Button(r,"",HudSkin.Button(i==picked)))set(i);float inset=Mathf.Max(4,r.height*.14f);HudSkin.Fill(new Rect(r.x+inset,r.y+inset,r.width-2*inset,r.height-2*inset),c);if(i==picked)HudSkin.Fill(new Rect(r.x+inset,r.yMax-inset-3,r.width-2*inset,3),new Color(.42f,.90f,.75f));GUI.color=old;}
        }
    }
}

