using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
namespace AmiriOffroad.Native {
    // Original trails are sampled into a sparse connected graph offline. No map/network API.
    public sealed class IslandNavigation : MonoBehaviour {
        Vector2[] nodes;List<int>[] edges;IslandGame.Place[] places;Transform player;bool[] found;
        Texture2D mapTexture,placeNames;Action<int> fastTravel;Vector2 center=new(.5f,.5f);float span=1;Rect fullRect;int panFinger=-1;Vector2 panLast;float pinchLast;bool wasPinch,dragging;float suppressUntil;Color32[] originalPixels,drawPixels;int size;List<int> route;int selected=-1;float nextReroute;Vector2 lastRouteAt;
        float distance;bool hasPath;GUIStyle markerStyle,mapLabel;
        static readonly string[] Names={"Beach Camp","Lighthouse","Palm Beach","Mirror Lake","Wind Hill","Hunter Cabin","East Rocks","Pine Lake","Dark Forest","Mountain Shelter","Snow Peak","Frozen Lake","Northern Cape","Old Mine","West Bay"};
        const float Origin=-2800,Extent=5600;
        public bool IsOpen {get;private set;}
        public void Open(){if(mapTexture){IsOpen=true;center=new Vector2(.5f,.5f);span=1;}}
        public void Init(IslandGame.Place[] pois,Transform target,bool[] discovered,Action<int> travel){
            fastTravel=travel;placeNames=Resources.Load<Texture2D>("HUD/PlaceNames");
            places=pois;player=target;found=discovered;
            var graph=Resources.Load<TextAsset>("Worlds/island_navigation");var map=Resources.Load<TextAsset>("Worlds/island_minimap");if(!graph||!map){Debug.LogWarning("Navigation data absent");return;}
            using(var r=new BinaryReader(new MemoryStream(graph.bytes,false))){
                if(new string(r.ReadChars(4))!="AON1")throw new InvalidDataException("Invalid navigation graph");
                int n=r.ReadInt32(),m=r.ReadInt32();if(n<1||n>100000||m<1||m>200000||graph.bytes.Length!=12+n*8+m*8)throw new InvalidDataException("Incomplete graph");
                nodes=new Vector2[n];edges=new List<int>[n];for(int i=0;i<n;i++){nodes[i]=new Vector2(r.ReadSingle(),r.ReadSingle());edges[i]=new List<int>(4);}
                for(int i=0;i<m;i++){int a=r.ReadInt32(),b=r.ReadInt32();if(a<0||a>=n||b<0||b>=n)throw new InvalidDataException("Bad edge");edges[a].Add(b);edges[b].Add(a);}
            }
            mapTexture=new Texture2D(2,2,TextureFormat.RGBA32,false);
            if(!mapTexture.LoadImage(map.bytes,false)||mapTexture.width!=mapTexture.height||mapTexture.width>1024){Destroy(mapTexture);mapTexture=null;return;}
            mapTexture.wrapMode=TextureWrapMode.Clamp;mapTexture.filterMode=FilterMode.Bilinear;size=mapTexture.width;
            originalPixels=mapTexture.GetPixels32();drawPixels=new Color32[originalPixels.Length];
            selected=PlayerPrefs.GetInt("amiri.native.nav.target",-1);if(selected>=0&&selected<places.Length)ReRoute();else selected=-1;
        }
        Vector2 AtPlayer()=>new(player.position.x,player.position.z);
        int Nearest(Vector2 world){int hit=0;float best=float.MaxValue;for(int n=0;n<nodes.Length;n++){float d=(nodes[n]-world).sqrMagnitude;if(d<best){best=d;hit=n;}}return hit;}
        void Update(){if(NativeUpdateGate.IsBlocked||mapTexture==null||player==null)return;if(IsOpen)HandleMapTouches();if(selected<0)return;
            if(Time.unscaledTime>=nextReroute){nextReroute=Time.unscaledTime+5;if((AtPlayer()-lastRouteAt).sqrMagnitude>80*80)ReRoute();}
        }
        static Vector2 GUIPos(Vector2 p)=>new(p.x,Screen.height-p.y);
        void ClampView(){center.x=Mathf.Clamp(center.x,span*.5f,1-span*.5f);center.y=Mathf.Clamp(center.y,span*.5f,1-span*.5f);}
        Rect ViewUV()=>new(center.x-span*.5f,center.y-span*.5f,span,span);
        void Zoom(float factor,Vector2 anchor){
            if(fullRect.width<=0)return;Vector2 ratio=new((anchor.x-fullRect.x)/fullRect.width,1-(anchor.y-fullRect.y)/fullRect.height);
            Vector2 fixedWorld=center+(ratio-new Vector2(.5f,.5f))*span;span=Mathf.Clamp(span/factor,.08f,1);center=fixedWorld-(ratio-new Vector2(.5f,.5f))*span;ClampView();
        }
        void HandleMapTouches(){
#if ENABLE_LEGACY_INPUT_MANAGER
            if(Input.touchCount>=2){var a=Input.GetTouch(0);var b=Input.GetTouch(1);Vector2 ap=GUIPos(a.position),bp=GUIPos(b.position);float d=Vector2.Distance(ap,bp);
                if(wasPinch&&pinchLast>8&&d>8)Zoom(d/pinchLast,(ap+bp)*.5f);else if(!fullRect.Contains(ap)||!fullRect.Contains(bp))return;
                wasPinch=true;pinchLast=d;panFinger=-1;dragging=true;suppressUntil=Time.unscaledTime+.18f;return;}
            if(Input.touchCount==1){var t=Input.GetTouch(0);Vector2 p=GUIPos(t.position);
                if(t.phase==TouchPhase.Ended||t.phase==TouchPhase.Canceled){panFinger=-1;wasPinch=false;if(dragging)suppressUntil=Time.unscaledTime+.18f;dragging=false;return;}
                if((t.phase==TouchPhase.Began||wasPinch)&&fullRect.Contains(p)){panFinger=t.fingerId;panLast=p;wasPinch=false;dragging=false;}
                if(t.fingerId==panFinger){Vector2 d=p-panLast;if(d.sqrMagnitude>4){center+=new Vector2(-d.x,d.y)*(span/fullRect.width);ClampView();dragging=true;suppressUntil=Time.unscaledTime+.18f;}panLast=p;}
                return;}
            panFinger=-1;wasPinch=false;dragging=false;
            float scroll=Input.mouseScrollDelta.y;if(Mathf.Abs(scroll)>.01f&&fullRect.Contains(GUIPos(Input.mousePosition)))Zoom(Mathf.Pow(1.3f,scroll),GUIPos(Input.mousePosition));
#endif
        }
        void DrawName(int i,Rect rect,bool dark=false){if(placeNames&&i>=0&&i<15){float x=(i%3)/3f,y=1-(i/3+1)/5f;Color old=GUI.color;if(dark)GUI.color=HudSkin.Text;GUI.DrawTextureWithTexCoords(rect,placeNames,new Rect(x,y,1/3f,1/5f),true);GUI.color=old;}else if(dark&&mapLabel!=null)GUI.Label(rect,i<Names.Length?Names[i]:$"Place {i+1}",mapLabel);else GUI.Label(rect,i<Names.Length?Names[i]:$"Place {i+1}");}
        sealed class MinHeap {
            readonly List<(int node,float score)> h=new();
            public int Count=>h.Count;
            public void Push(int node,float score){h.Add((node,score));int i=h.Count-1;while(i>0){int p=(i-1)/2;if(h[p].score<=score)break;h[i]=h[p];i=p;}h[i]=(node,score);}
            public (int node,float score) Pop(){var top=h[0];var end=h[h.Count-1];h.RemoveAt(h.Count-1);if(h.Count==0)return top;int i=0;
                while(i*2+1<h.Count){int c=i*2+1;if(c+1<h.Count&&h[c+1].score<h[c].score)c++;if(h[c].score>=end.score)break;h[i]=h[c];i=c;}h[i]=end;return top;}
        }
        void ReRoute(){
            if(nodes==null||selected<0||selected>=places.Length)return;Vector2 p=AtPlayer(),goal=new(places[selected].x,places[selected].z);lastRouteAt=p;
            int start=Nearest(p),end=Nearest(goal);int n=nodes.Length;float[] g=new float[n];int[] parent=new int[n];bool[] closed=new bool[n];
            for(int i=0;i<n;i++){g[i]=float.PositiveInfinity;parent[i]=-1;}g[start]=0;var q=new MinHeap();q.Push(start,(nodes[start]-nodes[end]).magnitude);
            while(q.Count>0){var item=q.Pop();int a=item.node;if(closed[a])continue;closed[a]=true;if(a==end)break;
                foreach(int b in edges[a]){if(closed[b])continue;float cost=g[a]+(nodes[a]-nodes[b]).magnitude;if(cost<g[b]){g[b]=cost;parent[b]=a;q.Push(b,cost+(nodes[b]-nodes[end]).magnitude);}}}
            route=new List<int>();hasPath=closed[end];distance=(p-goal).magnitude;if(hasPath){for(int v=end;v>=0;v=parent[v]){route.Add(v);if(v==start)break;}route.Reverse();distance=g[end]+(nodes[start]-p).magnitude+(goal-nodes[end]).magnitude;}
            RenderRoute();
        }
        Vector2Int Pix(Vector2 p)=>new(Mathf.Clamp(Mathf.RoundToInt((p.x-Origin)/Extent*(size-1)),0,size-1),Mathf.Clamp(Mathf.RoundToInt((p.y-Origin)/Extent*(size-1)),0,size-1));
        void DrawLine(Vector2 a,Vector2 b,Color32 color){var p=Pix(a);var q=Pix(b);int x=p.x,y=p.y,dx=Mathf.Abs(q.x-x),dy=-Mathf.Abs(q.y-y),sx=x<q.x?1:-1,sy=y<q.y?1:-1,err=dx+dy;
            while(true){for(int v=-1;v<=1;v++)for(int u=-1;u<=1;u++){int xx=x+u,yy=y+v;if(xx>=0&&yy>=0&&xx<size&&yy<size)drawPixels[yy*size+xx]=color;}if(x==q.x&&y==q.y)break;int e=2*err;if(e>=dy){err+=dy;x+=sx;}if(e<=dx){err+=dx;y+=sy;}}}
        void RenderRoute(){Array.Copy(originalPixels,drawPixels,originalPixels.Length);if(route!=null&&route.Count>1){var yellow=new Color32(255,188,53,255);for(int i=1;i<route.Count;i++)DrawLine(nodes[route[i-1]],nodes[route[i]],yellow);}mapTexture.SetPixels32(drawPixels);mapTexture.Apply(false,false);}
        void SetTarget(int i){selected=i;PlayerPrefs.SetInt("amiri.native.nav.target",i);if(i<0){route=null;hasPath=false;RenderRoute();}else ReRoute();PlayerPrefs.Save();}
        static float U(float a)=>Mathf.Clamp01((a-Origin)/Extent);
        Vector2 ScreenPoint(Rect rect,Vector2 p,Rect uv)=>new(rect.x+(U(p.x)-uv.x)/uv.width*rect.width,rect.y+(1-(U(p.y)-uv.y)/uv.height)*rect.height);
        void DrawMap(Rect rect,Rect uv,bool full){
            GUI.DrawTextureWithTexCoords(rect,mapTexture,uv,false);
            if(markerStyle==null){markerStyle=new GUIStyle(GUI.skin.box){alignment=TextAnchor.MiddleCenter};markerStyle.fontSize=Mathf.Max(10,Mathf.RoundToInt(Screen.height*.026f));}
            for(int i=0;i<places.Length;i++){Vector2 p=ScreenPoint(rect,new Vector2(places[i].x,places[i].z),uv);if(!rect.Contains(p))continue;
                float sz=full?Mathf.Max(25,Screen.height*.045f):12;var b=new Rect(p.x-sz*.5f,p.y-sz*.5f,sz,sz);Color c=GUI.color;GUI.color=i==selected?new Color(.3f,.8f,1):found[i]?new Color(.3f,1,.5f):new Color(1,.77f,.22f);
                if(full){if(GUI.Button(b,found[i]?"✓":"?",markerStyle)&&!dragging&&Time.unscaledTime>=suppressUntil)SetTarget(i);if(found[i]&&span<.45f)DrawName(i,new Rect(p.x-85,p.y-35,170,30));}else GUI.Box(b,"",markerStyle);GUI.color=c;}
            Vector2 car=ScreenPoint(rect,AtPlayer(),uv);if(rect.Contains(car)){
                float w=full?18:14;Color c=GUI.color;Matrix4x4 old=GUI.matrix;GUI.color=new Color(.16f,.85f,1,1);GUIUtility.RotateAroundPivot(player.eulerAngles.y,car);GUI.DrawTexture(new Rect(car.x-w*.3f,car.y-w*.6f,w*.6f,w*1.2f),Texture2D.whiteTexture);GUI.matrix=old;GUI.color=c;}
        }
        public static Rect MinimapRect(){
            Rect safe=DrivingUI.SafeRect();float s=safe.height*.205f;
            return new Rect(safe.center.x-s*.5f,safe.y+safe.height*.025f,s,s);
        }
        public static Rect MinimapHitRect(){
            var r=MinimapRect();r.height+=Mathf.Max(28,Screen.height*.06f);return r;
        }
        public void GUIOverlay(){
            if(mapTexture==null||player==null)return;float w=Screen.width,h=Screen.height;float s=Mathf.Min(w,h)*.25f;
            if(!IsOpen){
                var r=MinimapRect();float u=U(player.position.x),v=U(player.position.z),zoom=.22f;
                var uv=new Rect(Mathf.Clamp(u-zoom/2,0,1-zoom),Mathf.Clamp(v-zoom/2,0,1-zoom),zoom,zoom);
                HudSkin.DrawCard(new Rect(r.x-5,r.y-5,r.width+10,r.height+Mathf.Max(28,h*.06f)+10));DrawMap(r,uv,false);var mapButton=HudSkin.Button();mapButton.fontSize=Mathf.Max(12,Mathf.RoundToInt(h*.023f));if(GUI.Button(new Rect(r.x,r.yMax,r.width,Mathf.Max(28,h*.06f)),selected<0?"MAP":(distance/1000).ToString("0.0")+" km • MAP",mapButton)){IsOpen=true;center=new(.5f,.5f);span=1;}
            }else{
                HudSkin.Fill(new Rect(0,0,w,h),new Color(.86f,.86f,.82f,.98f));float mapSize=Mathf.Min(h*.83f,w*.65f);var r=new Rect(w*.42f-mapSize*.5f,h*.1f,mapSize,mapSize);fullRect=r;DrawMap(r,ViewUV(),true);
                float panelX=r.xMax+18,panelW=Mathf.Max(100,w-panelX-15);HudSkin.DrawCard(new Rect(panelX-6,h*.08f,panelW+12,h*.87f));var mapAction=HudSkin.Button();mapAction.fontSize=Mathf.Max(12,Mathf.RoundToInt(h*.027f));if(mapLabel==null)mapLabel=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter,wordWrap=true,normal={textColor=HudSkin.Text}};mapLabel.fontSize=Mathf.Max(12,Mathf.RoundToInt(h*.024f));
                if(selected<0)GUI.Label(new Rect(panelX,h*.12f,panelW,40),"Tap a discovery marker",mapLabel);else if(found[selected])DrawName(selected,new Rect(panelX,h*.12f,panelW,45),true);else GUI.Label(new Rect(panelX,h*.12f,panelW,40),"Undiscovered location",mapLabel);
                if(selected>=0){GUI.Label(new Rect(panelX,h*.24f,panelW,44),hasPath?(distance/1000).ToString("0.0")+" km by trail":"No trail — direct bearing",mapLabel);if(GUI.Button(new Rect(panelX,h*.34f,panelW,h*.09f),"CLEAR ROUTE",mapAction))SetTarget(-1);}
                if(selected>=0&&found[selected]&&GUI.Button(new Rect(panelX,h*.47f,panelW,h*.09f),"TRAVEL HERE",mapAction)){fastTravel?.Invoke(selected);IsOpen=false;}
                if(GUI.Button(new Rect(panelX,h*.60f,panelW*.30f,h*.09f),"+",mapAction))Zoom(1.5f,r.center);
                if(GUI.Button(new Rect(panelX+panelW*.34f,h*.60f,panelW*.30f,h*.09f),"-",mapAction))Zoom(1/1.5f,r.center);
                if(GUI.Button(new Rect(panelX+panelW*.67f,h*.60f,panelW*.33f,h*.09f),"ALL",mapAction)){center=new(.5f,.5f);span=1;}
                if(GUI.Button(new Rect(panelX,h*.72f,panelW,h*.09f),"MY LOCATION",mapAction)){center=new(U(player.position.x),U(player.position.z));ClampView();}
                if(GUI.Button(new Rect(panelX,h*.84f,panelW,h*.09f),"BACK TO DRIVE",mapAction))IsOpen=false;
            }
        }
        void OnDestroy(){if(mapTexture)Destroy(mapTexture);}
    }
}

