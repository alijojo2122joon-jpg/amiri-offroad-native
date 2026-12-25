using System;
using System.Collections.Generic;
using UnityEngine;
namespace AmiriOffroad.Native {
    // All geometry attaches to the floating island root; there is deliberately
    // no terrain plane or sea level below these scenic hanging falls; only solid source rocks have contact.
    public sealed class SkyIslandDecor : MonoBehaviour {
        readonly List<Mesh> owned=new List<Mesh>();
        Material mistMaterial;readonly List<Vector3> spray=new List<Vector3>(48);readonly List<Vector2> su=new List<Vector2>(48);readonly List<Color> sc=new List<Color>(48);readonly List<int> st=new List<int>(72);
        readonly List<Vector3> water=new List<Vector3>(650),rocks=new List<Vector3>(500),leaf=new List<Vector3>(480),pools=new List<Vector3>(100);
        readonly List<Vector2> wu=new List<Vector2>(650),ru=new List<Vector2>(500),lu=new List<Vector2>(480),pu=new List<Vector2>(100);
        readonly List<Color> wc=new List<Color>(650),rc=new List<Color>(500),lc=new List<Color>(480),pc=new List<Color>(100);
        readonly List<Vector3> ln=new List<Vector3>(480);
        readonly List<int> wt=new List<int>(3300),rt=new List<int>(2500),lt=new List<int>(800),pt=new List<int>(400);
        // Scenic silhouettes only: terrain, route, collisions and source water
        // mouths are unchanged. Themes repeat as motifs, not identical islands.
        enum RimTheme { Classic, Braided, Needles, Terraces, Veil, Verdant, Alpine, TwinTowers, Crescent }
        RimTheme theme;
        static RimTheme Theme(int s){
            if(s<6)return RimTheme.Classic;
            if(SkyAdventureWorld.IsRedCanyon(s)){
                switch((s-6)%5){case 0:return RimTheme.Needles;case 1:return RimTheme.Terraces;case 2:return RimTheme.TwinTowers;case 3:return RimTheme.Crescent;default:return RimTheme.Braided;}
            }
            if(SkyAdventureWorld.WeatherForStage(s)==IslandEnvironment.Weather.Snow)return RimTheme.Alpine;
            switch((s-6)%8){
                case 0:return RimTheme.Braided;case 1:return RimTheme.Terraces;case 2:return RimTheme.Needles;
                case 3:return RimTheme.Veil;case 4:return RimTheme.Verdant;case 5:return RimTheme.Alpine;
                case 6:return RimTheme.TwinTowers;default:return RimTheme.Crescent;
            }
        }
        float CurtainWidth(float t,int index){
            // At the source t=0 every profile is exactly the old mouth width.
            float f=Mathf.SmoothStep(0,1,t);
            switch(theme){
                case RimTheme.Braided:return Mathf.Lerp(1,1.36f,f);
                case RimTheme.Needles:return Mathf.Lerp(1,index==0?.54f:.76f,f);
                case RimTheme.Terraces:return 1+.24f*f*Mathf.Sin(t*6.283f);
                case RimTheme.Veil:return Mathf.Lerp(1,1.56f,f);
                case RimTheme.Verdant:return Mathf.Lerp(1,.87f,f);
                case RimTheme.Alpine:return Mathf.Lerp(1,.68f,f);
                case RimTheme.TwinTowers:return Mathf.Lerp(1,index==0?1.23f:.77f,f);
                case RimTheme.Crescent:return Mathf.Lerp(1,.91f,f);
                default:return 1;
            }
        }
        float CurtainAlpha(float u,float t){
            // Braided curtains separate progressively after leaving the lip.
            if(theme==RimTheme.Braided||theme==RimTheme.Alpine)
                return 1-(1-Mathf.SmoothStep(0,1,Mathf.Clamp01(Mathf.Abs(u-.5f)*4)))*Mathf.SmoothStep(0,1,t)*.68f;
            return 1;
        }
        // A detached geological formation is rooted far below the rim. Its
        // whole cross-section is beyond the actual cap; no collider is added.
        void Pendant(float angle,float size,float rise,float lean,int salt,bool terraced){
            if(!Rim(angle,out Vector2 rim,out float top))return;
            Vector2 dir=Dir(angle),side=new Vector2(-dir.y,dir.x);
            Vector2 anchor=rim+dir*(size+11.5f);
            // Never introduce visual stone over the sampled playable surface.
            for(int j=0;j<8;j++)if(Top(anchor+Dir(j*Mathf.PI*.25f)*(size+2),out _))return;
            if(Top(anchor,out _))return;
            const int rows=6,around=7;
            int start=rocks.Count;
            float y0=top-43f-size*1.4f;
            float phase=(stage*1.79f+salt*2.31f);
            // Validate every exact proposed XY sample before appending any mesh data.
            var points=new Vector2[rows*around];var heights=new float[rows*around];var colors=new Color[rows*around];
            for(int j=0;j<rows;j++){
                float t=j/(rows-1f);
                float r=terraced?(j==0?.32f:j==1?.77f:j==2?1:j==3?.82f:j==4?.56f:.25f):Mathf.Lerp(.25f,.025f,t)+Mathf.Sin(Mathf.PI*t)*.77f;
                // Only small angular fluting; all points remain outside the margin.
                Vector2 c=anchor+side*(Mathf.Sin(t*2.4f+phase)-Mathf.Sin(phase))*lean*.5f;
                for(int k=0;k<around;k++){
                    float a=k*2*Mathf.PI/around+phase*.19f;
                    float f=1+.10f*Mathf.Sin(phase+k*3.8f+j*.71f);
                    Vector2 p=c+Dir(a)*size*r*f;
                    float y=Mathf.Lerp(y0,top+rise,t)+(j==rows-1?0:Mathf.Sin(k*2.3f+phase)*.72f);
                    if(Top(p,out _))return;int id=j*around+k;points[id]=p;heights[id]=y;
                    float value=.80f+.12f*Mathf.Sin(j*2.5f+k*.52f+phase);
                    Color low=theme==RimTheme.Alpine?new Color(.48f,.59f,.66f):new Color(.22f,.25f,.25f);
                    Color high=theme==RimTheme.Alpine?new Color(.73f,.82f,.88f):new Color(.39f,.42f,.39f);
                    colors[id]=Color.Lerp(low,high,t)*value+new Color(0,0,0,1-value);
                }
            }
            Vector2 peak=anchor+side*(Mathf.Sin(2.4f+phase)-Mathf.Sin(phase))*lean*.5f;if(Top(peak,out _))return;
            for(int v=0;v<points.Length;v++){rocks.Add(Local(points[v],heights[v]));ru.Add(Vector2.zero);rc.Add(colors[v]);}
            for(int j=0;j<rows-1;j++)for(int k=0;k<around;k++){
                int a=start+j*around+k,b=a+around,c=start+j*around+(k+1)%around,d=c+around;
                rt.Add(a);rt.Add(b);rt.Add(c);rt.Add(c);rt.Add(b);rt.Add(d);
            }
            int end=rocks.Count;rocks.Add(Local(peak,top+rise+.28f));
            ru.Add(Vector2.zero);rc.Add(new Color(.37f,.40f,.38f,1));
            for(int k=0;k<around;k++){rt.Add(end);rt.Add(start+(rows-1)*around+(k+1)%around);rt.Add(start+(rows-1)*around+k);}
        }
        void BuildLandmarks(){
            if(theme==RimTheme.Classic||theme==RimTheme.Verdant||theme==RimTheme.Veil)return;
            // Move the motif from one flank to another, while keeping clear
            // of the two connector gates. At most three small batched forms.
            float a=(stage%2==0?0:Mathf.PI)+.12f+.125f*Mathf.Sin(stage*1.31f);
            switch(theme){
                case RimTheme.Needles:
                    Pendant(a-.22f,2.9f,19f,1.1f,0,false);Pendant(a+.06f,2.1f,24f,1.1f,1,false);Pendant(a+.29f,3.1f,12f,.8f,2,false);break;
                case RimTheme.Terraces:
                    Pendant(a-.18f,5.2f,8f,.4f,0,true);Pendant(a+.18f,4.6f,16f,.4f,1,true);break;
                case RimTheme.TwinTowers:
                    Pendant(a-.22f,4.2f,20f,.4f,0,true);Pendant(a+.20f,4.2f,20f,.4f,1,true);break;
                case RimTheme.Alpine:
                    Pendant(a-.20f,2.0f,11f,.5f,0,false);Pendant(a+.02f,2.8f,22f,.5f,1,false);Pendant(a+.22f,1.8f,15f,.5f,2,false);break;
                case RimTheme.Crescent:
                    Pendant(a-.27f,3.8f,13f,2.2f,0,false);Pendant(a,5.0f,21f,2.2f,1,false);Pendant(a+.27f,3.9f,13f,2.2f,2,false);break;
                default:
                    Pendant(a,3.2f,17f,1.2f,0,false);break;
            }
        }
        const int Cols=5,FeederRows=8,FallRows=34;
        Vector3 center; float radius;int stage;bool solidRocks;Func<float,float,bool> onIsland;Func<float,float,float> topHeight;
        public static void Populate(Transform parent,int stage,Vector3 center,float radius,Material terrain,Func<float,float,bool> onIsland,Func<float,float,float> topHeight){
            if(!parent||onIsland==null||topHeight==null)return;
            var o=new GameObject("Hanging falls and rim vines");o.transform.SetParent(parent,false);
            var d=o.AddComponent<SkyIslandDecor>();d.stage=stage;d.center=center;d.radius=radius;d.onIsland=onIsland;d.topHeight=topHeight;
            d.solidRocks=terrain!=null;d.Build(terrain);
            // Do not retain world callbacks after build; island/decor lifecycle is
            // managed by the parent stage's streaming root.
            d.onIsland=null;d.topHeight=null;
        }
        static Vector2 Dir(float a)=>new Vector2(Mathf.Cos(a),Mathf.Sin(a));
        static bool Finite(float h)=>!float.IsNaN(h)&&!float.IsInfinity(h);
        Vector2 C=>new Vector2(center.x,center.z);
        bool Clear(Vector2 p)=>Mathf.Abs(p.x-center.x)>31&&Mathf.Abs(p.y-center.z)<69;
        bool Top(Vector2 p,out float h){h=0;if(!onIsland(p.x,p.y))return false;h=topHeight(p.x,p.y);return Finite(h);}
        bool Rim(float a,out Vector2 p,out float h){
            p=C;h=0;Vector2 dir=Dir(a);float last=0;
            // Locate actual edge of the loaded triangular top, not an assumed
            // circle. Short binary refinement follows the polygonal rim.
            for(float r=1;r<radius*1.7f;r+=1.75f){
                if(Top(C+dir*r,out float ignored)){last=r;continue;}
                if(last<radius*.42f)continue;
                float lo=last,hi=r;
                for(int k=0;k<8;k++){float m=(lo+hi)*.5f;if(Top(C+dir*m,out float dummy))lo=m;else hi=m;}
                p=C+dir*(lo-.35f);
                return Clear(p)&&Top(p,out h);
            }
            return false;
        }
        Vector3 Local(Vector2 p,float h)=>transform.InverseTransformPoint(new Vector3(p.x,h,p.y));
        void WaterVertex(Vector2 p,float h,float u,float v,float foam,float alpha){water.Add(Local(p,h));wu.Add(new Vector2(u,v));wc.Add(new Color(foam,.6f,0,alpha));}
        void Grid(List<int> t,int start,int rows,int cols){
            for(int j=0;j<rows-1;j++)for(int i=0;i<cols-1;i++){
                int a=start+j*cols+i,b=a+cols;
                t.Add(a);t.Add(b);t.Add(a+1);t.Add(a+1);t.Add(b);t.Add(b+1);
            }
        }
        // Every upper lip column is traced all the way to its own polygon edge.
        // On a jagged edge, move a failed sample inward up to 3m.
        bool SafeTop(ref Vector2 p,Vector2 inward,out float h){
            for(int i=0;i<=6;i++){if(Top(p,out h))return true;p+=inward*.50f;}
            h=0;return false;
        }
        void AddFall(float angle,int index){
            Vector2 rim;float rimY;if(!Rim(angle,out rim,out rimY))return;
            Vector2 dir=Dir(angle),side=new Vector2(-dir.y,dir.x);
            float width=4.5f+((stage+index)%3)*.65f;
            // Try source lengths from 11m to 4m. Only create a feeder where
            // interior surface is not below the edge, otherwise start at rim.
            float length=0;
            foreach(float l in new[]{11f,8f,5f}){
                bool ok=true;float prev=0;
                for(int j=0;j<5;j++){
                    Vector2 q=rim-dir*(l*(1-j/4f));
                    if(!Clear(q)||!Top(q,out float y)||(j>0&&y>prev+.45f)){ok=false;break;}prev=y;
                }
                if(ok){length=l;break;}
            }
            int start=water.Count,rows=0;var lip=new Vector2[Cols];var lipHeight=new float[Cols];var ready=true;
            // Locate mouth at each angular column to avoid detached/blocked lip.
            for(int i=0;i<Cols;i++){
                float u=i/(Cols-1f),off=(u-.5f)*width;
                float ca=angle+off/Mathf.Max(25,Vector2.Distance(C,rim));
                if(!Rim(ca,out lip[i],out lipHeight[i])){ready=false;break;}
            }
            if(!ready)return;
            if(length>0){
                for(int j=0;j<FeederRows;j++){
                    float t=j/(FeederRows-1f),w=Mathf.Lerp(.55f,1,t);
                    for(int i=0;i<Cols;i++){
                        float u=i/(Cols-1f);Vector2 p=Vector2.Lerp(rim,lip[i],w)-dir*(length*(1-t));
                        if(!SafeTop(ref p,-dir,out float h)){p=lip[i];h=lipHeight[i];}
                        float alpha=Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,.25f,t));
                        WaterVertex(p,h+.35f,u,t*length/7,.34f,alpha);
                    }
                    rows++;
                }
                // Native mossy rocks frame the short source gullies, below
                // the car's clear central path and clear of bridge gates.
                for(int j=0;j<3;j++){
                    float t=.18f+j*.30f;Vector2 p=rim-dir*(length*(1-t));
                    for(int k=-1;k<=1;k+=2){
                        Vector2 q=p+side*k*(width*.5f+.92f);
                        if(Clear(q)&&Top(q,out float y))Rock(q,y,.65f+.17f*((j+index)%3),.52f+.12f*((stage+j)%3),stage*37+j*3+k);
                    }
                }
                TryPool(rim-dir*length,stage+index);
            }else{
                // Short connected lip, not an artificial uphill river.
                for(int i=0;i<Cols;i++){
                    float u=i/(Cols-1f);WaterVertex(lip[i],lipHeight[i]+.36f,u,0,.62f,.72f);
                }
                rows++;
            }
            // Drop curtain outside shell. Its first row joins the true mouth;
            // it bows outward and narrows, then breaks into soft cloud at 80m.
            float bottom=78f;
            for(int j=0;j<FallRows;j++){
                float t=j/(FallRows-1f),ww=(Mathf.Lerp(1,.70f,Mathf.Sin(t*Mathf.PI*.70f))+.25f*t*t*t)*CurtainWidth(t,index);
                float meanLip=0;for(int k=0;k<Cols;k++)meanLip+=lipHeight[k]/Cols;
                float y=Mathf.Lerp(meanLip-.45f,bottom,t);
                float forward=1.20f+Mathf.Lerp(0,5.3f,Mathf.SmoothStep(0,1,t));
                float wiggle=Mathf.Sin(t*5.7f+stage*.75f+index)*1.6f*t;
                if(theme==RimTheme.Crescent)wiggle+=(index==0?1:-1)*Mathf.Sin(t*Mathf.PI)*2.1f;
                for(int i=0;i<Cols;i++){
                    float u=i/(Cols-1f);
                    Vector2 p=Vector2.Lerp(rim,lip[i],ww)+dir*(forward+Mathf.Sin(u*Mathf.PI)*(.16f+.55f*t))+side*wiggle;
                    float h=y+(lipHeight[i]-meanLip)*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,.18f,t)));
                    float alpha=Mathf.SmoothStep(0,1,Mathf.InverseLerp(80,107,h));
                    // Broken lower edge across the width, never a hard endpoint.
                    alpha*=Mathf.Lerp(1,.72f+.28f*Mathf.Sin(u*11+stage),t*t*t)*CurtainAlpha(u,t);
                    WaterVertex(p,h,u,(length+Mathf.Max(0,meanLip-h))/7,.68f+.28f*t,alpha);
                }
                rows++;
            }
            Grid(wt,start,rows,Cols);
            // Low drifting spray where each fall disappears into the cloud sea,
            // plus a compact lip plume. Both tied to the actual fall geometry.
            float sourceY=0;for(int k=0;k<Cols;k++)sourceY+=lipHeight[k]/Cols;
            Spray(rim+dir*1.3f,sourceY-.4f,side,width*1.00f,3.8f,.42f);
            Spray(rim+dir*5.2f,143,side,width*1.35f,12,.78f);
            Spray(rim+dir*6.4f,132,dir,width*1.65f,10,.65f);
        }
        void Spray(Vector2 p,float y,Vector2 axis,float width,float height,float amount){
            for(int plane=0;plane<2;plane++){
                Vector2 side=plane==0?axis:new Vector2(-axis.y,axis.x);
                int k=spray.Count;Vector2 left=p-side*width,right=p+side*width;
                spray.Add(Local(left,y-height*.40f));spray.Add(Local(right,y-height*.40f));
                spray.Add(Local(right,y+height*.60f));spray.Add(Local(left,y+height*.60f));
                su.Add(new Vector2(0,0));su.Add(new Vector2(1,0));su.Add(new Vector2(1,1));su.Add(new Vector2(0,1));
                for(int v=0;v<4;v++)sc.Add(new Color(1,1,1,amount));
                st.AddRange(new[]{k,k+1,k+2,k,k+2,k+3});
            }
        }
        void TryPool(Vector2 p,int seed){
            // Only add a tiny horizontal pool if there genuinely is a natural
            // bowl on the island top; otherwise feeder is enough.
            if(!Top(p,out float y))return;
            float rimMin=float.MaxValue;const int n=16;float r=2.2f+.25f*(seed%3);
            for(int i=0;i<n;i++){
                Vector2 q=p+Dir(i*2*Mathf.PI/n)*r;
                if(!Clear(q)||!Top(q,out float h))return;rimMin=Mathf.Min(rimMin,h);
            }
            if(rimMin<y+.28f)return;
            float level=Mathf.Min(y+.5f,rimMin-.04f);
            int start=pools.Count;PoolV(p,level,1);
            for(int row=1;row<=2;row++)for(int i=0;i<n;i++){
                Vector2 q=p+Dir(i*2*Mathf.PI/n)*(r*row/2f);
                float h=topHeight(q.x,q.y);
                float opacity=Finite(h)?Mathf.SmoothStep(0,1,Mathf.InverseLerp(.02f,.26f,level-h)):0;PoolV(q,level,opacity);
            }
            for(int i=0;i<n;i++){int a=start+1+i,b=start+1+(i+1)%n;pt.Add(start);pt.Add(b);pt.Add(a);int c=a+n,d=b+n;pt.Add(a);pt.Add(b);pt.Add(c);pt.Add(c);pt.Add(b);pt.Add(d);}
        }
        void PoolV(Vector2 p,float level,float alpha){pools.Add(Local(p,level));pu.Add(p*.25f);pc.Add(new Color(1,.3f,.6f,alpha));}
        void Rock(Vector2 p,float baseY,float r,float h,int seed){
            const int n=7;int start=rocks.Count;
            if(solidRocks)SkyScenicCollision.RimRock(transform,new Vector3(p.x,baseY,p.y),r,h);
            for(int tier=0;tier<3;tier++)for(int j=0;j<n;j++){
                float a=j*2*Mathf.PI/n,rad=r*(tier==0?.8f:tier==1?1:.40f)*(1+.12f*Mathf.Sin(seed*2.7f+j*4.2f+tier));
                Vector2 q=p+Dir(a)*rad;float y=baseY+(tier==0?-.22f*h:tier==1?.40f*h:h);
                rocks.Add(Local(q,y));ru.Add(Vector2.zero);
                rc.Add(Color.Lerp(new Color(.35f,.38f,.34f,1),new Color(.22f,.33f,.18f,1),tier*.40f));
            }
            for(int k=0;k<2;k++)for(int j=0;j<n;j++){int a=start+k*n+j,b=a+n,c=start+k*n+(j+1)%n,d=c+n;rt.Add(a);rt.Add(b);rt.Add(c);rt.Add(c);rt.Add(b);rt.Add(d);}
            int top=rocks.Count;rocks.Add(Local(p,baseY+h*1.09f));ru.Add(Vector2.zero);rc.Add(new Color(.23f,.34f,.18f,1));
            for(int j=0;j<n;j++){rt.Add(top);rt.Add(start+2*n+(j+1)%n);rt.Add(start+2*n+j);}
        }
        void AddVine(float angle,int seed){
            if(!Rim(angle,out Vector2 rim,out float h))return;
            Vector2 dir=Dir(angle),side=new Vector2(-dir.y,dir.x);float length=19+Mathf.Abs(Mathf.Sin(seed*2.1f))*18;
            if(theme==RimTheme.Verdant)length*=1.34f;else if(theme==RimTheme.Veil)length*=.83f;else if(theme==RimTheme.Terraces||theme==RimTheme.Needles)length*=.68f;
            const int rows=9,around=5;int start=rocks.Count;Vector2 p=rim;
            for(int j=0;j<rows;j++){
                float t=j/(rows-1f),y=h+.17f-length*t;
                p=rim+dir*(.60f+3.0f*Mathf.SmoothStep(0,1,t))+side*(Mathf.Sin(t*7.4f+seed)*1.35f*t);
                float thickness=Mathf.Lerp(.16f,.045f,t);
                for(int k=0;k<around;k++){
                    Vector2 q=p+Dir(k*2*Mathf.PI/around)*thickness;
                    rocks.Add(Local(q,y));ru.Add(Vector2.zero);rc.Add(new Color(.185f,.255f,.135f,1));
                }
                if(j>0&&j<rows-1){
                    // Two crossed cutout foliage cards using the existing
                    // leaf-atlas quadrant, mobile silhouette without sprites.
                    float size=Mathf.Lerp(2.4f,1.3f,t)*(1+.17f*Mathf.Sin(j*2.71f+seed));
                    LeafCard(p,y,side,size,seed+j);LeafCard(p,y,dir,size*.82f,seed+j+2);
                }
            }
            for(int j=0;j<rows-1;j++)for(int i=0;i<around;i++){
                int a=start+j*around+i,b=a+around,c=start+j*around+(i+1)%around,d=c+around;
                rt.Add(a);rt.Add(c);rt.Add(b);rt.Add(c);rt.Add(d);rt.Add(b);
            }
        }
        void LeafCard(Vector2 p,float y,Vector2 axis,float s,int seed){
            Vector2 a=p-axis*s*.52f,b=p+axis*s*.52f;float v=s*.58f;int j=leaf.Count;
            leaf.Add(Local(a,y-v));leaf.Add(Local(b,y-v*.82f));leaf.Add(Local(b,y+v));leaf.Add(Local(a,y+v));
            lu.Add(new Vector2(.07f,.51f));lu.Add(new Vector2(.49f,.51f));lu.Add(new Vector2(.49f,.99f));lu.Add(new Vector2(.07f,.99f));
            Vector3 n=transform.InverseTransformDirection(new Vector3(-axis.y,.25f,axis.x).normalized);
            float tint=.77f+.15f*Mathf.Sin(seed*3.1f);
            for(int k=0;k<4;k++){ln.Add(n);lc.Add(new Color(tint,tint*1.09f,tint*.87f,1));}
            lt.Add(j);lt.Add(j+1);lt.Add(j+2);lt.Add(j);lt.Add(j+2);lt.Add(j+3);
        }
        void MeshPart(string name,List<Vector3> v,List<Vector2> u,List<Color> c,List<int> t,Material mat,List<Vector3> normals=null){
            if(!mat||v.Count==0||t.Count==0)return;
            var m=new Mesh{name=name};m.SetVertices(v);m.SetUVs(0,u);m.SetColors(c);m.SetTriangles(t,0);
            if(normals!=null)m.SetNormals(normals);else m.RecalculateNormals();
            m.RecalculateBounds();m.UploadMeshData(true);owned.Add(m);
            var o=new GameObject(name);o.transform.SetParent(transform,false);
            o.AddComponent<MeshFilter>().sharedMesh=m;var mr=o.AddComponent<MeshRenderer>();mr.sharedMaterial=mat;
            mr.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;mr.receiveShadows=false;
        }
        void Build(Material terrain){
            theme=Theme(stage);
            float offset=(stage%3-1)*.067f;
            float a=stage==1?.86f:.43f+offset,b=Mathf.PI+.49f-offset;
            AddFall(a,0);AddFall(b,1);
            if(!SkyAdventureWorld.IsRedCanyon(stage))for(int k=0;k<2;k++){
                float ang=k==0?a:b;
                // A snow island has little hanging growth; verdant cliffs keep
                // full lattice. The count never exceeds the old eight vines.
                int count=theme==RimTheme.Alpine?0:theme==RimTheme.Needles||theme==RimTheme.Terraces?2:4;
                for(int v=0;v<count;v++){
                    float d=count==2?(v==0?-.12f:.12f):v==0?-.16f:v==1?-.095f:v==2?.095f:.16f;
                    AddVine(ang+d,stage*15+k*7+Mathf.RoundToInt(d*100+16));
                }
            }
            BuildLandmarks();
            var fallMaterial=Resources.Load<Material>("Materials/Waterfall");
            MeshPart("Cliff water flowing into clouds",water,wu,wc,wt,fallMaterial);
            if(fallMaterial){mistMaterial=new Material(fallMaterial);mistMaterial.SetFloat("_Mist",1);
                MeshPart("Soft spray plumes at falling water",spray,su,sc,st,mistMaterial);
            }
            MeshPart("Rim stone and hanging vines",rocks,ru,rc,rt,terrain);
            MeshPart("Trailing forest leaves",leaf,lu,lc,lt,Resources.Load<Material>("Materials/OriginalWoodland"));
            MeshPart("Natural source pools",pools,pu,pc,pt,Resources.Load<Material>("Materials/ForestStream"));
            water.Clear();wu.Clear();wc.Clear();wt.Clear();rocks.Clear();ru.Clear();rc.Clear();rt.Clear();leaf.Clear();lu.Clear();lc.Clear();lt.Clear();ln.Clear();pools.Clear();pu.Clear();pc.Clear();pt.Clear();
        }
        void OnDestroy(){foreach(var m in owned)if(m)Destroy(m);owned.Clear();if(mistMaterial)Destroy(mistMaterial);}
    }
}
