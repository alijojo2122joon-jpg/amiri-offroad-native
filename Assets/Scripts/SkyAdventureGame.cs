using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
namespace AmiriOffroad.Native {
    // First playable campaign prototype. Each stage and connector is sampled
    // by the same native motor as free-drive, but missing surface means void.
    public sealed class SkyAdventureGame : MonoBehaviour {
        SkyAdventureWorld world;SkyCloudSea cloud;VehicleMotor motor;Camera cam;IslandEnvironment environment;
        DrivingUI ui;CameraGestures gestures;Texture2D wheelImage;GUIStyle title,text,centerText;
        int stage=-1,camMode,quality=1,steerFinger=-1,gasFinger=-1,brakeFinger=-1,fastWindows;
        bool paused,finished,settings;float wheelAngle,lastAngle,gas,brake,fps,frameAverage=1f/60f,qualityAt,noticeUntil;
        string notice="";
        Rect wheelRect,gasRect,brakeRect,gearRect,pauseRect,cameraRect,rescueRect,lightRect,engineRect,hornRect;
        const string ProgressKey="amiri.sky.stage";const float WheelLock=390f;
        GameObject Child(string name){var go=new GameObject(name);go.transform.SetParent(transform,false);return go;}
        void Start(){
            ui=new DrivingUI();ui.Weather=Mathf.Clamp(PlayerPrefs.GetInt("amiri.sky.weather",1),0,5);ui.Hour=Mathf.Clamp(PlayerPrefs.GetInt("amiri.sky.hour",2),0,5);ui.Page=DrivingUI.Panel.Drive;gestures=new CameraGestures();wheelImage=Resources.Load<Texture2D>("HUD/SteeringWheel");
            QualitySettings.vSyncCount=0;Application.targetFrameRate=ui.FrameCap;Time.fixedDeltaTime=1f/50;Screen.sleepTimeout=SleepTimeout.NeverSleep;
            var terrain=Resources.Load<Material>("Materials/Terrain");var road=Resources.Load<Material>("Materials/Road");var water=Resources.Load<Material>("Materials/Water");
            BMWVehiclePack.PickVehicle(out var model,out var low);
            if(!terrain||!road||!model){Debug.LogError("Sky journey resources unavailable");ReturnToMenu();return;}
            world=Child("Floating islands and streamed bridges").AddComponent<SkyAdventureWorld>();world.Init(terrain,road);
            stage=Mathf.Clamp(PlayerPrefs.GetInt(ProgressKey,0),0,world.StageCount-1);world.ResetStage(stage);
            var sun=Child("Sky journey sun").AddComponent<Light>();sun.type=LightType.Directional;sun.intensity=1.15f;sun.shadows=LightShadows.None;RenderSettings.sun=sun;
            RenderSettings.fog=true;RenderSettings.fogMode=FogMode.Linear;RenderSettings.fogColor=new Color(.65f,.70f,.72f);RenderSettings.fogStartDistance=14;RenderSettings.fogEndDistance=182;
            var sky=Resources.Load<Material>("Materials/Sky");if(sky)RenderSettings.skybox=sky;
            cam=Child("Sky journey camera").AddComponent<Camera>();cam.tag="MainCamera";cam.nearClipPlane=.15f;cam.farClipPlane=700;cam.fieldOfView=65;cam.clearFlags=sky?CameraClearFlags.Skybox:CameraClearFlags.SolidColor;cam.backgroundColor=RenderSettings.fogColor;cam.gameObject.AddComponent<AudioListener>();
            motor=Child(BMWVehiclePack.IsBMW(model)?"BMW imported sky campaign":"Cruiser sky campaign").AddComponent<VehicleMotor>();motor.Init(null,null,world.Spawn,model,low,world);
            Child("Reactive water wake and tire splashes").AddComponent<SkyVehicleWaterFX>().Init(motor,world);
            var shadowMat=Resources.Load<Material>("Materials/CarShadow");
            if(shadowMat){var obj=Child("Sky journey contact shadow");obj.AddComponent<MeshFilter>();obj.AddComponent<MeshRenderer>();obj.AddComponent<CarContactShadow>().Init(null,motor.transform,shadowMat);}
            cam.transform.position=motor.transform.position-motor.transform.forward*9+Vector3.up*4;cam.transform.LookAt(motor.transform.position+Vector3.up);
            environment=Child("Sky journey atmosphere").AddComponent<IslandEnvironment>();environment.SkyCampaign=true;environment.WeatherChoice=ui.Weather;environment.HourChoice=ui.Hour;environment.Init(sun,sky,terrain,road,water,motor.transform,cam);
            cloud=Child("Sea of clouds").AddComponent<SkyCloudSea>();cloud.Init(motor.transform,cam,124);cloud.Tint=new Color(.86f,.91f,.94f,1);
            ApplyQuality(ui.Quality<0?1:ui.Quality);ApplySettings();ShowStage();
        }
        void ApplyQuality(int q){
            quality=Mathf.Clamp(q,0,2);if(!motor)return;motor.EffectsQuality=quality;motor.SetLowDetail(quality==0&&camMode==1);if(environment)environment.Quality=quality;if(cloud)cloud.Quality=quality;if(world)world.VisualQuality=quality;
            if(cam)cam.farClipPlane=quality==0?480:quality==1?740:1100;
            if(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)urp.renderScale=quality==0?.72f:quality==1?.84f:1f;
        }
        void ApplySettings(){if(ui==null)return;AudioListener.volume=ui.Sound?ui.Volume:0;PodcastGameRadio.SetVolume(AudioListener.volume);Application.targetFrameRate=ui.FrameCap;if(environment){environment.WeatherChoice=ui.Weather;environment.HourChoice=ui.Hour;PlayerPrefs.SetInt("amiri.sky.weather",ui.Weather);PlayerPrefs.SetInt("amiri.sky.hour",ui.Hour);}}
        void ShowStage(){notice="STAGE "+(stage+1)+" / "+world.StageCount+"  •  CHECKPOINT";noticeUntil=Time.unscaledTime+3;}
        void ReturnToMenu(){
            PodcastGameRadio.Suspend();
            if(gestures!=null)gestures.Save();enabled=false;if(cam)cam.enabled=false;if(motor)motor.InputSuspended=true;
            Destroy(gameObject);WorldModeMenu.Open();
        }
        void ClearPointers(){steerFinger=gasFinger=brakeFinger=-1;gas=brake=wheelAngle=0;}
        void OnApplicationFocus(bool hasFocus){if(!hasFocus)ClearPointers();}
        void OnApplicationPause(bool pause){if(pause)PodcastGameRadio.Suspend();}
        void OpenRadio(){paused=true;ClearPointers();PodcastGameRadio.Open();}
        void Layout(){
            Rect safe=DrivingUI.SafeRect();float w=safe.width,h=safe.height,m=h*.032f,k=h*.09f,pw=h*.12f,ph=h*.28f;
            Rect R(float x,float y,float sw,float sh)=>new Rect(safe.x+x,safe.y+y,sw,sh);
            wheelRect=ui.Control("Steering",R(m,h-h*.38f-m,h*.38f,h*.38f));
            gasRect=ui.Control("Gas",R(w-pw-m,h-ph-m,pw,ph));brakeRect=ui.Control("Brake",R(w-2.18f*pw-m,h-ph*.82f-m,pw,ph*.82f));
            gearRect=ui.Control("Gear",R(w-2.45f*pw-m,h-ph-m-h*.095f,2.45f*pw,h*.075f));
            pauseRect=ui.Control("Pause",R(w-k-m,m,k,k));cameraRect=ui.Control("Camera",R(w-2.2f*k-m,m,k,k));rescueRect=ui.Control("Rescue",R(w-3.4f*k-m,m,k,k));
            lightRect=ui.Control("Lights",R(w-k-m,m+k*1.2f,k,k));engineRect=ui.Control("Engine",R(w-2.2f*k-m,m+k*1.2f,k,k));hornRect=ui.Control("Horn",R(w-3.4f*k-m,m+k*1.2f,k,k));
        }
        float Angle(Vector2 p)=>Mathf.Atan2(p.y-wheelRect.center.y,p.x-wheelRect.center.x)*Mathf.Rad2Deg;
        void Pointer(int id,Vector2 p,bool begin,bool end){
            if(end){if(id==steerFinger)steerFinger=-1;if(id==gasFinger){gasFinger=-1;gas=0;}if(id==brakeFinger){brakeFinger=-1;brake=0;}return;}
            if(begin){if(steerFinger==-1&&wheelRect.Contains(p)){steerFinger=id;lastAngle=Angle(p);}else if(gasFinger==-1&&gasRect.Contains(p))gasFinger=id;else if(brakeFinger==-1&&brakeRect.Contains(p))brakeFinger=id;}
            if(id==steerFinger&&(p-wheelRect.center).sqrMagnitude>wheelRect.width*wheelRect.width*.006f){float angle=Angle(p);wheelAngle=Mathf.Clamp(wheelAngle+Mathf.DeltaAngle(lastAngle,angle),-WheelLock,WheelLock);lastAngle=angle;}
            if(id==gasFinger)gas=Mathf.Clamp((gasRect.yMax-p.y)/gasRect.height,.08f,1);
            if(id==brakeFinger)brake=Mathf.Clamp((brakeRect.yMax-p.y)/brakeRect.height,.08f,1);
        }
        void Update(){
            if(!motor||!world)return;Layout();float dt=Time.unscaledDeltaTime;
            if(dt>.0001f){frameAverage=Mathf.Lerp(frameAverage,dt,1-Mathf.Exp(-dt*2.5f));fps=1/Mathf.Max(.001f,frameAverage);}
            if(environment){environment.Cabin=camMode==4;environment.VehicleSpeed=motor.Speed;}motor.CabinAudio=camMode==4;
            if(!paused&&!finished&&!settings&&!NativeUpdateGate.IsBlocked){
                world.Tick(motor.transform.position);if(world.CurrentStage!=stage){stage=world.CurrentStage;PlayerPrefs.SetInt(ProgressKey,stage);PlayerPrefs.Save();ShowStage();}
                if(world.Completed){finished=true;ClearPointers();PlayerPrefs.SetInt(ProgressKey,0);PlayerPrefs.Save();}
            }
            if(settings&&ui.Page==DrivingUI.Panel.Layout)ui.LayoutInput();
            if(paused||finished||settings||NativeUpdateGate.IsBlocked){ClearPointers();gestures.Cancel();motor.InputSuspended=true;motor.Throttle=0;motor.Brake=1;motor.Steering=0;return;}
            motor.InputSuspended=false;gestures.Update(camMode,ui);gestures.SaveIfDue();
            float keyGas=0,keyBrake=0,keySteer=0;
#if ENABLE_LEGACY_INPUT_MANAGER
            if(Input.GetKey(KeyCode.W)||Input.GetKey(KeyCode.UpArrow))keyGas=1;
            if(Input.GetKey(KeyCode.S)||Input.GetKey(KeyCode.DownArrow)||Input.GetKey(KeyCode.Space))keyBrake=1;
            if(Input.GetKey(KeyCode.A)||Input.GetKey(KeyCode.LeftArrow))keySteer=-1;
            if(Input.GetKey(KeyCode.D)||Input.GetKey(KeyCode.RightArrow))keySteer=1;
            for(int i=0;i<Input.touchCount;i++){var t=Input.GetTouch(i);Pointer(t.fingerId,new Vector2(t.position.x,Screen.height-t.position.y),t.phase==TouchPhase.Began,t.phase==TouchPhase.Ended||t.phase==TouchPhase.Canceled);}
            if(Input.touchCount==0&&(Input.GetMouseButton(0)||Input.GetMouseButtonDown(0)||Input.GetMouseButtonUp(0)))Pointer(-2,new Vector2(Input.mousePosition.x,Screen.height-Input.mousePosition.y),Input.GetMouseButtonDown(0),Input.GetMouseButtonUp(0));
#endif
            if(steerFinger==-1){wheelAngle*=Mathf.Exp(-dt*Mathf.Lerp(.75f,5.5f,Mathf.InverseLerp(0,18,Mathf.Abs(motor.Speed))));if(Mathf.Abs(wheelAngle)<.6f)wheelAngle=0;}
            motor.WheelInput=Mathf.Abs(keySteer)<.01f;motor.Throttle=Mathf.Max(keyGas,gas);motor.Brake=Mathf.Max(keyBrake,brake);motor.Steering=Mathf.Clamp(keySteer+wheelAngle/WheelLock*ui.Sensitivity,-1,1);
            if(ui.Quality<0&&Time.unscaledTime>qualityAt){qualityAt=Time.unscaledTime+8;if(fps<ui.FrameCap*.74f&&quality>0){fastWindows=0;ApplyQuality(quality-1);}else if(quality<1&&fps>ui.FrameCap*.96f){if(++fastWindows>=3){fastWindows=0;ApplyQuality(quality+1);}}else fastWindows=0;}
        }
        Vector3 CameraClear(Vector3 focus,Vector3 target){
            for(int i=1;i<=14;i++){float t=i/14f;Vector3 q=Vector3.Lerp(focus,target,t);if(world.Sample(q.x,q.z,out float height,out _)&&q.y<height+.45f){target=Vector3.Lerp(focus,target,Mathf.Max(.16f,(i-1)/14f));break;}}
            if(world.Sample(target.x,target.z,out float h,out _))target.y=Mathf.Max(target.y,h+.55f);return target;
        }
        void LateUpdate(){
            if(!motor||!cam||!world)return;var car=motor.transform;Vector3 p=car.position;float dt=Time.unscaledDeltaTime;
            var st=gestures.Get(camMode);Vector3 forward=Vector3.ProjectOnPlane(car.forward,Vector3.up).normalized;if(forward.sqrMagnitude<.01f)forward=Vector3.forward;
            if(camMode>=3){Vector3 seat=camMode==4?motor.DriverCamera:motor.HoodCamera;cam.transform.position=car.TransformPoint(seat);cam.transform.rotation=car.rotation*Quaternion.Euler(st.Pitch,st.Yaw,0);cam.fieldOfView=64/st.Zoom;return;}
            Vector3 aim=p+Vector3.up*1.05f;float dist=(camMode==1?13:camMode==2?17:7.5f)*st.Zoom;
            Vector3 back=Quaternion.AngleAxis(st.Yaw,Vector3.up)*(-forward);
            float elevation=Mathf.Clamp((camMode==2?23:14)+st.Pitch*.45f,-5,42)*Mathf.Deg2Rad;
            Vector3 target=aim+back*(Mathf.Cos(elevation)*dist)+Vector3.up*(Mathf.Sin(elevation)*dist+1.4f+st.Up)+car.right*st.Side;
            target=CameraClear(aim,target);cam.transform.position=CameraClear(aim,Vector3.Lerp(cam.transform.position,target,1-Mathf.Exp(-dt*5)));
            Vector3 look=aim+forward*1.7f;if((look-cam.transform.position).sqrMagnitude>.01f)cam.transform.rotation=Quaternion.Slerp(cam.transform.rotation,Quaternion.LookRotation(look-cam.transform.position),1-Mathf.Exp(-dt*7));cam.fieldOfView=camMode==2?55:64;
        }
        void Styles(float h){
            if(title==null){title=new GUIStyle(GUI.skin.label){fontStyle=FontStyle.Bold,normal={textColor=HudSkin.Text},alignment=TextAnchor.MiddleCenter};text=new GUIStyle(GUI.skin.label){normal={textColor=HudSkin.Muted},alignment=TextAnchor.MiddleCenter};centerText=new GUIStyle(GUI.skin.label){fontStyle=FontStyle.Bold,normal={textColor=HudSkin.Text},alignment=TextAnchor.MiddleCenter};}
            title.fontSize=Mathf.Max(15,Mathf.RoundToInt(h*.042f));text.fontSize=Mathf.Max(12,Mathf.RoundToInt(h*.024f));centerText.fontSize=Mathf.Max(12,Mathf.RoundToInt(h*.030f));
        }
        bool Action(Rect r,string caption,bool active=false){var style=HudSkin.Button(active);style.fontSize=Mathf.Max(12,Mathf.RoundToInt(r.height*.32f));return GUI.Button(r,caption,style);}
        void Pedal(Rect r,float v,int labelIndex,string fallback,Color accent){GUI.DrawTexture(r,v>.025f?HudSkin.PedalDown:HudSkin.Pedal,ScaleMode.StretchToFill,true);float inset=r.width*.12f,bw=Mathf.Max(3,r.width*.075f),bh=r.height*.54f;HudSkin.Fill(new Rect(r.xMax-inset-bw,r.yMax-inset-bh,bw,bh),new Color(.42f,.49f,.45f,.85f));if(v>0)HudSkin.Fill(new Rect(r.xMax-inset-bw,r.yMax-inset-bh*v,bw,bh*v),accent);OriginalLabels.Draw(new Rect(r.x+inset,r.y+r.height*.06f,r.width-2*inset,r.height*.25f),labelIndex,fallback);}
        void DrawHud(){
            Rect safe=DrivingUI.SafeRect();float h=safe.height,w=safe.width,px=safe.x+h*.025f,py=safe.y+h*.025f,pw=Mathf.Min(w*.29f,h*.60f);
            HudSkin.DrawCard(new Rect(px,py,pw,h*.19f));GUI.Label(new Rect(px,py+h*.009f,pw,h*.075f),Mathf.RoundToInt(Mathf.Abs(motor.Speed)*(ui.Mph?2.23694f:3.6f))+" "+(ui.Mph?"mph":"km/h")+"  "+motor.GearLabel,title);
            GUI.Label(new Rect(px,py+h*.085f,pw,h*.045f),"STAGE "+(stage+1)+"/"+world.StageCount+(ui.Fps?"  •  "+fps.ToString("0")+" FPS":""),text);
            GUI.Label(new Rect(px,py+h*.13f,pw,h*.045f),(Time.unscaledTime<noticeUntil?notice:"Bridge / goal: "+Mathf.RoundToInt(Vector3.Distance(motor.transform.position,world.Exit))+" m"),text);
            // A compact heading cue toward the next real checkpoint, not a
            // global map that would require loading distant stages.
            Vector3 goal=Vector3.ProjectOnPlane(world.Exit-motor.transform.position,Vector3.up),head=Vector3.ProjectOnPlane(cam.transform.forward,Vector3.up);
            Rect cue=new Rect(safe.center.x-h*.11f,safe.y+h*.025f,h*.22f,h*.095f);HudSkin.DrawCard(cue);
            Rect arrow=new Rect(cue.x+h*.012f,cue.y+h*.01f,h*.075f,h*.075f);var previous=GUI.matrix;
            if(goal.sqrMagnitude>.01f&&head.sqrMagnitude>.01f)GUIUtility.RotateAroundPivot(Vector3.SignedAngle(head,goal,Vector3.up),arrow.center);
            GUI.Label(arrow,"▲",centerText);GUI.matrix=previous;GUI.Label(new Rect(cue.x+h*.075f,cue.y+h*.014f,cue.width-h*.084f,h*.068f),Mathf.RoundToInt(goal.magnitude)+" m",centerText);
            if(wheelImage){var old=GUI.matrix;GUIUtility.RotateAroundPivot(wheelAngle,wheelRect.center);GUI.DrawTexture(wheelRect,wheelImage,ScaleMode.ScaleToFit,true);GUI.matrix=old;}
            Pedal(gasRect,gas,22,"GAS",new Color(.27f,.65f,.47f));Pedal(brakeRect,brake,7,"BRAKE",new Color(.85f,.30f,.24f));
            int[] gears={2,-1,0,1};string[] names={"P","R","N","D"};float gw=gearRect.width/4;HudSkin.DrawCard(gearRect);for(int i=0;i<4;i++)if(Action(new Rect(gearRect.x+i*gw+2,gearRect.y+2,gw-4,gearRect.height-4),names[i],motor.Gear==gears[i]))motor.SelectGear(gears[i]);
            if(ui.Icon(pauseRect,0,"Pause")){paused=true;ClearPointers();}
            if(ui.Icon(cameraRect,1,"Camera")){camMode=(camMode+1)%5;ApplyQuality(quality);}
            if(ui.Icon(rescueRect,2,"Rescue")){motor.RescueSky();ClearPointers();notice="CHECKPOINT";noticeUntil=Time.unscaledTime+2;}
            if(ui.Icon(engineRect,3,"Engine",motor.EngineOn))motor.ToggleEngine();
            if(ui.Icon(lightRect,4,"Lights",motor.LightsOn))motor.ToggleLights();
            if(ui.Icon(hornRect,5,"Horn"))motor.Horn();
#if UNITY_ANDROID && !UNITY_EDITOR
            if(Action(new Rect(px,py+h*.205f,Mathf.Min(pw,h*.25f),h*.07f),"RADIO"))OpenRadio();
#endif
        }
        void OnGUI(){
            if(!motor||NativeUpdateGate.IsBlocked)return;Layout();Rect safe=DrivingUI.SafeRect();float h=safe.height,w=safe.width;Styles(h);
            if(settings){if(ui.Page==DrivingUI.Panel.Settings)ui.SettingsMenu(q=>ApplyQuality(q<0?1:q),ApplySettings);else if(ui.Page==DrivingUI.Panel.Layout)ui.LayoutMenu();else if(ui.Page==DrivingUI.Panel.Environment)ui.EnvironmentMenu(ApplySettings);else{settings=false;ui.Page=DrivingUI.Panel.Drive;}return;}
            if(!paused&&!finished){DrawHud();return;}
            HudSkin.Fill(new Rect(0,0,Screen.width,Screen.height),new Color(.025f,.05f,.055f,.60f));
            float pw=Mathf.Min(w*.6f,h*1.05f),x=safe.center.x-pw*.5f,y=safe.y;
            HudSkin.DrawCard(new Rect(x,y+h*.12f,pw,h*.76f));GUI.Label(new Rect(x,y+h*.16f,pw,h*.11f),finished?"JOURNEY COMPLETE":"SKY JOURNEY  /  PAUSED",title);
            GUI.Label(new Rect(x,y+h*.27f,pw,h*.08f),finished?"Three floating worlds crossed.":"Checkpoint on stage "+(stage+1),text);
            if(Action(new Rect(x+pw*.12f,y+h*.37f,pw*.76f,h*.12f),finished?"NEW JOURNEY":"CONTINUE",true)){
                if(finished){world.ResetStage(0);stage=0;motor.RescueSky(false);finished=false;ShowStage();}paused=false;ClearPointers();return;}
            if(!finished&&Action(new Rect(x+pw*.12f,y+h*.51f,pw*.76f,h*.105f),"RESTART STAGE")){world.ResetStage(stage);motor.RescueSky(false);paused=false;ClearPointers();ShowStage();return;}
            if(!finished&&Action(new Rect(x+pw*.12f,y+h*.635f,pw*.36f,h*.105f),"SETTINGS")){settings=true;ui.OpenSettings(DrivingUI.Panel.Drive);return;}
            if(Action(new Rect(x+pw*(finished?.12f:.52f),y+h*.635f,pw*(finished?.76f:.36f),h*.105f),"MAIN MENU"))ReturnToMenu();
        }
    }
}


