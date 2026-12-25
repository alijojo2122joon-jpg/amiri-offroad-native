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
        Vector3 followFocus,focusVelocity,cameraVelocity,lastCarPosition;
        float followHeading,headingVelocity,orbitYaw,orbitPitch,yawVelocity,pitchVelocity;
        int lastCameraMode=-1;bool cameraReady;
        Rect wheelRect,gasRect,brakeRect,gearRect,pauseRect,cameraRect,rescueRect,lightRect,engineRect,hornRect;
        const string ProgressKey="amiri.sky.stage";const float WheelLock=390f;
        GameObject Child(string name){var go=new GameObject(name);go.transform.SetParent(transform,false);return go;}
        void Start(){
            ui=new DrivingUI{WeatherLocked=true};ui.Hour=Mathf.Clamp(PlayerPrefs.GetInt("amiri.sky.hour",2),0,5);ui.Page=DrivingUI.Panel.Drive;gestures=new CameraGestures();wheelImage=Resources.Load<Texture2D>("HUD/SteeringWheel");
            QualitySettings.vSyncCount=0;Application.targetFrameRate=ui.FrameCap;Time.fixedDeltaTime=1f/50;Screen.sleepTimeout=SleepTimeout.NeverSleep;
            var terrain=Resources.Load<Material>("Materials/Terrain");var road=Resources.Load<Material>("Materials/Road");var water=Resources.Load<Material>("Materials/Water");
            BMWVehiclePack.PickVehicle(out var model,out var low);
            if(SkyFriendsSession.Driving){model=Resources.Load<GameObject>("CarModels/CruiserMid");low=Resources.Load<GameObject>("CarModels/CruiserLow");}
            if(!terrain||!road||!model){Debug.LogError("Sky journey resources unavailable");ReturnToMenu();return;}
            world=Child("Floating islands and streamed bridges").AddComponent<SkyAdventureWorld>();world.Init(terrain,road);
            stage=Mathf.Clamp((SkyFriendsSession.Driving?SkyFriendsSession.StartingStage:PlayerPrefs.GetInt(ProgressKey,0)),0,world.StageCount-1);world.ResetStage(stage);
            var sun=Child("Sky journey sun").AddComponent<Light>();sun.type=LightType.Directional;sun.intensity=1.15f;sun.shadows=LightShadows.None;RenderSettings.sun=sun;
            RenderSettings.fog=true;RenderSettings.fogMode=FogMode.Linear;RenderSettings.fogColor=new Color(.65f,.70f,.72f);RenderSettings.fogStartDistance=14;RenderSettings.fogEndDistance=182;
            var sky=Resources.Load<Material>("Materials/Sky");if(sky)RenderSettings.skybox=sky;
            cam=Child("Sky journey camera").AddComponent<Camera>();cam.tag="MainCamera";cam.nearClipPlane=.15f;cam.farClipPlane=700;cam.fieldOfView=65;cam.clearFlags=sky?CameraClearFlags.Skybox:CameraClearFlags.SolidColor;cam.backgroundColor=RenderSettings.fogColor;cam.gameObject.AddComponent<AudioListener>();
            motor=Child(BMWVehiclePack.IsBMW(model)?"BMW imported sky campaign":"Cruiser sky campaign").AddComponent<VehicleMotor>();motor.Init(null,null,world.Spawn,model,low,world);
            SkyFriendsSession.Attach(motor,world);
            Child("Reactive water wake and tire splashes").AddComponent<SkyVehicleWaterFX>().Init(motor,world);
            var shadowMat=Resources.Load<Material>("Materials/CarShadow");
            if(shadowMat){var obj=Child("Sky journey contact shadow");obj.AddComponent<MeshFilter>();obj.AddComponent<MeshRenderer>();obj.AddComponent<CarContactShadow>().Init(null,motor.transform,shadowMat);}
            cam.transform.position=motor.transform.position-motor.transform.forward*9+Vector3.up*4;cam.transform.LookAt(motor.transform.position+Vector3.up);
            environment=Child("Sky journey atmosphere").AddComponent<IslandEnvironment>();environment.SkyCampaign=true;environment.SetSkyWeather(world.StageWeather);environment.HourChoice=ui.Hour;environment.Init(sun,sky,terrain,road,water,motor.transform,cam);
            cloud=Child("Sea of clouds").AddComponent<SkyCloudSea>();cloud.Init(motor.transform,cam,124);cloud.Tint=new Color(.86f,.91f,.94f,1);
            ApplyQuality(ui.Quality<0?1:ui.Quality);ApplySettings();ShowStage();
        }
        void ApplyQuality(int q){
            quality=Mathf.Clamp(q,0,2);if(!motor)return;motor.EffectsQuality=quality;motor.SetLowDetail(quality==0&&camMode==1);if(environment)environment.Quality=quality;if(cloud)cloud.Quality=quality;if(world)world.VisualQuality=quality;
            if(cam)cam.farClipPlane=quality==0?480:quality==1?740:1100;
            if(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)urp.renderScale=quality==0?.72f:quality==1?.84f:1f;
        }
        void ApplySettings(){if(ui==null)return;AudioListener.volume=ui.Sound?ui.Volume:0;PodcastGameRadio.SetVolume(AudioListener.volume);Application.targetFrameRate=ui.FrameCap;if(environment){environment.HourChoice=ui.Hour;PlayerPrefs.SetInt("amiri.sky.hour",ui.Hour);}}
        void ShowStage(){if(environment)environment.SetSkyWeather(world.StageWeather);notice=world.StageName+"  •  "+(stage+1)+"/"+world.StageCount;noticeUntil=Time.unscaledTime+3;}
        void ReturnToMenu(){
            SkyFriendsSession.Close();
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
            if(environment){environment.Cabin=camMode==4;environment.VehicleSpeed=motor.Speed;motor.BodyWetness=environment.Wet;}motor.CabinAudio=camMode==4;
            if(!paused&&!finished&&!settings&&!NativeUpdateGate.IsBlocked){
                world.Tick(motor.transform.position,motor);if(world.CurrentStage!=stage){stage=world.CurrentStage;if(!SkyFriendsSession.Driving){PlayerPrefs.SetInt(ProgressKey,stage);PlayerPrefs.Save();}ShowStage();}
                if(world.Completed){finished=true;ClearPointers();if(!SkyFriendsSession.Driving){PlayerPrefs.SetInt(ProgressKey,0);PlayerPrefs.Save();}}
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
            // A swept camera boom on the very same terrain geometry as the
            // tires. Instantly contract at an obstruction, smoothly expand
            // when it clears. Never carry the camera through the mountain.
            int samples=Mathf.Clamp(Mathf.CeilToInt(Vector3.Distance(focus,target)/.38f),10,46);
            for(int i=1;i<=samples;i++){
                float t=i/(float)samples;Vector3 q=Vector3.Lerp(focus,target,t);
                if(world.Sample(q.x,q.z,out float height,out _)&&q.y<height+.37f){
                    target=Vector3.Lerp(focus,target,Mathf.Max(.10f,(i-1)/(float)samples));break;
                }
            }
            if(world.Sample(target.x,target.z,out float h,out _))target.y=Mathf.Max(target.y,h+.46f);
            return target;
        }
        void LateUpdate(){
            if(!motor||!cam||!world)return;var car=motor.transform;Vector3 p=car.position;
            float dt=Mathf.Clamp(Time.unscaledDeltaTime,.001f,.05f);
            var st=gestures.Get(camMode);
            Vector3 bodyForward=Vector3.ProjectOnPlane(car.forward,Vector3.up).normalized;
            if(bodyForward.sqrMagnitude<.01f)bodyForward=Vector3.forward;
            float bodyYaw=Mathf.Atan2(bodyForward.x,bodyForward.z)*Mathf.Rad2Deg;
            bool reset=!cameraReady||lastCameraMode!=camMode||Vector3.Distance(lastCarPosition,p)>14;
            if(reset){
                cameraReady=true;lastCameraMode=camMode;followFocus=p+Vector3.up*1.10f;focusVelocity=cameraVelocity=Vector3.zero;
                followHeading=bodyYaw;orbitYaw=camMode>=3?Mathf.Clamp(st.Yaw,-115,115):st.Yaw;orbitPitch=camMode>=3?Mathf.Clamp(st.Pitch,-42,45):Mathf.Clamp(st.Pitch,-45,62);headingVelocity=yawVelocity=pitchVelocity=0;
            }
            lastCarPosition=p;
            // Critically damped, frame-rate independent orbit follows the
            // finger quickly while removing single-frame touch jitter.
            float orbitTime=gestures.Dragging?.047f:.085f;
            float targetYaw=camMode>=3?Mathf.Clamp(st.Yaw,-115,115):st.Yaw;
            float targetPitch=camMode>=3?Mathf.Clamp(st.Pitch,-42,45):Mathf.Clamp(st.Pitch,-45,62);
            orbitYaw=Mathf.SmoothDampAngle(orbitYaw,targetYaw,ref yawVelocity,orbitTime,720f,dt);
            orbitPitch=Mathf.SmoothDamp(orbitPitch,targetPitch,ref pitchVelocity,orbitTime,540f,dt);
            if(camMode>=3){
                // Driver's eye stays inside the actual cabin; attenuate only
                // the small chassis roll/pitch oscillations, not position.
                Vector3 seat=camMode==4?motor.DriverCamera:motor.HoodCamera;
                Quaternion level=Quaternion.LookRotation(bodyForward,Vector3.up);
                Quaternion cabinPose=Quaternion.Slerp(level,car.rotation,camMode==4?.88f:.94f);
                Quaternion targetRotation=cabinPose*Quaternion.Euler(orbitPitch,orbitYaw,0);
                cam.transform.position=car.TransformPoint(seat);cam.transform.rotation=reset?targetRotation:Quaternion.Slerp(cam.transform.rotation,targetRotation,1-Mathf.Exp(-dt*25f));
                cam.nearClipPlane=.055f;
                float insideFov=Mathf.Clamp(64/Mathf.Max(.55f,st.Zoom),48,85);
                cam.fieldOfView=reset?insideFov:Mathf.Lerp(cam.fieldOfView,insideFov,1-Mathf.Exp(-dt*12f));
                return;
            }
            cam.nearClipPlane=.15f;
            followHeading=Mathf.SmoothDampAngle(followHeading,bodyYaw,ref headingVelocity,.115f,360f,dt);
            Vector3 forward=Quaternion.Euler(0,followHeading,0)*Vector3.forward;
            Vector3 right=Vector3.Cross(Vector3.up,forward);
            Vector3 focus=p+Vector3.up*1.10f;
            followFocus=Vector3.SmoothDamp(followFocus,focus,ref focusVelocity,.095f,70f,dt);
            float dist=(camMode==1?12.5f:camMode==2?16f:7.6f)*Mathf.Clamp(st.Zoom,.55f,2.2f);
            float elevation=Mathf.Clamp((camMode==2?24:15)+orbitPitch*.72f,-5,63)*Mathf.Deg2Rad;
            Vector3 back=Quaternion.AngleAxis(orbitYaw,Vector3.up)*(-forward);
            Vector3 target=followFocus+back*(Mathf.Cos(elevation)*dist)+Vector3.up*(Mathf.Sin(elevation)*dist+.85f+st.Up)+right*st.Side;
            target=CameraClear(focus,target);
            if(reset)cam.transform.position=target;
            else{
                Vector3 proposed=Vector3.SmoothDamp(cam.transform.position,target,ref cameraVelocity,gestures.Dragging?.052f:.11f,100f,dt);
                Vector3 safe=CameraClear(focus,proposed);
                if((safe-proposed).sqrMagnitude>.012f)cameraVelocity=Vector3.zero;
                cam.transform.position=safe;
            }
            float forwardLook=Mathf.Clamp(Mathf.Abs(motor.Speed)*.10f,.25f,1.55f)*Mathf.Max(0,Mathf.Cos(orbitYaw*Mathf.Deg2Rad));
            Vector3 look=followFocus+forward*forwardLook;
            Vector3 ray=look-cam.transform.position;
            if(ray.sqrMagnitude>.01f){Quaternion desired=Quaternion.LookRotation(ray,Vector3.up);cam.transform.rotation=reset?desired:Quaternion.Slerp(cam.transform.rotation,desired,1-Mathf.Exp(-dt*(gestures.Dragging?24:15)));}
            float fov=camMode==2?55:64;cam.fieldOfView=reset?fov:Mathf.Lerp(cam.fieldOfView,fov,1-Mathf.Exp(-dt*12f));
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
            GUI.Label(new Rect(px,py+h*.13f,pw,h*.045f),(Time.unscaledTime<noticeUntil?notice:!string.IsNullOrEmpty(world.ChallengeInstruction)?world.ChallengeInstruction:"Bridge / goal: "+Mathf.RoundToInt(Vector3.Distance(motor.transform.position,world.Exit))+" m"),text);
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
            SkyFriendsSession.DrawHud(new Rect(px,py+h*.285f,pw,h*.068f));
        }
        void OnGUI(){
            if(!motor||NativeUpdateGate.IsBlocked)return;Layout();Rect safe=DrivingUI.SafeRect();float h=safe.height,w=safe.width;Styles(h);
            if(settings){if(ui.Page==DrivingUI.Panel.Settings)ui.SettingsMenu(q=>ApplyQuality(q<0?1:q),ApplySettings);else if(ui.Page==DrivingUI.Panel.Layout)ui.LayoutMenu();else if(ui.Page==DrivingUI.Panel.Environment)ui.EnvironmentMenu(ApplySettings);else{settings=false;ui.Page=DrivingUI.Panel.Drive;}return;}
            if(!paused&&!finished){DrawHud();return;}
            HudSkin.Fill(new Rect(0,0,Screen.width,Screen.height),new Color(.025f,.05f,.055f,.60f));
            float pw=Mathf.Min(w*.6f,h*1.05f),x=safe.center.x-pw*.5f,y=safe.y;
            HudSkin.DrawCard(new Rect(x,y+h*.12f,pw,h*.76f));GUI.Label(new Rect(x,y+h*.16f,pw,h*.11f),finished?"JOURNEY COMPLETE":"SKY JOURNEY  /  PAUSED",title);
            GUI.Label(new Rect(x,y+h*.27f,pw,h*.08f),finished?world.StageCount+" floating worlds crossed.":"Checkpoint on stage "+(stage+1),text);
            if(Action(new Rect(x+pw*.12f,y+h*.37f,pw*.76f,h*.12f),finished?"NEW JOURNEY":"CONTINUE",true)){
                if(finished){world.ResetStage(0);stage=0;motor.RescueSky(false);finished=false;ShowStage();}paused=false;ClearPointers();return;}
            if(!finished&&Action(new Rect(x+pw*.12f,y+h*.51f,pw*.76f,h*.105f),"RESTART STAGE")){world.ResetStage(stage);motor.RescueSky(false);paused=false;ClearPointers();ShowStage();return;}
            if(!finished&&Action(new Rect(x+pw*.12f,y+h*.635f,pw*.36f,h*.105f),"SETTINGS")){settings=true;ui.OpenSettings(DrivingUI.Panel.Drive);return;}
            if(Action(new Rect(x+pw*(finished?.12f:.52f),y+h*.635f,pw*(finished?.76f:.36f),h*.105f),"MAIN MENU"))ReturnToMenu();
        }
    }
}


