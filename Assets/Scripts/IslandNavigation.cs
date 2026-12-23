using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
namespace AmiriOffroad.Native {
    // Original trails are sampled into a sparse connected graph offline. No map/network API.
    public sealed class IslandNavigation : MonoBehaviour {
        Vector2[] nodes;List<int>[] edges;IslandGame.Place[] places;Transform player;bool[] found;
        Texture2D mapTexture;Color32[] originalPixels,drawPixels;int size;List<int> route;int selected=-1;float nextReroute;Vector2 lastRouteAt;
        float distance;bool hasPath;GUIStyle markerStyle;
        static readonly string[] Names={"Beach Camp","Lighthouse","Palm Beach","Mirror Lake","Wind Hill","Hunter Cabin","East Rocks","Pine Lake","Dark Forest","Mountain Shelter","Snow Peak","Frozen Lake","Northern Cape","Old Mine","West Bay"};
        const float Origin=-2800,Extent=5600;
        public bool IsOpen {get;private set;}
        public void Init(IslandGame.Place[] pois,Transform target,bool[] discovered){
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
        void Update(){if(NativeUpdateGate.IsBlocked||mapTexture==null||selected<0||player==null)return;
            if(Time.unscaledTime>=nextReroute){nextReroute=Time.unscaledTime+5;if((AtPlayer()-lastRouteAt).sqrMagnitude>80*80)ReRoute();}
        }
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
                float sz=full?Mathf.Max(25,Screen.height*.045f):12;var b=new Rect(p.x-sz*.5f,p.y-sz*.5f,sz,sz);Color c=GUI.color;GUI.color=i==selected?Color.yellow:found[i]?new Color(.3f,1,.5f):Color.white;
                if(full){if(GUI.Button(b,(i+1).ToString(),markerStyle))SetTarget(i);}else GUI.Box(b,"",markerStyle);GUI.color=c;}
            Vector2 car=ScreenPoint(rect,AtPlayer(),uv);if(rect.Contains(car)){
                float w=full?18:14;Color c=GUI.color;Matrix4x4 old=GUI.matrix;GUI.color=new Color(.16f,.85f,1,1);GUIUtility.RotateAroundPivot(player.eulerAngles.y,car);GUI.DrawTexture(new Rect(car.x-w*.3f,car.y-w*.6f,w*.6f,w*1.2f),Texture2D.whiteTexture);GUI.matrix=old;GUI.color=c;}
        }
        public void GUIOverlay(){
            if(mapTexture==null||player==null)return;float w=Screen.width,h=Screen.height;float s=Mathf.Min(w,h)*.25f;
            if(!IsOpen){
                var r=new Rect(w*.5f-s*.5f,Mathf.Max(8,h*.05f),s,s);float u=U(player.position.x),v=U(player.position.z),zoom=.22f;
                var uv=new Rect(Mathf.Clamp(u-zoom/2,0,1-zoom),Mathf.Clamp(v-zoom/2,0,1-zoom),zoom,zoom);
                DrawMap(r,uv,false);if(GUI.Button(new Rect(r.x,r.yMax,r.width,Mathf.Max(28,h*.065f)),selected<0?"MAP":(distance/1000).ToString("0.0")+" km • MAP",MobileHud.Button(Mathf.RoundToInt(h*.026f))))IsOpen=true;
            }else{
                Color old=GUI.color;GUI.color=new Color(.025f,.045f,.055f,.95f);GUI.DrawTexture(new Rect(0,0,w,h),Texture2D.whiteTexture);GUI.color=old;float mapSize=Mathf.Min(h*.83f,w*.65f);var r=new Rect(w*.45f-mapSize*.5f,h*.1f,mapSize,mapSize);DrawMap(r,new Rect(0,0,1,1),true);
                float panelX=r.xMax+18,panelW=Mathf.Max(100,w-panelX-15);
                GUI.Label(new Rect(panelX,h*.15f,panelW,40),selected<0?"Tap a numbered place":selected<Names.Length?Names[selected]:$"Place {selected+1}",MobileHud.Label(Mathf.RoundToInt(h*.026f)));
                if(selected>=0){GUI.Label(new Rect(panelX,h*.24f,panelW,44),hasPath?(distance/1000).ToString("0.0")+" km by trail":"No trail — direct bearing",MobileHud.Label(Mathf.RoundToInt(h*.024f)));if(GUI.Button(new Rect(panelX,h*.34f,panelW,h*.09f),"CLEAR ROUTE",MobileHud.Button(Mathf.RoundToInt(h*.026f))))SetTarget(-1);}
                if(GUI.Button(new Rect(panelX,h*.48f,panelW,h*.12f),"BACK TO DRIVE",MobileHud.Button(Mathf.RoundToInt(h*.026f))))IsOpen=false;
            }
        }
        void OnDestroy(){if(mapTexture)Destroy(mapTexture);}
    }
}
