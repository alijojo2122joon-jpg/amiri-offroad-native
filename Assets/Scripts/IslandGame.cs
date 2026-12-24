using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
namespace AmiriOffroad.Native {
    public sealed class IslandGame : MonoBehaviour {
        [Serializable] public class Place {public string name,kind;public float x,y,z;public Vector3 Position=>new(x,y,z);}
        [Serializable] public class Lake {public float x,z,a,b,angle,level;}
        [Serializable] public class Places {public Place[] places;public Lake[] lakes;}
        MapData map; Places data; TerrainStream stream; VehicleMotor motor; Camera cam; Material water;
        Vector3 spawn; float camYaw; int camMode,found,coins; IslandLandmarks landmarks; IslandNavigation navigation;GaragePanel garage; float saveAt,odometer;Vector3 lastSavePoint; float fps,frameAverage=1f/60f; bool[] discovered;
        IslandEnvironment environment;NativeWipers wipers;DistantIsland distant;VolumeSnow snowVolume;float orbit;DrivingUI ui;CameraGestures gestures;bool mainGarage;Rect keyButton,lightButton,hornButton,wiperButton,pauseButton;
        Rect wheelRect,gas,brake,gear,view,reset,quality,garageButton;Texture2D wheelImage;float wheelAngle,lastAngle,pedalGas,pedalBrake;int wheelFinger=-1,gasFinger=-1,brakeFinger=-1;const float WheelLock=390f; int qualityLevel=1; bool autoQuality=true; float autoAt=8;int fastWindows;
        string status=""; float statusUntil; GUIStyle button, label,speedStyle,hudSmall,hudGear,gearSkin;
        Material terrainMat,roadMat;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot(){NativeUpdateGate.CheckThenLaunch(Launch);}
        static void Launch(){if(FindAnyObjectByType<IslandGame>()==null)new GameObject("Amiri Offroad | Island prototype").AddComponent<IslandGame>();}
        void Start(){
            ui=new DrivingUI();ui.Page=DrivingUI.Panel.MainMenu;gestures=new CameraGestures();wheelImage=Resources.Load<Texture2D>("HUD/SteeringWheel");Application.targetFrameRate=60; QualitySettings.vSyncCount=0;Time.fixedDeltaTime=1f/50;
            Screen.sleepTimeout=SleepTimeout.NeverSleep;
            var source=Resources.Load<TextAsset>("Worlds/island");var places=Resources.Load<TextAsset>("Worlds/island_places");
            if(!source||!places){Debug.LogError("Island resources missing");enabled=false;return;}
            map=new MapData(source.bytes);data=JsonUtility.FromJson<Places>(places.text);discovered=new bool[data.places.Length];
            for(int i=0;i<discovered.Length;i++){discovered[i]=i==0||PlayerPrefs.GetInt("amiri.native.island.poi."+i,0)!=0;if(discovered[i])found++;}coins=Mathf.Max(0,(found-1)*1500);
            terrainMat=Resources.Load<Material>("Materials/Terrain");roadMat=Resources.Load<Material>("Materials/Road");water=Resources.Load<Material>("Materials/Water");
            if(!terrainMat||!roadMat||!water){Debug.LogError("Run Amiri Offroad > Prepare test project in Unity Editor");enabled=false;return;}
            CoastalWaterData.Bind(water,map);
            var sun=new GameObject("Sun").AddComponent<Light>();sun.type=LightType.Directional;sun.intensity=1.15f;sun.shadows=LightShadows.None;sun.transform.rotation=Quaternion.Euler(48,-38,0);
            RenderSettings.ambientLight=new Color(.53f,.60f,.68f);RenderSettings.fog=true;RenderSettings.fogColor=new Color(.61f,.72f,.80f);RenderSettings.fogMode=FogMode.Linear;RenderSettings.fogStartDistance=260;RenderSettings.fogEndDistance=630;
            cam=new GameObject("Driving camera").AddComponent<Camera>();cam.nearClipPlane=.15f;cam.farClipPlane=700;cam.fieldOfView=62;var sky=Resources.Load<Material>("Materials/Sky");if(sky)RenderSettings.skybox=sky;cam.clearFlags=sky?CameraClearFlags.Skybox:CameraClearFlags.SolidColor;cam.backgroundColor=RenderSettings.fogColor;cam.gameObject.AddComponent<AudioListener>();cam.tag="MainCamera";
            stream=new GameObject("Native terrain streaming").AddComponent<TerrainStream>();stream.Init(map,terrainMat,roadMat);
            spawn=data.places[0].Position;spawn.y=map.Ground(spawn.x,spawn.z)+.14f;
            var model=Resources.Load<GameObject>("CarModels/CruiserMid");if(!model){Debug.LogError("Original car model missing");enabled=false;return;}
            motor=new GameObject("Player Cruiser").AddComponent<VehicleMotor>();motor.Init(map,stream,spawn,model,Resources.Load<GameObject>("CarModels/CruiserLow"));stream.Viewer=motor.transform;var shadowMat=Resources.Load<Material>("Materials/CarShadow");if(shadowMat){var shadow=new GameObject("Cruiser terrain shadow",typeof(MeshFilter),typeof(MeshRenderer),typeof(CarContactShadow));shadow.GetComponent<CarContactShadow>().Init(map,motor.transform,shadowMat,stream);}motor.WaterLevel=GetWaterLevel;RestoreProgress();
            cam.transform.position=motor.transform.position+new Vector3(0,4,-9);cam.transform.LookAt(motor.transform.position+Vector3.up);
            MakeWater(0,0,8000,8000,0,0,"Sea");
            foreach(var l in data.lakes)MakeWater(l.x,l.z,l.a*1.06f,l.b*1.06f,l.angle,l.level,"Lake");
            distant=new GameObject("Optional island horizon").AddComponent<DistantIsland>();distant.Init(map,motor.transform,terrainMat);
            environment=new GameObject("Original day-night and weather").AddComponent<IslandEnvironment>();environment.Init(sun,sky,terrainMat,roadMat,water,motor.transform,cam);wipers=motor.gameObject.AddComponent<NativeWipers>();wipers.Init(motor.transform,environment);var glass=motor.gameObject.AddComponent<WindshieldWeather>();glass.Init(motor.transform,environment,wipers);var exteriorSnow=motor.gameObject.AddComponent<CarSnowOverlay>();exteriorSnow.Init(motor,environment);var snowMat=Resources.Load<Material>("Materials/VolumeSnow");if(snowMat){var obj=new GameObject("Compressible snow",typeof(MeshFilter),typeof(MeshRenderer),typeof(VolumeSnow));snowVolume=obj.GetComponent<VolumeSnow>();snowVolume.Init(map,stream,motor.transform,environment,snowMat);motor.Snow=snowVolume;}SetQuality(ui.Quality);ApplySettings();
            var waterfall=new GameObject("Dark Forest cascade").AddComponent<Waterfall>();waterfall.Init(stream,motor.transform,environment);
            var forestStream=new GameObject("Rainforest creek and plunge pool").AddComponent<ForestStream>();forestStream.Init(stream,motor.transform,environment);
            var forestMist=new GameObject("Local forest atmosphere").AddComponent<ForestAtmosphere>();forestMist.Init(map,stream,motor.transform,cam,environment);
            var coastal=new GameObject("Palm Beach limestone arch").AddComponent<CoastalLandmarks>();coastal.Init(motor.transform,environment);
            landmarks=new GameObject("Island landmarks").AddComponent<IslandLandmarks>();landmarks.Init(data.places,map,motor.transform,discovered,roadMat);navigation=new GameObject("Island navigation").AddComponent<IslandNavigation>();navigation.Init(data.places,motor.transform,discovered,FastTravel);lastSavePoint=motor.transform.position;garage=new GameObject("Island garage").AddComponent<GaragePanel>();garage.Init(motor);
        }
        float GetWaterLevel(float x,float z){
            foreach(var l in data.lakes){float dx=x-l.x,dz=z-l.z,c=Mathf.Cos(l.angle),s=Mathf.Sin(l.angle);float u=(dx*c-dz*s)/l.a,v=(dx*s+dz*c)/l.b;if(u*u+v*v<1.05f*1.05f)return l.level;}
            return 0;
        }
        void MakeWater(float x,float z,float a,float b,float angle,float y,string name){
            var o=new GameObject(name);o.transform.position=new Vector3(x,y,z);var mesh=new Mesh{name=name};const int n=64;var v=new Vector3[n+1];var t=new int[n*3];float c=Mathf.Cos(angle),s=Mathf.Sin(angle);
            for(int i=0;i<n;i++){float phi=i*2*Mathf.PI/n,u=Mathf.Cos(phi)*a,w=Mathf.Sin(phi)*b;v[i+1]=new Vector3(u*c+w*s,0,-u*s+w*c);t[3*i]=0;t[3*i+1]=(i+1)%n+1;t[3*i+2]=i+1;}
            mesh.vertices=v;mesh.triangles=t;mesh.RecalculateNormals();o.AddComponent<MeshFilter>().sharedMesh=mesh;o.AddComponent<MeshRenderer>().sharedMaterial=water;
        }
        void ApplyQuality(int q){qualityLevel=q;motor.EffectsQuality=q;if(environment)environment.Quality=q;motor.SetLowDetail(q==0&&camMode==1);int radius=q==0?2:3;if(stream.Radius!=radius){stream.Radius=radius;stream.ForceRefresh();}cam.farClipPlane=q==0?490:q==1?700:1340;if(distant)distant.SetVisible(q==2);
            RenderSettings.fogStartDistance=q==0?190:q==1?260:420;RenderSettings.fogEndDistance=q==0?430:q==1?630:1180;
            if(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp){urp.renderScale=q==0?.72f:q==1?.84f:1f;}}
        void ApplySettings(){AudioListener.volume=ui.Sound?ui.Volume:0;if(Application.targetFrameRate!=ui.FrameCap){Application.targetFrameRate=ui.FrameCap;fastWindows=0;autoAt=Time.unscaledTime+8;frameAverage=1f/ui.FrameCap;}if(environment){environment.WeatherChoice=ui.Weather;environment.HourChoice=ui.Hour;}}
        void SetQuality(int q){autoQuality=q<0;fastWindows=0;autoAt=Time.unscaledTime+8;ApplyQuality(q<0?1:q);}
        void Layout(){Rect safe=DrivingUI.SafeRect();float w=safe.width,h=safe.height,s=Mathf.Min(w,h)*.21f,m=s*.15f;
            Rect InSafe(float x,float y,float width,float height)=>new Rect(safe.x+x,safe.y+y,width,height);
            float wheelSize=h*.38f,pedalW=h*.12f,pedalH=h*.28f;
            // Anchor whole control groups inside the safe region before loading
            // saved user layout, so a notch never collapses adjacent buttons.
            wheelRect=InSafe(m,h-wheelSize-m,wheelSize,wheelSize);
            brake=InSafe(w-2.18f*pedalW-m,h-pedalH*.82f-m,pedalW,pedalH*.82f);
            gas=InSafe(w-pedalW-m,h-pedalH-m,pedalW,pedalH);
            gear=InSafe(w-2.45f*pedalW-m,h-pedalH-m-h*.095f,2.45f*pedalW,h*.075f);view=InSafe(w-s-m,m,s,s*.6f);
            reset=InSafe(w-2.1f*s-m,m,s,s*.6f);quality=InSafe(w-3.2f*s-m,m,s,s*.6f);garageButton=InSafe(w-3.2f*s-m,m+s*.72f,s*1.8f,s*.52f);
            float k=h*.09f;pauseButton=ui.Control("Pause",InSafe(w-k-m,m,k,k));view=ui.Control("Camera",InSafe(w-2.2f*k-m,m,k,k));reset=ui.Control("Rescue",InSafe(w-3.4f*k-m,m,k,k));
            keyButton=ui.Control("Engine",InSafe(w-2.2f*k-m,m+k*1.2f,k,k));lightButton=ui.Control("Lights",InSafe(w-k-m,m+k*1.2f,k,k));hornButton=ui.Control("Horn",InSafe(w-3.4f*k-m,m+k*1.2f,k,k));wiperButton=ui.Control("Wiper",InSafe(w-4.6f*k-m,m+k*1.2f,k,k));
            wheelRect=ui.Control("Steering",wheelRect);gas=ui.Control("Gas",gas);brake=ui.Control("Brake",brake);gear=ui.Control("Gear",gear);
        }
        void RestoreProgress(){
            odometer=Mathf.Max(0,PlayerPrefs.GetFloat("amiri.native.island.odo",0));
            if(PlayerPrefs.GetInt("amiri.native.island.resume",0)==0)return;
            float x=PlayerPrefs.GetFloat("amiri.native.island.x",spawn.x),z=PlayerPrefs.GetFloat("amiri.native.island.z",spawn.z),yaw=PlayerPrefs.GetFloat("amiri.native.island.yaw",0);
            if(float.IsFinite(x)&&float.IsFinite(z)&&float.IsFinite(yaw)&&map.Contains(x,z)&&map.Ground(x,z)>GetWaterLevel(x,z)+.2f&&map.GroundNormal(x,z).y>.6f)motor.ResetAt(new Vector3(x,map.Ground(x,z)+.1f,z),yaw);
        }
        void SaveProgress(){
            if(!motor||!motor.Ready)return;Vector3 p=motor.transform.position;
            if(!map.Contains(p.x,p.z)||p.y<map.Ground(p.x,p.z)-.2f||map.Ground(p.x,p.z)<GetWaterLevel(p.x,p.z)+.2f||map.GroundNormal(p.x,p.z).y<.6f)return;
            PlayerPrefs.SetFloat("amiri.native.island.x",p.x);PlayerPrefs.SetFloat("amiri.native.island.z",p.z);PlayerPrefs.SetFloat("amiri.native.island.yaw",motor.transform.eulerAngles.y);PlayerPrefs.SetFloat("amiri.native.island.odo",odometer);PlayerPrefs.SetInt("amiri.native.island.resume",1);PlayerPrefs.Save();
        }
        void OnApplicationPause(bool paused){if(paused){SaveProgress();gestures?.Save();ClearPointers();}}
        void OnApplicationQuit(){SaveProgress();gestures?.Save();}
        void FastTravel(int i){
            if(i<0||i>=data.places.Length||!discovered[i]||NativeUpdateGate.IsBlocked)return;
            var goal=data.places[i].Position;float best=float.MaxValue,yaw=0;
            foreach(var v in map.Route){if(!MapData.Valid(v))continue;float dx=v.x-goal.x,dz=v.z-goal.z,d=dx*dx+dz*dz;if(d>400&&d<best){best=d;yaw=Mathf.Atan2(dx,dz)*Mathf.Rad2Deg;}}
            motor.ResetAt(goal,yaw);lastSavePoint=goal;wheelAngle=0;ClearPointers();stream.ForceRefresh();
            status="Discovered location";statusUntil=Time.unscaledTime+4;
        }
        void Rescue(){
            Vector3 p=motor.transform.position;int best=-1;float dist=float.MaxValue;
            for(int i=0;i<map.Route.Length;i++){var v=map.Route[i];if(!MapData.Valid(v))continue;float dx=v.x-p.x,dz=v.z-p.z,d=dx*dx+dz*dz;if(d<dist){dist=d;best=i;}}
            if(best<0){FastTravel(0);return;}Vector3 goal=map.Route[best];float yaw=0;
            int j=best+1;if(j>=map.Route.Length||!MapData.Valid(map.Route[j]))j=best-1;
            if(j>=0&&j<map.Route.Length&&MapData.Valid(map.Route[j])){var v=map.Route[j]-goal;yaw=Mathf.Atan2(v.x,v.z)*Mathf.Rad2Deg;}
            motor.ResetAt(goal,yaw);lastSavePoint=goal;wheelAngle=0;ClearPointers();stream.ForceRefresh();
            status="Back on the trail";statusUntil=Time.unscaledTime+4;
        }
        void Update(){
            if(!motor)return;gestures?.SaveIfDue();frameAverage=Mathf.Lerp(frameAverage,Mathf.Min(.25f,Time.unscaledDeltaTime),.04f);fps=1/Mathf.Max(.001f,frameAverage);if(environment){motor.WeatherGrip=Mathf.Clamp(1-.15f*environment.Wet-.28f*environment.SnowCover,.6f,1);motor.BodyWetness=environment.Wet;bool cabin=camMode==4&&ui.Page==DrivingUI.Panel.Drive&&!(garage&&garage.IsOpen);motor.CabinAudio=cabin;environment.Cabin=cabin;environment.VehicleSpeed=motor.Speed;}if(NativeUpdateGate.IsBlocked){motor.Throttle=0;motor.Steering=0;motor.Brake=1;ClearPointers();return;}Layout();Vector3 current=motor.transform.position;float distance=Vector3.Distance(lastSavePoint,current);if(motor.Ready&&distance<5)odometer+=distance;lastSavePoint=current;if(Time.unscaledTime>=saveAt){saveAt=Time.unscaledTime+10;SaveProgress();}
            if(ui.Page==DrivingUI.Panel.Layout)ui.LayoutInput();
            if(mainGarage&&garage&&!garage.IsOpen){mainGarage=false;ui.Page=DrivingUI.Panel.MainMenu;}
            if(ui.IsBlocking||(navigation&&navigation.IsOpen)||(garage&&garage.IsOpen)){gestures.Cancel();motor.InputSuspended=true;motor.Throttle=0;motor.Steering=0;motor.Brake=1;ClearPointers();return;}motor.InputSuspended=false;gestures.Update(camMode,ui);
            float throttle=0,steer=0,stop=0;
            #if ENABLE_LEGACY_INPUT_MANAGER
            if(Input.GetKey(KeyCode.W)||Input.GetKey(KeyCode.UpArrow))throttle=1;
            if(Input.GetKey(KeyCode.S)||Input.GetKey(KeyCode.DownArrow)||Input.GetKey(KeyCode.Space))stop=1;
            if(Input.GetKey(KeyCode.A)||Input.GetKey(KeyCode.LeftArrow))steer=-1;
            if(Input.GetKey(KeyCode.D)||Input.GetKey(KeyCode.RightArrow))steer=1;
            if(Input.GetKeyDown(KeyCode.R))ToggleGear();
            for(int i=0;i<Input.touchCount;i++){Touch t=Input.GetTouch(i);Pointer(t.fingerId,new Vector2(t.position.x,Screen.height-t.position.y),t.phase==TouchPhase.Began,t.phase==TouchPhase.Canceled||t.phase==TouchPhase.Ended);}
            if(Input.touchCount==0){if(Input.GetMouseButtonDown(0)||Input.GetMouseButton(0)||Input.GetMouseButtonUp(0))Pointer(-2,new Vector2(Input.mousePosition.x,Screen.height-Input.mousePosition.y),Input.GetMouseButtonDown(0),Input.GetMouseButtonUp(0));}
            #endif
            if(wheelFinger==-1){float ret=Mathf.Lerp(.75f,5.5f,Mathf.InverseLerp(0,18,Mathf.Abs(motor.Speed)));wheelAngle*=Mathf.Exp(-Time.unscaledDeltaTime*ret);if(Mathf.Abs(wheelAngle)<.6f)wheelAngle=0;}
            motor.WheelInput=Mathf.Abs(steer)<.01f;
            motor.Throttle=Mathf.Max(throttle,pedalGas);motor.Steering=Mathf.Clamp(steer+wheelAngle/WheelLock*ui.Sensitivity,-1,1);motor.Brake=Mathf.Max(stop,pedalBrake);
            
            if(autoQuality&&motor.Ready&&Time.unscaledTime>autoAt){
                autoAt=Time.unscaledTime+8;float lower=ui.FrameCap*.74f,upper=ui.FrameCap*.96f;if(fps<lower&&qualityLevel>0){fastWindows=0;ApplyQuality(qualityLevel-1);}else if(fps>upper&&qualityLevel<1){if(++fastWindows>=3){fastWindows=0;ApplyQuality(qualityLevel+1);}}else fastWindows=0;
            }
            for(int i=0;i<data.places.Length;i++){if(discovered[i])continue;Vector3 delta=motor.transform.position-data.places[i].Position;if(delta.x*delta.x+delta.z*delta.z<26*26){discovered[i]=true;found++;coins+=1500;if(landmarks)landmarks.RefreshVisibility();status="+1500  |  Discovered "+found+" / "+data.places.Length;statusUntil=Time.unscaledTime+4;PlayerPrefs.SetInt("amiri.native.island.poi."+i,1);PlayerPrefs.Save();}}
        }
        float TouchAngle(Vector2 p)=>Mathf.Atan2(p.y-wheelRect.center.y,p.x-wheelRect.center.x)*Mathf.Rad2Deg;
        void Pointer(int id,Vector2 p,bool began,bool ended){
            if(ended){if(id==wheelFinger)wheelFinger=-1;if(id==gasFinger){gasFinger=-1;pedalGas=0;}if(id==brakeFinger){brakeFinger=-1;pedalBrake=0;}return;}
            if(began){if(wheelFinger==-1&&wheelRect.Contains(p)){wheelFinger=id;lastAngle=TouchAngle(p);}
                else if(gasFinger==-1&&gas.Contains(p))gasFinger=id;
                else if(brakeFinger==-1&&brake.Contains(p))brakeFinger=id;}
            if(id==wheelFinger&&(p-wheelRect.center).sqrMagnitude>wheelRect.width*wheelRect.width*.006f){float a=TouchAngle(p);wheelAngle=Mathf.Clamp(wheelAngle+Mathf.DeltaAngle(lastAngle,a),-WheelLock,WheelLock);lastAngle=a;}
            if(id==gasFinger)pedalGas=Mathf.Clamp((gas.yMax-p.y)/gas.height,.08f,1);
            if(id==brakeFinger)pedalBrake=Mathf.Clamp((brake.yMax-p.y)/brake.height,.08f,1);
        }
        void ClearPointers(){wheelFinger=gasFinger=brakeFinger=-1;pedalGas=pedalBrake=0;}
        void OnApplicationFocus(bool focused){if(!focused)ClearPointers();}
        void Pedal(Rect rect,string title,float value,Color color){
            Color old=GUI.color;
            GUI.color=Color.white;GUI.DrawTexture(rect,value>.025f?HudSkin.PedalDown:HudSkin.Pedal,ScaleMode.StretchToFill,true);
            float inner=Mathf.Max(4,rect.width*.12f),maxBar=rect.height*.50f,barHeight=maxBar*Mathf.Clamp01(value);
            float trackW=Mathf.Max(3,rect.width*.075f),trackX=rect.xMax-inner-trackW,trackY=rect.yMax-inner-maxBar;
            HudSkin.Fill(new Rect(trackX,trackY,trackW,maxBar),new Color(.42f,.49f,.45f,.85f));
            if(value>0)HudSkin.Fill(new Rect(trackX,trackY+maxBar-barHeight,trackW,barHeight),new Color(color.r*.85f+.12f,color.g*.85f+.12f,color.b*.85f+.12f,1));
            GUI.color=Color.white;OriginalLabels.Draw(new Rect(rect.x+inner,rect.y+rect.height*.06f,rect.width-inner*2,rect.height*.25f),title=="GAS"?22:7,title);
            GUI.color=old;
        }
        void GearSelector(){
            int[] values={2,-1,0,1};string[] names={"P","R","N","D"};float w=gear.width/4;var old=GUI.color;HudSkin.DrawCard(new Rect(gear.x-2,gear.y-2,gear.width+4,gear.height+4));
            for(int i=0;i<4;i++){bool selected=motor.Gear==values[i];var style=HudSkin.Button(selected);style.fontSize=Mathf.Max(12,Mathf.RoundToInt(gear.height*.49f));Rect r=new Rect(gear.x+i*w+2,gear.y+2,w-4,gear.height-4);if(GUI.Button(r,names[i],style))motor.SelectGear(values[i]);}GUI.color=old;
        }
        void ToggleGear(){motor.SelectGear(motor.Gear==1?-1:1);}
        Vector3 SafeCamera(Vector3 focus,Vector3 desired){
            Vector3 d=desired-focus;float last=1;
            for(int i=1;i<=18;i++){float t=i/18f;Vector3 q=focus+d*t;if(q.y<stream.PhysicalHeight(q.x,q.z)+.50f){last=Mathf.Max(.12f,(i-1)/18f);break;}}
            last=Mathf.Min(last,stream.CameraClearance(focus,desired));Vector3 p=focus+d*last;p.y=Mathf.Max(p.y,stream.PhysicalHeight(p.x,p.z)+.55f);return p;
        }
        void LateUpdate(){
            if(!motor||!cam)return;var car=motor.transform;var p=car.position;float dt=Time.unscaledDeltaTime;
            if(ui.Page==DrivingUI.Panel.MainMenu||ui.Page==DrivingUI.Panel.Help||(garage&&garage.IsOpen)){
                orbit+=dt*.12f;float r=garage&&garage.IsOpen?8.5f:8.7f;Vector3 focus=p+Vector3.up*1.0f;motor.SetLowDetail(false);
                Vector3 at=p+new Vector3(Mathf.Sin(orbit)*r,3.2f,Mathf.Cos(orbit)*r);cam.transform.position=Vector3.Lerp(cam.transform.position,SafeCamera(focus,at),1-Mathf.Exp(-dt*4));Vector3 viewRight=Vector3.Cross(Vector3.up,focus-cam.transform.position).normalized;Vector3 framed=(ui.Page==DrivingUI.Panel.MainMenu||(garage&&garage.IsOpen))?focus+viewRight*2.4f:focus;cam.transform.LookAt(framed);cam.fieldOfView=52;return;
            }
            var st=gestures.Get(camMode);Vector3 levelForward=Vector3.ProjectOnPlane(car.forward,Vector3.up).normalized;if(levelForward.sqrMagnitude<.01f)levelForward=Vector3.forward;
            Vector3 target,look;float fov;float yaw=st.Yaw*Mathf.Deg2Rad,pitch=st.Pitch*Mathf.Deg2Rad;
            if(camMode==4||camMode==3){
                Vector3 at=camMode==4?motor.DriverCamera:motor.HoodCamera;at+=new Vector3(st.Side*.5f,st.Up*.25f,(1-st.Zoom)*(camMode==4?.8f:2));
                target=car.TransformPoint(at);Vector3 direction=Quaternion.Euler(-st.Pitch,st.Yaw,0)*Vector3.forward;look=car.TransformPoint(at+direction*10+Vector3.down*.3f);
                cam.transform.position=target;Quaternion aim=Quaternion.LookRotation(look-target,car.up);cam.transform.rotation=Quaternion.Slerp(cam.transform.rotation,aim,1-Mathf.Exp(-dt*16));cam.fieldOfView=Mathf.Lerp(cam.fieldOfView,camMode==4?74:72,1-Mathf.Exp(-dt*10));cam.nearClipPlane=camMode==4?.12f:.18f;motor.SetLowDetail(false);camYaw=car.eulerAngles.y;return;
            }
            cam.nearClipPlane=.15f;motor.SetLowDetail(qualityLevel==0&&camMode==1);
            if(camMode==2){orbit+=dt*.08f;float a=car.eulerAngles.y*Mathf.Deg2Rad+Mathf.PI*.62f+Mathf.Sin(orbit)*.9f+yaw,r=10.5f*1.15f*st.Zoom;target=p+new Vector3(Mathf.Sin(a)*r,(2.4f+st.Up+Mathf.Sin(pitch)*r*.6f)*1.15f,Mathf.Cos(a)*r);look=p+Vector3.up*(1.265f+st.Up*.4f);fov=50;}
            else{camYaw=Mathf.LerpAngle(camYaw,car.eulerAngles.y,Mathf.Clamp01(dt*3.2f));bool far=camMode==1;float distance=(far?15:8.8f)*1.15f*st.Zoom;float originalPitch=Mathf.Atan2(far?7:3.6f,far?15:8.8f);float ang=Mathf.Clamp(originalPitch+pitch,-.2f,1.45f);float r=distance*Mathf.Cos(ang)/Mathf.Cos(originalPitch),h=Mathf.Sqrt(Mathf.Pow(far?15:8.8f,2)+Mathf.Pow(far?7:3.6f,2))*1.15f*st.Zoom*Mathf.Sin(ang)+st.Up;
                float direction=(camYaw+st.Yaw)*Mathf.Deg2Rad;Vector3 shift=new Vector3(Mathf.Cos(direction)*st.Side,0,-Mathf.Sin(direction)*st.Side);target=p+new Vector3(-Mathf.Sin(direction)*r,h,-Mathf.Cos(direction)*r)+shift;look=p+levelForward*3+Vector3.up*(1.725f+st.Up*.5f)+shift;fov=58+Mathf.Min(Mathf.Abs(motor.Speed),36)*.33f;}
            target=SafeCamera(look,target);float f=1-Mathf.Exp(-dt*(camMode==2?3:5));cam.transform.position=SafeCamera(look,Vector3.Lerp(cam.transform.position,target,f));
            if((look-cam.transform.position).sqrMagnitude>1)cam.transform.rotation=Quaternion.Slerp(cam.transform.rotation,Quaternion.LookRotation(look-cam.transform.position),f);cam.fieldOfView=Mathf.Lerp(cam.fieldOfView,fov,f);
        }
        static void HudFill(Rect r,Color c){Color old=GUI.color;GUI.color=c;GUI.DrawTexture(r,Texture2D.whiteTexture);GUI.color=old;}
        void DrawTelemetry(){
            Rect safe=DrivingUI.SafeRect();float h=safe.height,w=safe.width,x=safe.x+h*.022f,y=safe.y+h*.022f,pw=Mathf.Min(w*.29f,h*.60f),ph=h*.205f;
            if(speedStyle==null){
                speedStyle=new GUIStyle(GUI.skin.label){fontStyle=FontStyle.Bold,normal={textColor=HudSkin.Text},alignment=TextAnchor.MiddleLeft};
                hudSmall=new GUIStyle(GUI.skin.label){normal={textColor=HudSkin.Muted},alignment=TextAnchor.MiddleLeft};
                hudGear=new GUIStyle(GUI.skin.label){fontStyle=FontStyle.Bold,normal={textColor=new Color(.16f,.46f,.34f)},alignment=TextAnchor.MiddleCenter};
            }
            speedStyle.fontSize=Mathf.RoundToInt(h*.072f);hudSmall.fontSize=Mathf.Max(12,Mathf.RoundToInt(h*.024f));hudGear.fontSize=Mathf.RoundToInt(h*.049f);
            HudSkin.DrawCard(new Rect(x,y,pw,ph));
            HudFill(new Rect(x+h*.009f,y+h*.016f,h*.004f,ph-h*.032f),new Color(.27f,.61f,.48f,.95f));
            Rect big=new Rect(x+h*.016f,y+h*.006f,pw*.56f,h*.095f);
            GUI.Label(big,Mathf.RoundToInt(Mathf.Abs(motor.Speed)*(ui.Mph?2.23694f:3.6f)).ToString("0"),speedStyle);
            GUI.Label(new Rect(x+pw*.46f,y+h*.046f,pw*.29f,h*.036f),ui.Mph?"mph":"km/h",hudSmall);
            var gearChip=new Rect(x+pw*.77f,y+h*.016f,pw*.17f,h*.075f);HudSkin.DrawCard(gearChip);GUI.Label(gearChip,motor.GearLabel,hudGear);
            float bx=x+h*.016f,by=y+h*.105f,bw=pw-h*.032f,bh=h*.009f;
            float rev=Mathf.Clamp01(motor.EngineRpm/5000);HudSkin.Meter(new Rect(bx,by,bw,bh),rev,rev>.83f?new Color(.95f,.45f,.24f):new Color(.27f,.61f,.48f));
            string info=(ui.Fps?fps.ToString("0")+" FPS  •  ":"")+"POI "+found+"/"+data.places.Length+"  •  $"+coins;
            GUI.Label(new Rect(bx,y+h*.12f,bw,h*.033f),info,hudSmall);
            string surface=!motor.Ready?"Loading terrain…":Time.unscaledTime<statusUntil?status:motor.SurfaceName+" • "+motor.GroundedWheels+"/4 • "+(odometer/1000).ToString("0.0")+" km";
            GUI.Label(new Rect(bx,y+h*.155f,bw,h*.04f),surface,hudSmall);
        }
        void OnGUI(){
            if(!motor||NativeUpdateGate.IsBlocked)return;Layout();
            if(ui.Page==DrivingUI.Panel.MainMenu){ui.MainMenu(coins,()=>ui.Page=DrivingUI.Panel.Drive,()=>{if(Mathf.Abs(motor.Speed)<1){mainGarage=true;ui.Page=DrivingUI.Panel.Drive;garage.Open();}},()=>{SaveProgress();Application.Quit();});return;}
            if(ui.Page==DrivingUI.Panel.Help){ui.HelpMenu();return;}
            if(ui.Page==DrivingUI.Panel.Pause){ui.PauseMenu(()=>ui.Page=DrivingUI.Panel.Drive,SaveProgress,()=>{ui.Page=DrivingUI.Panel.Drive;navigation.Open();},()=>{if(Mathf.Abs(motor.Speed)<1){ui.Page=DrivingUI.Panel.Drive;garage.Open();}},()=>{SaveProgress();Application.Quit();},()=>{SaveProgress();ui.Page=DrivingUI.Panel.MainMenu;});return;}
            if(ui.Page==DrivingUI.Panel.Settings){ui.SettingsMenu(SetQuality,ApplySettings);return;}
            if(ui.Page==DrivingUI.Panel.Layout){ui.LayoutMenu();return;}
            if(ui.Page==DrivingUI.Panel.Environment){ui.EnvironmentMenu(ApplySettings);return;}
if(garage&&garage.IsOpen){garage.Draw(coins);return;}if(navigation&&navigation.IsOpen){navigation.GUIOverlay();return;}if(button==null){button=new GUIStyle(GUI.skin.button);label=new GUIStyle(GUI.skin.label){normal={textColor=Color.white}};}
            button.fontSize=Mathf.RoundToInt(Mathf.Min(Screen.width,Screen.height)*.039f);label.fontSize=Mathf.RoundToInt(button.fontSize*.9f);
            DrawTelemetry();
            if(wheelImage){var oldMatrix=GUI.matrix;var oldColor=GUI.color;GUI.color=new Color(1,1,1,wheelFinger==-1?.72f:.98f);GUIUtility.RotateAroundPivot(wheelAngle,wheelRect.center);GUI.DrawTexture(wheelRect,wheelImage,ScaleMode.ScaleToFit,true);GUI.matrix=oldMatrix;GUI.color=oldColor;}else GUI.Box(wheelRect,"STEER",button);
            Pedal(gas,"GAS",pedalGas,new Color(.2f,.7f,.4f,.75f));Pedal(brake,"BRAKE",pedalBrake,new Color(.8f,.25f,.2f,.75f));GearSelector();
            if(ui.Icon(pauseButton,0,"Pause")){ui.Page=DrivingUI.Panel.Pause;ClearPointers();}
            if(ui.Icon(view,1,"Camera")){gestures.Save();camMode=(camMode+1)%5;status=new[]{"Close camera","Far camera","Cinema camera","Hood camera","Driver camera"}[camMode];statusUntil=Time.unscaledTime+2;}
            if(ui.Icon(reset,2,"Rescue"))Rescue();
            if(ui.Icon(keyButton,3,"Engine",motor.EngineOn))motor.ToggleEngine();
            if(ui.Icon(lightButton,4,"Lights",motor.LightsOn))motor.ToggleLights();
            if(ui.Icon(hornButton,5,"Horn"))motor.Horn();if(wipers&&wipers.Available&&ui.Icon(wiperButton,6,"Wiper",wipers.Mode!=2))wipers.Cycle();
            if(navigation)navigation.GUIOverlay();
        }
    }
}

