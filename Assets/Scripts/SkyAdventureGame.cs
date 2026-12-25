using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
namespace AmiriOffroad.Native {
    // First playable campaign prototype. Each stage and connector is sampled
    // by the same native motor as free-drive, but missing surface means void.
    public sealed class SkyAdventureGame : MonoBehaviour {
        SkyAdventureWorld world;SkyCloudSea cloud;VehicleMotor motor;Camera cam;IslandEnvironment environment;NativeWipers wipers;
        DrivingUI ui;CameraGestures gestures;Texture2D wheelImage;GUIStyle title,text,centerText,speedText,smallText;
        int shownSpeed=-1,shownStage=-1,shownFps=-1,shownDistance=-1,shownTrip=-1;bool shownMph,shownFpsEnabled,shownTripMph;
        Rigidbody tripBody;readonly TripMeter trip=new TripMeter();string tripCaption="";
        string speedCaption="",stageCaption="",distanceCaption="",flatDistanceCaption="";int shownFlatDistance=-1;
        static readonly string[] CameraBadges={"CAM 1/5","CAM 2/5","CAM 3/5","CAM 4/5","CAM 5/5"};
        int stage=-1,camMode,quality=1,steerFinger=-1,gasFinger=-1,brakeFinger=-1,fastWindows;
        EquipmentGaragePanel garage;bool paused,finished,settings,onlineDetails;float wheelAngle,lastAngle,gas,brake,fps,frameAverage=1f/60f,qualityAt,noticeUntil;
        string notice="";
        Vector3 lastCarPosition;
        float followHeading,legacyOrbit,cameraHoldAt=-1;
        int lastCameraMode=-1;bool cameraReady;
        Rect wheelRect,gasRect,brakeRect,gearRect,pauseRect,cameraRect,rescueRect,lightRect,engineRect,hornRect,wiperRect,telemetryRect,checkpointRect,radioRect,onlineRect;
        const string ProgressKey="amiri.sky.stage";const float WheelLock=390f;
        int layoutWidth=-1,layoutHeight=-1,layoutRevision=-1;Rect layoutSafe;float layoutGas,layoutBrake;bool layoutOnline;
        static readonly int[] HudGears={2,-1,0,1};static readonly string[] HudGearNames={"P","R","N","D"};
        // Session trip distance: physical horizontal path, not a completion percentage.
        // Grounded motion only; no mileage added for rescue, teleport, falling,
        // pause, loading, or a long/inconsistent physics sample. Never touches saves.
        sealed class TripMeter {
            Vector2 previous;float previousSpeed;bool known;
            public double Metres{get;private set;}
            public void Rebase(){known=false;previousSpeed=0;}
            public void Reset(){Metres=0;Rebase();}
            public void Sample(Vector3 position,float speed,float dt,bool allowed){
                if(!allowed||!float.IsFinite(position.x)||!float.IsFinite(position.z)||!float.IsFinite(speed)||speed<0||!float.IsFinite(dt)||dt<=0||dt>.15f){Rebase();return;}
                Vector2 current=new Vector2(position.x,position.z);
                if(!known){known=true;previous=current;previousSpeed=speed;return;}
                float moved=Vector2.Distance(current,previous),maxSpeed=Mathf.Max(previousSpeed,speed);
                float limit=Mathf.Min(8f,maxSpeed*Mathf.Max(dt,Time.fixedDeltaTime)+.22f);
                previous=current;previousSpeed=speed;
                if(moved>.0005f&&maxSpeed>.05f&&moved<=limit&&!(speed<.03f&&moved>.35f))Metres+=moved;
            }
        }
        void SampleTrip(float dt){
            if(!tripBody){trip.Rebase();return;}
            Vector3 velocity=tripBody.linearVelocity;float speed=Mathf.Sqrt(velocity.x*velocity.x+velocity.z*velocity.z);
            bool allowed=!paused&&!finished&&!settings&&!NativeUpdateGate.IsBlocked&&world.RouteReady&&motor.GroundedWheels>=2&&!tripBody.isKinematic;
            trip.Sample(tripBody.position,speed,dt,allowed);
        }
        string TripCaption(){
            bool miles=ui.Mph;double unit=miles?1609.344:1000.0;
            int hundredths=(int)System.Math.Min(int.MaxValue,System.Math.Floor(trip.Metres*100.0/unit));
            if(shownTrip!=hundredths||shownTripMph!=miles){
                shownTrip=hundredths;shownTripMph=miles;
                tripCaption="TRIP "+(hundredths/100.0).ToString("0.00",System.Globalization.CultureInfo.InvariantCulture)+(miles?" mi":" km");
            }
            return tripCaption;
        }
        GameObject Child(string name){var go=new GameObject(name);go.transform.SetParent(transform,false);return go;}
        void Start(){
            ui=new DrivingUI{WeatherLocked=true};ui.Page=DrivingUI.Panel.Drive;gestures=new CameraGestures();wheelImage=Resources.Load<Texture2D>("HUD/SteeringWheel");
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
            motor=Child(BMWVehiclePack.IsBMW(model)?"BMW imported sky campaign":"Cruiser sky campaign").AddComponent<VehicleMotor>();motor.Init(null,null,world.Spawn,model,low,world);tripBody=motor.GetComponent<Rigidbody>();
            SkyFriendsSession.Attach(motor,world);
            Child("Reactive water wake and tire splashes").AddComponent<SkyVehicleWaterFX>().Init(motor,world);
            var shadowMat=Resources.Load<Material>("Materials/CarShadow");
            if(shadowMat){var obj=Child("Sky journey contact shadow");obj.AddComponent<MeshFilter>();obj.AddComponent<MeshRenderer>();obj.AddComponent<CarContactShadow>().Init(null,motor.transform,shadowMat);}
            cam.transform.position=motor.transform.position-motor.transform.forward*9+Vector3.up*4;cam.transform.LookAt(motor.transform.position+Vector3.up);
            environment=Child("Sky journey atmosphere").AddComponent<IslandEnvironment>();environment.SkyCampaign=true;environment.SetSkyCanyon(world.RedCanyon);environment.SetSkyWeather(world.StageWeather);environment.SetSkyHour(world.CurrentStage);environment.Init(sun,sky,terrain,road,water,motor.transform,cam);
            motor.gameObject.AddComponent<SkyBodySnow>().Init(motor,environment);
            wipers=Child("Front windshield wipers").AddComponent<NativeWipers>();wipers.Init(motor.transform,environment);
            Child("Persistent rain and snow on windshield").AddComponent<WindshieldWeather>().Init(motor.transform,environment,wipers);
            cloud=Child("Sea of clouds").AddComponent<SkyCloudSea>();cloud.Init(motor.transform,cam,124);cloud.Tint=new Color(.86f,.91f,.94f,1);
            ApplyQuality(ui.Quality<0?1:ui.Quality);ApplySettings();ShowStage();
        }
        void ApplyQuality(int q){
            quality=Mathf.Clamp(q,0,2);if(!motor)return;motor.EffectsQuality=quality;motor.SetLowDetail(quality==0&&camMode==1);if(environment)environment.Quality=quality;if(cloud)cloud.Quality=quality;if(world)world.VisualQuality=quality;
            if(cam)cam.farClipPlane=quality==0?480:quality==1?740:1100;
            if(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)urp.renderScale=quality==0?.72f:quality==1?.84f:1f;
        }
        void ApplySettings(){if(ui==null)return;AudioListener.volume=ui.Sound?ui.Volume:0;PodcastGameRadio.SetVolume(AudioListener.volume);Application.targetFrameRate=ui.FrameCap;}
        void ShowStage(){if(environment){environment.SetSkyCanyon(world.RedCanyon);environment.SetSkyWeather(world.StageWeather);environment.SetSkyHour(world.CurrentStage);}ui.SkyTimeLabel=SkyIslandClock.LabelForStage(world.CurrentStage);notice=world.StageName+"  •  "+(stage+1)+"/"+world.StageCount;noticeUntil=Time.unscaledTime+3;}
        void ReturnToMenu(){
            if(garage!=null){garage.Dispose();garage=null;}
            SkyFriendsSession.Close();
            PodcastGameRadio.Suspend();
            if(gestures!=null)gestures.Save();enabled=false;if(cam)cam.enabled=false;if(motor)motor.InputSuspended=true;
            Destroy(gameObject);WorldModeMenu.Open();
        }
        void ClearPointers(){steerFinger=gasFinger=brakeFinger=-1;gas=brake=wheelAngle=0;trip.Rebase();}
        void OnApplicationFocus(bool hasFocus){if(!hasFocus)ClearPointers();}
        void OnApplicationPause(bool pause){if(pause){trip.Rebase();PodcastGameRadio.Suspend();}}
        void OpenRadio(){paused=true;ClearPointers();PodcastGameRadio.Open();}
        void Layout(){
            Rect safe=DrivingUI.SafeRect();int swidth=Screen.width,sheight=Screen.height;
            // Identical packing, but only when the screen, scale or saved/dragged centre changes.
            bool online=SkyFriendsSession.Driving;
            if(layoutWidth==swidth&&layoutHeight==sheight&&layoutSafe.Equals(safe)&&layoutGas==ui.GasScale&&layoutBrake==ui.BrakeScale&&layoutRevision==ui.LayoutRevision&&layoutOnline==online)return;
            float w=safe.width,h=safe.height,m=h*.032f,k=h*.10f;
            Rect R(float x,float y,float sw,float sh)=>new Rect(safe.x+x,safe.y+y,sw,sh);
            ui.BeginControls();
            float telemetryWidth=Mathf.Min(w*.29f,h*.60f),cueWidth=Mathf.Min(h*.22f,w*.25f);
            telemetryRect=R(h*.025f,h*.025f,telemetryWidth,h*.208f);
            checkpointRect=R((w-cueWidth)*.5f,h*.025f,cueWidth,h*.100f);
            ui.Reserve(telemetryRect);ui.Reserve(checkpointRect);
            float wheelSize=Mathf.Min(h*.38f,w*.37f);
            wheelRect=ui.Control("Steering",R(m,h-wheelSize-m,wheelSize,wheelSize));
            float gw=h*.145f*ui.GasScale,bw=h*.145f*ui.BrakeScale,gh=h*.31f*ui.GasScale,bh=h*.26f*ui.BrakeScale,gap=h*.022f;
            float space=Mathf.Max(1f,w-wheelSize-4*m-gap),fit=Mathf.Min(1,space/Mathf.Max(1f,gw+bw));gw*=fit;bw*=fit;
            float group=gw+bw+gap,maxHeight=Mathf.Max(gh,bh),oldPw=h*.12f,oldPh=h*.28f;
            float shiftWidth=Mathf.Min(w*.50f,Mathf.Max(group,h*.44f));
            gasRect=ui.Control("Gas",R(w-gw-m,h-gh-m,gw,gh),R(w-oldPw-m,h-oldPh-m,oldPw,oldPh));
            brakeRect=ui.Control("Brake",R(w-group-m,h-bh-m,bw,bh),R(w-2.18f*oldPw-m,h-oldPh*.82f-m,oldPw,oldPh*.82f));
            gearRect=ui.Control("Gear",R(w-shiftWidth-m,h-maxHeight-m-h*.115f,shiftWidth,h*.094f),R(w-2.45f*oldPw-m,h-oldPh-m-h*.095f,2.45f*oldPw,h*.075f));
            pauseRect=ui.Control("Pause",R(w-k-m,m,k,k));cameraRect=ui.Control("Camera",R(w-2.2f*k-m,m,k,k));rescueRect=ui.Control("Rescue",R(w-3.4f*k-m,m,k,k));
            lightRect=ui.Control("Lights",R(w-k-m,m+k*1.2f,k,k));engineRect=ui.Control("Engine",R(w-2.2f*k-m,m+k*1.2f,k,k));hornRect=ui.Control("Horn",R(w-3.4f*k-m,m+k*1.2f,k,k));
            wiperRect=ui.Control("Wipers",R(w-3.4f*k-m,m+k*2.4f,3.4f*k,k*.72f));
#if UNITY_ANDROID && !UNITY_EDITOR
            radioRect=ui.Control("Radio",R(h*.025f,h*.246f,Mathf.Min(telemetryWidth,h*.30f),h*.093f));
#endif
            if(online)onlineRect=ui.Control("Online room",R(h*.025f,h*.350f,telemetryWidth,h*.090f));
            ui.EndControls();layoutWidth=swidth;layoutHeight=sheight;layoutSafe=safe;layoutGas=ui.GasScale;layoutBrake=ui.BrakeScale;layoutRevision=ui.LayoutRevision;layoutOnline=online;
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
            if(!motor||!world)return;Layout();float dt=Time.unscaledDeltaTime;SampleTrip(dt);
            if(dt>.0001f){frameAverage=Mathf.Lerp(frameAverage,dt,1-Mathf.Exp(-dt*2.5f));fps=1/Mathf.Max(.001f,frameAverage);}
            if(environment){environment.Cabin=camMode==4;environment.VehicleSpeed=motor.Speed;motor.BodyWetness=environment.Wet;}motor.CabinAudio=camMode==4;
            if(!paused&&!finished&&!settings&&!NativeUpdateGate.IsBlocked){
                world.Tick(motor.transform.position,motor);if(world.CurrentStage!=stage){stage=world.CurrentStage;if(!SkyFriendsSession.Driving){PlayerPrefs.SetInt(ProgressKey,stage);PlayerPrefs.Save();}ShowStage();}
                if(world.Completed){finished=true;ClearPointers();if(!SkyFriendsSession.Driving){PlayerPrefs.SetInt(ProgressKey,0);PlayerPrefs.Save();}}
            }
            if(settings&&ui.Page==DrivingUI.Panel.Layout)ui.LayoutInput();
            if(paused||finished||settings||NativeUpdateGate.IsBlocked||!world.RouteReady){ClearPointers();gestures.Cancel();motor.InputSuspended=true;motor.Throttle=0;motor.Brake=1;motor.Steering=0;return;}
            motor.InputSuspended=false;gestures.Update(camMode,ui);gestures.SaveIfDue();
            float keyGas=0,keyBrake=0,keySteer=0;
#if ENABLE_LEGACY_INPUT_MANAGER
            if(wipers&&wipers.Available&&Input.GetKeyDown(KeyCode.V))wipers.Cycle();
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
            float dt=Mathf.Clamp(Time.unscaledDeltaTime,.001f,.05f),ck=motor.IsBMW?.92f:1.15f;
            var st=gestures.Get(camMode);
            Vector3 bodyForward=Vector3.ProjectOnPlane(car.forward,Vector3.up).normalized;
            if(bodyForward.sqrMagnitude<.01f)bodyForward=Vector3.forward;
            float bodyYaw=Mathf.Atan2(bodyForward.x,bodyForward.z)*Mathf.Rad2Deg;
            bool reset=!cameraReady||lastCameraMode!=camMode||Vector3.Distance(lastCarPosition,p)>14;
            if(reset){cameraReady=true;lastCameraMode=camMode;followHeading=bodyYaw;}
            lastCarPosition=p;float yaw=st.Yaw*Mathf.Deg2Rad,pitch=st.Pitch*Mathf.Deg2Rad,fov;
            // Match the original browser game's five camera equations and controls.
            if(camMode>=3){
                bool cabin=camMode==4;
                Vector3 seat=cabin?motor.DriverCamera:motor.HoodCamera;
                seat+=new Vector3(st.Side*(cabin?.5f:1f),st.Up*(cabin?.25f:.5f),(1-st.Zoom)*(cabin?.8f:2f));
                float yw=yaw+(cabin?motor.Steering*.16f:0),dist=cabin?10:12,cp=Mathf.Cos(pitch);
                Vector3 look=seat+new Vector3(Mathf.Sin(yw)*dist*cp,(cabin?-.3f:-.4f)+Mathf.Sin(pitch)*dist,Mathf.Cos(yw)*dist*cp);
                cam.transform.position=car.TransformPoint(seat);cam.transform.LookAt(car.TransformPoint(look),car.up);
                cam.nearClipPlane=cabin?.12f:.30f;fov=cabin?74:72;followHeading=bodyYaw;
            } else {
                cam.nearClipPlane=.30f;Vector3 target,look,focus;float blend;
                if(camMode==2){
                    legacyOrbit+=dt*.08f;float angle=bodyYaw*Mathf.Deg2Rad+Mathf.PI*.62f+Mathf.Sin(legacyOrbit)*.9f+yaw,r=10.5f*ck*st.Zoom;
                    target=p+new Vector3(Mathf.Sin(angle)*r,(2.4f+st.Up+Mathf.Sin(pitch)*r*.6f)*ck,Mathf.Cos(angle)*r);
                    focus=p+Vector3.up*1.3f*ck;look=p+Vector3.up*(1.1f*ck+st.Up*.4f);blend=1-Mathf.Exp(-dt*3);fov=50;followHeading=bodyYaw;
                } else {
                    followHeading+=Mathf.DeltaAngle(followHeading,bodyYaw)*Mathf.Min(1,dt*3.2f);
                    bool far=camMode==1;float baseD=far?15:8.8f,baseH=far?7:3.6f;
                    float cyw=followHeading*Mathf.Deg2Rad+yaw,pa=Mathf.Clamp(Mathf.Atan2(baseH,baseD)+pitch,-.2f,1.45f);
                    float dist=baseD*ck*st.Zoom*Mathf.Cos(pa)/Mathf.Cos(Mathf.Atan2(baseH,baseD)),ht=Mathf.Sqrt(baseD*baseD+baseH*baseH)*ck*st.Zoom*Mathf.Sin(pa)+st.Up;
                    Vector3 side=new Vector3(Mathf.Cos(cyw)*st.Side,0,-Mathf.Sin(cyw)*st.Side);
                    target=p+new Vector3(-Mathf.Sin(cyw)*dist,ht,-Mathf.Cos(cyw)*dist)+side;
                    focus=p+Vector3.up*1.6f*ck;look=p+bodyForward*3+Vector3.up*(1.5f*ck+st.Up*.5f)+side;blend=1-Mathf.Exp(-dt*5);fov=58+Mathf.Min(Mathf.Abs(motor.Speed),36)*.33f;
                }
                target=CameraClear(focus,target);
                cam.transform.position=reset?target:CameraClear(focus,Vector3.Lerp(cam.transform.position,target,blend));
                if((look-cam.transform.position).sqrMagnitude>.01f)cam.transform.LookAt(look);
            }
            cam.fieldOfView=reset?fov:Mathf.Lerp(cam.fieldOfView,fov,Mathf.Min(1,dt*4));
        }
        void Styles(float h){
            if(title==null){
                title=new GUIStyle(GUI.skin.label){fontStyle=FontStyle.Bold,normal={textColor=HudSkin.Text},alignment=TextAnchor.MiddleCenter};
                text=new GUIStyle(GUI.skin.label){normal={textColor=HudSkin.Muted},alignment=TextAnchor.MiddleCenter};
                centerText=new GUIStyle(GUI.skin.label){fontStyle=FontStyle.Bold,normal={textColor=HudSkin.Text},alignment=TextAnchor.MiddleCenter};
                speedText=new GUIStyle(centerText){alignment=TextAnchor.MiddleCenter};
                smallText=new GUIStyle(text){alignment=TextAnchor.MiddleCenter};
            }
            title.fontSize=Mathf.Max(10,Mathf.RoundToInt(h*.042f));text.fontSize=Mathf.Max(8,Mathf.RoundToInt(h*.024f));centerText.fontSize=Mathf.Max(8,Mathf.RoundToInt(h*.030f));
        }
        bool Action(Rect r,string caption,bool active=false){return HudSkin.TextButton(r,caption,active,r.height*.32f);}
        void Pedal(Rect r,float v,int labelIndex,string fallback,Color accent){
            bool brakePedal=labelIndex==7;
            GUI.DrawTexture(r,v>.025f?(brakePedal?HudSkin.PedalBrakeDown:HudSkin.PedalDown):HudSkin.Pedal,ScaleMode.StretchToFill,true);
            float inset=r.width*.15f,bw=Mathf.Max(3,r.width*.075f),bh=r.height*.50f;
            HudSkin.Fill(new Rect(r.xMax-inset-bw,r.yMax-inset-bh,bw,bh),new Color(.24f,.32f,.27f,.78f));
            if(v>0)HudSkin.Fill(new Rect(r.xMax-inset-bw,r.yMax-inset-bh*Mathf.Clamp01(v),bw,bh*Mathf.Clamp01(v)),accent);
            HudSkin.Fill(new Rect(r.x+r.width*.23f,r.y+r.height*.23f,r.width*.54f,Mathf.Max(2,r.height*.012f)),accent);
            OriginalLabels.Draw(new Rect(r.x+r.width*.12f,r.y+r.height*.055f,r.width*.76f,r.height*.20f),labelIndex,fallback);
        }
        void DrawHud(){
            Rect safe=DrivingUI.SafeRect();float h=safe.height;
            Rect r=telemetryRect;float pw=r.width;
            int km=Mathf.RoundToInt(Mathf.Abs(motor.Speed)*(ui.Mph?2.23694f:3.6f));
            if(km!=shownSpeed||ui.Mph!=shownMph){shownSpeed=km;shownMph=ui.Mph;speedCaption=km.ToString();}
            int shownFrame=Mathf.RoundToInt(fps);
            if(shownStage!=stage||shownFps!=shownFrame||shownFpsEnabled!=ui.Fps){shownStage=stage;shownFps=shownFrame;shownFpsEnabled=ui.Fps;stageCaption="STAGE "+(stage+1)+"/"+world.StageCount+(ui.Fps?"  •  "+shownFrame+" FPS":"");}
            int targetMeters=Mathf.RoundToInt(Vector3.Distance(motor.transform.position,world.Target));
            if(targetMeters!=shownDistance){shownDistance=targetMeters;distanceCaption=targetMeters+" m";}
            HudSkin.DrawCard(r);
            Rect speedR=new Rect(r.x+pw*.045f,r.y+h*.014f,pw*.54f,h*.087f);
            HudSkin.TextLabel(speedR,speedCaption,speedText,h*.068f,9);
            HudSkin.TextLabel(new Rect(r.x+pw*.045f,r.y+h*.091f,pw*.54f,h*.032f),ui.Mph?"mph":"km/h",smallText,h*.023f,7);
            HudSkin.Chip(new Rect(r.x+pw*.62f,r.y+h*.020f,pw*.29f,h*.083f),motor.GearLabel,true);
            HudSkin.TextLabel(new Rect(r.x+pw*.57f,r.y+h*.099f,pw*.38f,h*.026f),pw>=h*.30f?TripCaption():"GEAR",smallText,h*.0185f,6);
            HudSkin.SectionLine(new Rect(r.x+pw*.08f,r.y+h*.127f,pw*.84f,1));
            HudSkin.TextLabel(new Rect(r.x+pw*.04f,r.y+h*.133f,pw*.92f,h*.035f),stageCaption,text,h*.023f,7);
            string instruction=Time.unscaledTime<noticeUntil?notice:!string.IsNullOrEmpty(world.ChallengeInstruction)?world.ChallengeInstruction:distanceCaption;
            HudSkin.TextLabel(new Rect(r.x+pw*.04f,r.y+h*.167f,pw*.92f,h*.032f),instruction,centerText,h*.020f,7);
            // Compact checkpoint cue uses the same original direction math.
            Vector3 goal=Vector3.ProjectOnPlane(world.Exit-motor.transform.position,Vector3.up),head=Vector3.ProjectOnPlane(cam.transform.forward,Vector3.up);
            Rect cue=checkpointRect;HudSkin.DrawCard(cue);
            Rect arrow=new Rect(cue.x+cue.width*.07f,cue.y+cue.height*.15f,cue.width*.29f,cue.height*.70f);var previous=GUI.matrix;
            if(goal.sqrMagnitude>.01f&&head.sqrMagnitude>.01f)GUIUtility.RotateAroundPivot(Vector3.SignedAngle(head,goal,Vector3.up),arrow.center);
            HudSkin.TextLabel(arrow,"▲",centerText,cue.height*.47f,7);GUI.matrix=previous;
            Rect cueLabel=new Rect(cue.x+cue.width*.34f,cue.y+cue.height*.07f,cue.width*.61f,cue.height*.34f);
            HudSkin.TextLabel(cueLabel,"TARGET",smallText,cue.height*.26f,6);
            int flatDistance=Mathf.RoundToInt(Vector3.ProjectOnPlane(world.Target-motor.transform.position,Vector3.up).magnitude);
            if(flatDistance!=shownFlatDistance){shownFlatDistance=flatDistance;flatDistanceCaption=flatDistance+" m";}
            HudSkin.TextLabel(new Rect(cueLabel.x,cue.y+cue.height*.41f,cueLabel.width,cue.height*.43f),flatDistanceCaption,centerText,cue.height*.35f,7);
            if(wheelImage){var old=GUI.matrix;GUIUtility.RotateAroundPivot(wheelAngle,wheelRect.center);GUI.DrawTexture(wheelRect,wheelImage,ScaleMode.ScaleToFit,true);GUI.matrix=old;}
            Pedal(gasRect,gas,22,"GAS",HudSkin.Gas);Pedal(brakeRect,brake,7,"BRAKE",HudSkin.Brake);
            float gw=gearRect.width/4;HudSkin.DrawCard(gearRect);for(int i=0;i<4;i++)if(Action(new Rect(gearRect.x+i*gw+2,gearRect.y+2,gw-4,gearRect.height-4),HudGearNames[i],motor.Gear==HudGears[i]))motor.SelectGear(HudGears[i]);
            if(ui.Icon(pauseRect,0,"Pause")){paused=true;ClearPointers();}
            // The old game's short press cycles; a 650ms hold restores this mode.
            if(Event.current.type==EventType.MouseDown&&cameraRect.Contains(Event.current.mousePosition))cameraHoldAt=Time.unscaledTime;
            if(ui.Icon(cameraRect,1,"Camera",false,CameraBadges[Mathf.Clamp(camMode,0,4)],camMode+1)){
                if(cameraHoldAt>=0&&Time.unscaledTime-cameraHoldAt>=.65f){gestures.ResetMode(camMode);cameraReady=false;notice="CAMERA RESET";noticeUntil=Time.unscaledTime+2;}
                else {camMode=(camMode+1)%5;ApplyQuality(quality);}
                cameraHoldAt=-1;
            }
            if(ui.Icon(rescueRect,2,"Rescue")){motor.RescueSky();ClearPointers();notice="CHECKPOINT";noticeUntil=Time.unscaledTime+2;}
            if(ui.Icon(engineRect,3,"Engine",motor.EngineOn,motor.EngineOn?"ENG ON":"ENG OFF"))motor.ToggleEngine();
            if(ui.Icon(lightRect,4,"Lights",motor.LightsOn,motor.LightsOn?"LIGHT ON":"LIGHT OFF"))motor.ToggleLights();
            if(ui.Icon(hornRect,5,"Horn"))motor.Horn();
            if(wipers&&wipers.Available&&Action(wiperRect,wipers.Label,wipers.Mode!=2))wipers.Cycle();
#if UNITY_ANDROID && !UNITY_EDITOR
            bool playing=PodcastGameRadio.Playing;if(Action(radioRect,playing?"RADIO  /  ON":"RADIO",playing))OpenRadio();
#endif
            if(SkyFriendsSession.Driving&&SkyFriendsSession.DrawHud(onlineRect)){paused=true;onlineDetails=true;ClearPointers();}
        }
        void OnGUI(){
            if(!motor||NativeUpdateGate.IsBlocked)return;Layout();
            if(onlineDetails){SkyFriendsSession.DrawDrivingPanel(()=>{onlineDetails=false;paused=false;ClearPointers();},ReturnToMenu);return;}
            if(garage!=null){if(garage.Draw()){garage.Dispose();garage=null;}return;}Rect safe=DrivingUI.SafeRect();float h=safe.height,w=safe.width;Styles(h);
            if(settings){if(ui.Page==DrivingUI.Panel.Settings)ui.SettingsMenu(q=>ApplyQuality(q<0?1:q),ApplySettings,()=>garage=new EquipmentGaragePanel(motor));else if(ui.Page==DrivingUI.Panel.Layout)ui.LayoutMenu();else if(ui.Page==DrivingUI.Panel.Environment)ui.EnvironmentMenu(ApplySettings);else{settings=false;ui.Page=DrivingUI.Panel.Drive;}return;}
            if(!paused&&!finished){DrawHud();return;}
            HudSkin.Fill(new Rect(0,0,Screen.width,Screen.height),new Color(.025f,.05f,.055f,.60f));
            float pw=Mathf.Min(w*.6f,h*1.05f),x=safe.center.x-pw*.5f,y=safe.y;
            HudSkin.DrawCard(new Rect(x,y+h*.12f,pw,h*.76f));GUI.Label(new Rect(x,y+h*.16f,pw,h*.11f),finished?"JOURNEY COMPLETE":"SKY JOURNEY  /  PAUSED",title);
            HudSkin.TextLabel(new Rect(x,y+h*.27f,pw,h*.08f),(finished?world.StageCount+" floating worlds crossed.":"Checkpoint on stage "+(stage+1))+"  •  "+TripCaption(),text,h*.024f,7);
            if(Action(new Rect(x+pw*.12f,y+h*.37f,pw*.76f,h*.12f),finished?"NEW JOURNEY":"CONTINUE",true)){
                if(finished){world.ResetStage(0);stage=0;motor.RescueSky(false);trip.Reset();finished=false;ShowStage();}paused=false;ClearPointers();return;}
            if(!finished&&Action(new Rect(x+pw*.12f,y+h*.51f,pw*.76f,h*.105f),"RESTART STAGE")){world.ResetStage(stage);motor.RescueSky(false);paused=false;ClearPointers();ShowStage();return;}
            if(!finished&&Action(new Rect(x+pw*.09f,y+h*.635f,pw*.26f,h*.105f),"SETTINGS")){settings=true;ui.OpenSettings(DrivingUI.Panel.Drive);return;}
            if(!finished&&Action(new Rect(x+pw*.37f,y+h*.635f,pw*.26f,h*.105f),"GARAGE")){garage=new EquipmentGaragePanel(motor);return;}
            if(Action(new Rect(x+pw*(finished?.12f:.65f),y+h*.635f,pw*(finished?.76f:.26f),h*.105f),"MAIN MENU"))ReturnToMenu();
        }
    }
}


