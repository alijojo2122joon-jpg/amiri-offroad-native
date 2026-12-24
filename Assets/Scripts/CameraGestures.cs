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
        public CameraGestures(){for(int i=0;i<states.Length;i++){string p=Prefix+i+".";states[i]=new State{Yaw=PlayerPrefs.GetFloat(p+"yaw",0),Pitch=Mathf.Clamp(PlayerPrefs.GetFloat(p+"pitch",0),-65,65),Zoom=Mathf.Clamp(PlayerPrefs.GetFloat(p+"zoom",1),.55f,2.2f),Up=Mathf.Clamp(PlayerPrefs.GetFloat(p+"up",0),-2,3),Side=Mathf.Clamp(PlayerPrefs.GetFloat(p+"side",0),-3,3)};}}
        public State Get(int mode)=>states[Mathf.Clamp(mode,0,4)];
        public void Save(){if(!dirty)return;dirty=false;for(int i=0;i<states.Length;i++){string p=Prefix+i+".";var s=states[i];PlayerPrefs.SetFloat(p+"yaw",s.Yaw);PlayerPrefs.SetFloat(p+"pitch",s.Pitch);PlayerPrefs.SetFloat(p+"zoom",s.Zoom);PlayerPrefs.SetFloat(p+"up",s.Up);PlayerPrefs.SetFloat(p+"side",s.Side);}PlayerPrefs.Save();}
        public void ResetMode(int mode){states[Mathf.Clamp(mode,0,4)]=new State();dirty=true;saveAt=Time.unscaledTime+1.2f;}
        public void SaveIfDue(){if(dirty&&Time.unscaledTime>=saveAt)Save();}
        void Changed(){dirty=true;saveAt=Time.unscaledTime+1.2f;}
        public void Cancel(){active.Clear();ids.Clear();startPoints.Clear();startTimes.Clear();previousPinch=0;pinchA=pinchB=-1;tapAt=-10;}
        static Vector2 GuiPos(Vector2 p)=>new(p.x,Screen.height-p.y);
        static bool Allowed(Vector2 p,DrivingUI ui)=>p.x>Screen.width*.22f&&p.x<Screen.width*.78f&&p.y>Screen.height*.21f&&p.y<Screen.height*.85f&&!ui.IsControlPoint(p);
        public void Update(int mode,DrivingUI ui){
            if(mode!=previousMode){Cancel();previousMode=mode;}
#if ENABLE_LEGACY_INPUT_MANAGER
            var state=Get(mode);ids.Clear();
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
                if(previousPinch>8&&d>8){Changed();state.Zoom=Mathf.Clamp(state.Zoom*previousPinch/d,.55f,2.2f);Vector2 shift=(mid-previousMid)/Mathf.Max(1,Screen.height);state.Side=Mathf.Clamp(state.Side-shift.x*4,-3,3);state.Up=Mathf.Clamp(state.Up+shift.y*4,-2,3);}
                previousPinch=d;previousMid=mid;active[a.fingerId]=ap;active[b.fingerId]=bp;return;
            }
            if(ids.Count==1){
                for(int i=0;i<Input.touchCount;i++){var t=Input.GetTouch(i);if(t.fingerId!=ids[0])continue;Vector2 p=GuiPos(t.position),diff=p-active[t.fingerId];active[t.fingerId]=p;if(previousPinch>0){previousPinch=0;pinchA=pinchB=-1;return;}if(diff.sqrMagnitude>.01f)Changed();state.Yaw=Mathf.Repeat(state.Yaw-diff.x*.16f+180,360)-180;state.Pitch=Mathf.Clamp(state.Pitch+diff.y*.13f,-65,65);return;}
            }
            previousPinch=0;pinchA=pinchB=-1;if(Input.touchCount==0&&active.Count>0)Cancel();
#endif
        }
    }
}
