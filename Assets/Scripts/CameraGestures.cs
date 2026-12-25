using System.Collections.Generic;
using UnityEngine;
namespace AmiriOffroad.Native {
    // Original five modes remember independent yaw, pitch, zoom, height and lateral offset.
    // Only touches that start in the camera area are captured (driving buttons stay responsive).
    public sealed class CameraGestures {
        public sealed class State {public float Yaw,Pitch,Zoom=1,Up,Side;}
        readonly State[] states=new State[5];readonly Dictionary<int,Vector2> active=new();
        readonly List<int> ids=new();float previousPinch;Vector2 previousMid;int previousMode=-1,pinchA=-1,pinchB=-1;bool dirty;float saveAt,tapAt=-10;Vector2 tapPoint;readonly Dictionary<int,Vector2> startPoints=new();readonly Dictionary<int,float> startTimes=new();
        const string Prefix="amiri.native.camera.";
        bool mouseActive;Vector2 mousePrevious;
        public bool Dragging=>active.Count>0||mouseActive;
        public CameraGestures(){for(int i=0;i<states.Length;i++){string p=Prefix+i+".";states[i]=new State{Yaw=PlayerPrefs.GetFloat(p+"yaw",0),Pitch=PlayerPrefs.GetFloat(p+"pitch",0),Zoom=PlayerPrefs.GetFloat(p+"zoom",1),Up=PlayerPrefs.GetFloat(p+"up",0),Side=PlayerPrefs.GetFloat(p+"side",0)};}}
        public State Get(int mode)=>states[Mathf.Clamp(mode,0,4)];
        public void Save(){if(!dirty)return;dirty=false;for(int i=0;i<states.Length;i++){string p=Prefix+i+".";var s=states[i];PlayerPrefs.SetFloat(p+"yaw",s.Yaw);PlayerPrefs.SetFloat(p+"pitch",s.Pitch);PlayerPrefs.SetFloat(p+"zoom",s.Zoom);PlayerPrefs.SetFloat(p+"up",s.Up);PlayerPrefs.SetFloat(p+"side",s.Side);}PlayerPrefs.Save();}
        public void ResetMode(int mode){states[Mathf.Clamp(mode,0,4)]=new State();dirty=true;saveAt=Time.unscaledTime+.4f;}
        public void SaveIfDue(){if(dirty&&Time.unscaledTime>=saveAt)Save();}
        void Changed(){dirty=true;saveAt=Time.unscaledTime+.4f;}
        public void Cancel(){active.Clear();ids.Clear();startPoints.Clear();startTimes.Clear();previousPinch=0;pinchA=pinchB=-1;tapAt=-10;mouseActive=false;}
        static Vector2 GuiPos(Vector2 p)=>new(p.x,Screen.height-p.y);
        static bool Allowed(Vector2 p,DrivingUI ui)=>p.x>=0&&p.x<Screen.width&&p.y>=0&&p.y<Screen.height&&!ui.IsControlPoint(p);
        // Port of the browser version's index.html camera-by-hand block.
        // Browser units are radians and CSS pixels; state retains degrees for Unity.
        static float PixelScale=>900f/Mathf.Max(1,Screen.width);
        static void Limit(State s,int mode){
            s.Yaw=Mathf.Repeat(s.Yaw+180,360)-180;
            s.Pitch=Mathf.Clamp(s.Pitch,-.9f*Mathf.Rad2Deg,.9f*Mathf.Rad2Deg);
            s.Zoom=Mathf.Clamp(s.Zoom,mode>=3?.3f:.35f,mode>=3?1.7f:2.6f);
            s.Up=Mathf.Clamp(s.Up,mode>=3?-1:-2,mode>=3?1:4);
            s.Side=Mathf.Clamp(s.Side,mode>=3?-1:-4,mode>=3?1:4);
        }
        void Drag(State state,int mode,Vector2 diff,bool pan=false){
            if(diff.sqrMagnitude<.0001f)return;Changed();
            if(pan){state.Side-=diff.x*.01f*PixelScale;state.Up+=diff.y*.01f*PixelScale;}
            else {
                state.Yaw-=diff.x*.006f*PixelScale*Mathf.Rad2Deg;
                state.Pitch+=diff.y*.004f*PixelScale*Mathf.Rad2Deg*(mode>=3?-1:1);
            }
            Limit(state,mode);
        }
        public void Update(int mode,DrivingUI ui){
            if(mode!=previousMode){Cancel();previousMode=mode;}
#if ENABLE_LEGACY_INPUT_MANAGER
            var state=Get(mode);Limit(state,mode);ids.Clear();
            for(int i=0;i<Input.touchCount;i++){var t=Input.GetTouch(i);var p=GuiPos(t.position);
                if(t.phase==TouchPhase.Began&&Allowed(p,ui)){active[t.fingerId]=p;startPoints[t.fingerId]=p;startTimes[t.fingerId]=Time.unscaledTime;}
                if(t.phase==TouchPhase.Ended||t.phase==TouchPhase.Canceled){
                    if(active.Remove(t.fingerId)){
                        bool tap=t.phase==TouchPhase.Ended&&startTimes.TryGetValue(t.fingerId,out var start)&&Time.unscaledTime-start<.24f&&startPoints.TryGetValue(t.fingerId,out var origin)&&Vector2.Distance(origin,p)<Screen.height*.025f&&pinchA==-1;
                        if(tap){if(Time.unscaledTime-tapAt<.32f&&Vector2.Distance(tapPoint,p)<Screen.height*.09f){ResetMode(mode);tapAt=-10;}else{tapAt=Time.unscaledTime;tapPoint=p;}}
                    }
                    startPoints.Remove(t.fingerId);startTimes.Remove(t.fingerId);continue;
                }
                if(active.ContainsKey(t.fingerId))ids.Add(t.fingerId);
            }
            if(ids.Count>=2){
                Touch a=default,b=default;
                for(int i=0;i<Input.touchCount;i++){var t=Input.GetTouch(i);if(t.fingerId==ids[0])a=t;if(t.fingerId==ids[1])b=t;}
                Vector2 ap=GuiPos(a.position),bp=GuiPos(b.position),mid=(ap+bp)*.5f;float d=Vector2.Distance(ap,bp);
                if(pinchA!=a.fingerId||pinchB!=b.fingerId){previousPinch=0;pinchA=a.fingerId;pinchB=b.fingerId;}
                if(previousPinch>0){Changed();state.Zoom*=previousPinch/Mathf.Max(20,d);Vector2 shift=(mid-previousMid)*PixelScale;state.Side-=shift.x*.01f;state.Up+=shift.y*.01f;Limit(state,mode);}
                previousPinch=d;previousMid=mid;active[a.fingerId]=ap;active[b.fingerId]=bp;return;
            }
            if(ids.Count==1){
                for(int i=0;i<Input.touchCount;i++){var t=Input.GetTouch(i);if(t.fingerId!=ids[0])continue;Vector2 p=GuiPos(t.position),diff=p-active[t.fingerId];active[t.fingerId]=p;if(previousPinch>0){previousPinch=0;pinchA=pinchB=-1;return;}Drag(state,mode,diff);return;}
            }
            previousPinch=0;pinchA=pinchB=-1;if(Input.touchCount==0&&active.Count>0)Cancel();
            // Editor/desktop testing uses the same camera gesture, never a
            // separate sensitivity scale. Touch controls remain independent.
            if(Input.touchCount==0){
                Vector2 mp=GuiPos(Input.mousePosition);
                if((Input.GetMouseButtonDown(0)||Input.GetMouseButtonDown(1))&&Allowed(mp,ui)){mouseActive=true;mousePrevious=mp;}
                if(mouseActive&&(Input.GetMouseButton(0)||Input.GetMouseButton(1))){Drag(state,mode,mp-mousePrevious,Input.GetMouseButton(1)||Input.GetKey(KeyCode.LeftShift)||Input.GetKey(KeyCode.RightShift));mousePrevious=mp;}
                if(!Input.GetMouseButton(0)&&!Input.GetMouseButton(1))mouseActive=false;
                float wheel=Input.mouseScrollDelta.y;if(Mathf.Abs(wheel)>.001f&&Allowed(mp,ui)){state.Zoom*=1-Mathf.Sign(wheel)*.08f;Limit(state,mode);Changed();}
            }else mouseActive=false;
#endif
        }
    }
}
