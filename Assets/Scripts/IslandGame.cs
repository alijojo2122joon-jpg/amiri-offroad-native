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
        Vector3 spawn; float camYaw; int camMode,found,coins; IslandLandmarks landmarks; IslandNavigation navigation; float saveAt; float odometer; Vector3 lastSavePoint; float fps,frameAverage; bool[] discovered;
        Rect left,right,gas,brake,gear,view,reset,quality; int qualityLevel=1; bool autoQuality=true; float autoAt=15;
        string status=""; float statusUntil; GUIStyle button, label;
        Material terrainMat,roadMat;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot(){NativeUpdateGate.CheckThenLaunch(Launch);}
        static void Launch(){if(FindAnyObjectByType<IslandGame>()==null)new GameObject("Amiri Offroad | Island prototype").AddComponent<IslandGame>();}
        void Start(){
            Application.targetFrameRate=60; QualitySettings.vSyncCount=0;Time.fixedDeltaTime=1f/50;
            Screen.sleepTimeout=SleepTimeout.NeverSleep;
            var source=Resources.Load<TextAsset>("Worlds/island");var places=Resources.Load<TextAsset>("Worlds/island_places");
            if(!source||!places){Debug.LogError("Island resources missing");enabled=false;return;}
            map=new MapData(source.bytes);data=JsonUtility.FromJson<Places>(places.text);discovered=new bool[data.places.Length];
            for(int i=0;i<discovered.Length;i++){discovered[i]=i==0||PlayerPrefs.GetInt("amiri.native.island.poi."+i,0)!=0;if(discovered[i])found++;}coins=Mathf.Max(0,(found-1)*1500);
            terrainMat=Resources.Load<Material>("Materials/Terrain");roadMat=Resources.Load<Material>("Materials/Road");water=Resources.Load<Material>("Materials/Water");
            if(!terrainMat||!roadMat||!water){Debug.LogError("Run Amiri Offroad > Prepare test project in Unity Editor");enabled=false;return;}
            var sun=new GameObject("Sun").AddComponent<Light>();sun.type=LightType.Directional;sun.intensity=1.15f;sun.shadows=LightShadows.None;sun.transform.rotation=Quaternion.Euler(48,-38,0);
            RenderSettings.ambientLight=new Color(.53f,.60f,.68f);RenderSettings.fog=true;RenderSettings.fogColor=new Color(.61f,.72f,.80f);RenderSettings.fogMode=FogMode.Linear;RenderSettings.fogStartDistance=260;RenderSettings.fogEndDistance=630;
            cam=new GameObject("Driving camera").AddComponent<Camera>();cam.nearClipPlane=.15f;cam.farClipPlane=700;cam.fieldOfView=62;cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=RenderSettings.fogColor;cam.gameObject.AddComponent<AudioListener>();cam.tag="MainCamera";
            stream=new GameObject("Native terrain streaming").AddComponent<TerrainStream>();stream.Init(map,terrainMat,roadMat);
            spawn=data.places[0].Position;spawn.y=map.Ground(spawn.x,spawn.z)+.14f;
            var model=Resources.Load<GameObject>("CarModels/CruiserMid");if(!model){Debug.LogError("Original car model missing");enabled=false;return;}
            motor=new GameObject("Player Cruiser").AddComponent<VehicleMotor>();motor.Init(map,stream,spawn,model,Resources.Load<GameObject>("CarModels/CruiserLow"));stream.Viewer=motor.transform;motor.WaterLevel=GetWaterLevel;
            RestoreProgress();
            cam.transform.position=motor.transform.position+new Vector3(0,4,-9);cam.transform.LookAt(motor.transform.position+Vector3.up);
            MakeWater(0,0,5600,5600,0,0,"Sea");
            foreach(var l in data.lakes)MakeWater(l.x,l.z,l.a*1.06f,l.b*1.06f,l.angle,l.level,"Lake");
            ApplyQuality(1);
            landmarks=new GameObject("Island landmarks").AddComponent<IslandLandmarks>();landmarks.Init(data.places,map,motor.transform,discovered,roadMat);navigation=new GameObject("Island navigation").AddComponent<IslandNavigation>();navigation.Init(data.places,motor.transform,discovered);lastSavePoint=motor.transform.position;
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
        void ApplyQuality(int q){qualityLevel=q;motor.SetLowDetail(q==0);stream.Radius=q==0?2:3;stream.ForceRefresh();cam.farClipPlane=q==0?490:700;
            RenderSettings.fogStartDistance=q==0?190:260;RenderSettings.fogEndDistance=q==0?430:630;
            if(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp){urp.renderScale=q==0?.75f:q==1?.88f:1f;}}
        void Layout(){float w=Screen.width,h=Screen.height,s=Mathf.Min(w,h)*.21f,m=s*.15f;
            left=new Rect(m,h-s-m,s,s);right=new Rect(m+s*1.1f,h-s-m,s,s);
            brake=new Rect(w-2.1f*s-m,h-s-m,s,s);gas=new Rect(w-s-m,h-s-m,s,s);
            gear=new Rect(w-s-m,h-2.1f*s-m,s,s*.8f);view=new Rect(w-s-m,m,s,s*.6f);
            reset=new Rect(w-2.1f*s-m,m,s,s*.6f);quality=new Rect(w-3.2f*s-m,m,s,s*.6f);
        }
        void RestoreProgress(){
            odometer=PlayerPrefs.GetFloat("amiri.native.island.odo",0);
            if(PlayerPrefs.GetInt("amiri.native.island.resume",0)==0)return;
            float x=PlayerPrefs.GetFloat("amiri.native.island.x",spawn.x),z=PlayerPrefs.GetFloat("amiri.native.island.z",spawn.z),yaw=PlayerPrefs.GetFloat("amiri.native.island.yaw",0);
            if(float.IsFinite(x)&&float.IsFinite(z)&&float.IsFinite(yaw)&&map.Contains(x,z)&&map.Ground(x,z)>GetWaterLevel(x,z)+.2f&&map.GroundNormal(x,z).y>.6f)motor.ResetAt(new Vector3(x,map.Ground(x,z)+.1f,z),yaw);
        }
        void SaveProgress(){
            if(!motor||!motor.Ready)return;Vector3 p=motor.transform.position;
            if(!map.Contains(p.x,p.z)||p.y<map.Ground(p.x,p.z)-.2f||map.Ground(p.x,p.z)<GetWaterLevel(p.x,p.z)+.2f||map.GroundNormal(p.x,p.z).y<.6f)return;
            PlayerPrefs.SetFloat("amiri.native.island.x",p.x);PlayerPrefs.SetFloat("amiri.native.island.z",p.z);PlayerPrefs.SetFloat("amiri.native.island.yaw",motor.transform.eulerAngles.y);PlayerPrefs.SetFloat("amiri.native.island.odo",odometer);PlayerPrefs.SetInt("amiri.native.island.resume",1);PlayerPrefs.Save();
        }
        void OnApplicationPause(bool paused){if(paused)SaveProgress();}
        void OnApplicationQuit(){SaveProgress();}
        void Update(){
            if(!motor)return;if(NativeUpdateGate.IsBlocked){motor.Throttle=0;motor.Steering=0;motor.Brake=1;return;}Layout();Vector3 current=motor.transform.position;if(motor.Ready&&Vector3.Distance(lastSavePoint,current)<5)odometer+=Vector3.Distance(lastSavePoint,current);lastSavePoint=current;
            if(Time.unscaledTime>=saveAt){saveAt=Time.unscaledTime+10;SaveProgress();}
            if(navigation!=null&&navigation.IsOpen){motor.Throttle=0;motor.Steering=0;motor.Brake=1;return;}
            float throttle=0,steer=0,stop=0;
            #if ENABLE_LEGACY_INPUT_MANAGER
            if(Input.GetKey(KeyCode.W)||Input.GetKey(KeyCode.UpArrow))throttle=1;
            if(Input.GetKey(KeyCode.S)||Input.GetKey(KeyCode.DownArrow)||Input.GetKey(KeyCode.Space))stop=1;
            if(Input.GetKey(KeyCode.A)||Input.GetKey(KeyCode.LeftArrow))steer=-1;
            if(Input.GetKey(KeyCode.D)||Input.GetKey(KeyCode.RightArrow))steer=1;
            if(Input.GetKeyDown(KeyCode.R))ToggleGear();
            for(int i=0;i<Input.touchCount;i++){Touch touch=Input.GetTouch(i);if(touch.phase==TouchPhase.Canceled||touch.phase==TouchPhase.Ended)continue;ReadPointer(new Vector2(touch.position.x,Screen.height-touch.position.y),ref throttle,ref steer,ref stop);}
            if(Input.touchCount==0&&Input.GetMouseButton(0))ReadPointer(new Vector2(Input.mousePosition.x,Screen.height-Input.mousePosition.y),ref throttle,ref steer,ref stop);
            #endif
            motor.Throttle=throttle;motor.Steering=steer;motor.Brake=stop;
            frameAverage=Mathf.Lerp(frameAverage,Time.unscaledDeltaTime,.04f);fps=1/Mathf.Max(.001f,frameAverage);
            if(autoQuality&&motor.Ready&&Time.unscaledTime>autoAt){
                autoAt=Time.unscaledTime+15;
                if(fps<30&&qualityLevel>0)ApplyQuality(qualityLevel-1);
                else if(fps>52&&qualityLevel<1)ApplyQuality(qualityLevel+1);
            }
            for(int i=0;i<data.places.Length;i++){if(discovered[i])continue;Vector3 delta=motor.transform.position-data.places[i].Position;if(delta.x*delta.x+delta.z*delta.z<26*26){discovered[i]=true;found++;coins+=1500;if(landmarks)landmarks.RefreshVisibility();status="+1500  |  Discovered "+found+" / "+data.places.Length;statusUntil=Time.unscaledTime+4;PlayerPrefs.SetInt("amiri.native.island.poi."+i,1);PlayerPrefs.Save();}}
        }
        void ReadPointer(Vector2 p,ref float throttle,ref float steer,ref float stop){if(left.Contains(p))steer=-1;if(right.Contains(p))steer=1;if(gas.Contains(p))throttle=1;if(brake.Contains(p))stop=1;}
        void ToggleGear(){if(Mathf.Abs(motor.Speed)>1)return;motor.Gear=motor.Gear==1?-1:1;}
        void LateUpdate(){
            if(!motor||!cam)return;
            var t=motor.transform;var p=t.position;
            Vector3 target=camMode==0?p-t.forward*8+Vector3.up*3.8f:p+t.forward*.9f+Vector3.up*1.8f;
            target.y=Mathf.Max(target.y,map.Ground(target.x,target.z)+.65f);
            float f=1-Mathf.Exp(-Time.unscaledDeltaTime*6);cam.transform.position=Vector3.Lerp(cam.transform.position,target,f);
            Vector3 focus=camMode==0?p+t.forward*5+Vector3.up*.9f:p+t.forward*30+Vector3.up*1.4f;
            if((focus-cam.transform.position).sqrMagnitude>1)cam.transform.rotation=Quaternion.Slerp(cam.transform.rotation,Quaternion.LookRotation(focus-cam.transform.position),f);
        }
        void OnGUI(){
            if(!motor||NativeUpdateGate.IsBlocked)return;Layout();if(navigation!=null&&navigation.IsOpen){navigation.GUIOverlay();return;}if(button==null){button=new GUIStyle(GUI.skin.button);label=new GUIStyle(GUI.skin.label){normal={textColor=Color.white}};}
            button.fontSize=Mathf.RoundToInt(Mathf.Min(Screen.width,Screen.height)*.039f);label.fontSize=Mathf.RoundToInt(button.fontSize*.9f);
            GUI.Box(new Rect(10,10,Screen.width*.38f,button.fontSize*4.3f),"");
            GUI.Label(new Rect(18,15,Screen.width*.38f,button.fontSize*1.2f),$"ISLAND  •  {Mathf.RoundToInt(Mathf.Abs(motor.Speed)*3.6f)} km/h",label);
            GUI.Label(new Rect(18,15+button.fontSize*1.3f,Screen.width*.38f,button.fontSize*1.2f),$"{fps:0} FPS   |   POI {found}/{data.places.Length}   |   $ {coins}",label);
            GUI.Label(new Rect(18,15+button.fontSize*2.6f,Screen.width*.38f,button.fontSize*1.2f),!motor.Ready?"Loading terrain...":Time.unscaledTime<statusUntil?status:motor.SurfaceName+"  |  "+motor.GroundedWheels+"/4 wheels  |  "+(odometer/1000).ToString("0.0")+" km",label);
            GUI.Box(left,"LEFT",button);GUI.Box(right,"RIGHT",button);GUI.Box(gas,"GAS",button);GUI.Box(brake,"BRAKE",button);
            if(GUI.Button(gear,motor.Gear==1?"D":"R",button))ToggleGear();
            if(GUI.Button(view,"CAM",button))camMode=1-camMode;
            if(GUI.Button(reset,"RESET",button)){motor.ResetAt(spawn);lastSavePoint=spawn;stream.ForceRefresh();PlayerPrefs.SetInt("amiri.native.island.resume",0);PlayerPrefs.Save();}
            if(GUI.Button(quality,autoQuality?"AUTO":qualityLevel==0?"LOW":qualityLevel==1?"MED":"HIGH",button)){
                if(autoQuality){autoQuality=false;ApplyQuality(0);}
                else if(qualityLevel==2){autoQuality=true;ApplyQuality(1);}
                else ApplyQuality(qualityLevel+1);
            }
            if(navigation)navigation.GUIOverlay();
        }
    }
}
