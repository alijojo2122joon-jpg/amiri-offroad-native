using System;
using System.Collections.Generic;
using UnityEngine;
namespace AmiriOffroad.Native {
    // Original world offset, 256 m seed cells, original land tree table and roughness.
    // Compact meshes preserve the species silhouette and target size on mobile.
    public static class IslandVegetation {
        const float FX=40000,FZ=-20000,Tile=256;
        static readonly float[] V={-3400,-1050,-850,700,900,3400},Z={136000,123700,122300,94200,92300,80000};
        static readonly float[] Density={.5f,.42f,1,.14f,.32f,.24f,.85f,.3f},Rough={.5f,.45f,.7f,1,.8f,1,.85f,.45f},Snow={760,720,780,980,640,400,520,980};
        // Original species: poplar/leaf, leaf/birch, giant pine/leaf, dead/pine,
        // birch/pine, pine, pine, palm/leaf.
        static readonly int[] KindA={0,1,2,3,4,2,2,5},KindB={1,4,1,2,2,2,2,1};
        static readonly float[] Prob={.72f,.85f,.6f,.8f,.7f,1,1,.7f};
        static readonly float[] MinA={1.6f,2.2f,3.2f,1.3f,2,2.2f,2.2f,1.4f},MaxA={2.4f,3.4f,4.6f,2.3f,3,3.6f,3.6f,2.1f};
        static readonly float[] MinB={1.7f,2,2.8f,1.6f,2,2.2f,2.2f,2},MaxB={2.5f,2.8f,4,2.4f,3.2f,3.6f,3.6f,3};
        static readonly Vector2[] Poi={new(0,-1900),new(-1900,-1250),new(1450,-1750),new(-773.993f,-679.666f),new(-190,-290),new(1150,-380),new(1560,590),new(-1363.102f,741.423f),new(-260,760),new(-650,1480),new(90,1570),new(978.884f,1199.893f),new(1150,2000),new(1950,-720),new(-2050,280)};
        static float Rand(ref uint a){unchecked{a+=0x6D2B79F5;uint t=(a^(a>>15))*(1|a);t=(t+((t^(t>>7))*(61|t)))^t;return (t^(t>>14))/4294967296f;}}
        static float Smooth(float a,float b,float x){float t=Mathf.Clamp01((x-a)/(b-a));return t*t*(3-2*t);}
        static float Hash(int i,int j){unchecked{uint h=(uint)(i*374761393+j*668265263+1337);h=(h^(h>>13))*1274126177;h^=h>>16;return h/4294967296f;}}
        static float Noise(float x,float z){int i=Mathf.FloorToInt(x),j=Mathf.FloorToInt(z);float u=Smooth(0,1,x-i),v=Smooth(0,1,z-j);return Mathf.Lerp(Mathf.Lerp(Hash(i,j),Hash(i+1,j),u),Mathf.Lerp(Hash(i,j+1),Hash(i+1,j+1),u),v);}
        static float Design(float z){float v=Z[Z.Length-1];if(z<=V[0])v=Z[0];else for(int i=1;i<V.Length;i++)if(z<=V[i]){v=Mathf.Lerp(Z[i-1],Z[i],Mathf.InverseLerp(V[i-1],V[i],z));break;}
            float u=90000+(v-3000)*4.1f,m=Mathf.Repeat(u,480000);return Mathf.Min(239999,m<=240000?m:480000-m);}
        static int Zone(float z)=>Mathf.Clamp(Mathf.FloorToInt(Design(z)/30000),0,7);
        static float Table(float[] a,float z){float u=Design(z)/30000-.5f;if(u<0)return a[0];int i=Mathf.Clamp(Mathf.FloorToInt(u),0,7);return Mathf.Lerp(a[i],a[Mathf.Min(i+1,7)],Smooth(.5f-350/30000f,.5f+350/30000f,u-Mathf.Floor(u)));}
        static bool NearPoi(float x,float z,float r){foreach(var p in Poi){float dx=x-p.x,dz=z-p.y;if(dx*dx+dz*dz<r*r)return true;}return false;}
        static bool Dry(MapData map,float x,float z,float h){if(h<1||!map.Contains(x,z))return false;
            // Original island lakes: avoid shoreline and winter lake bed.
            return !InLake(x,z,-900,-500,175,110,.4f)&&!InLake(x,z,-1560,720,135,90,-.3f)&&!InLake(x,z,1040,1270,85,62,.7f);
        }
        static bool InLake(float x,float z,float cx,float cz,float a,float b,float angle){
            float dx=x-cx,dz=z-cz,cs=Mathf.Cos(angle),sn=Mathf.Sin(angle),u=(dx*cs-dz*sn)/a,v=(dx*sn+dz*cs)/b;return u*u+v*v<1.12f*1.12f;
        }
        public static void Bake(MapData map,float x0,float z0,float tile,List<Vector3> v,List<int> t,List<Color> c,List<TerrainStream.Obstacle> obs,WoodlandCards woodland,List<Vector3> pv,List<int> pt,List<Color> pc){
            for(int j=Mathf.FloorToInt((z0+FZ)/Tile);j<=Mathf.FloorToInt((z0+tile+FZ)/Tile);j++)
            for(int i=Mathf.FloorToInt((x0+FX)/Tile);i<=Mathf.FloorToInt((x0+tile+FX)/Tile);i++){
                float sx=i*Tile-FX,sz=j*Tile-FZ;int zone=Zone(sz+Tile/2);uint rand=unchecked((uint)((i*73856093)^(j*19349663)^1337));int target=Mathf.RoundToInt(170*Table(Density,sz+Tile/2)),count=0;
                for(int a=0;a<target*4&&count<target;a++){
                    float x=sx+Rand(ref rand)*Tile,z=sz+Rand(ref rand)*Tile;float h=map.Ground(x,z);float dist=999,roadH=h;if(map.NearRoad(x,z,out float rh,out float q)){dist=q;roadH=rh;}
                    if(dist<5.2f&&Rand(ref rand)>.14f)continue;if(dist<3.6f||NearPoi(x,z,33)||!Dry(map,x,z,h))continue;
                    if(Noise((x+FX)*.008f+40,(z+FZ)*.008f-20)<.38f&&Rand(ref rand)>.2f)continue;
                    if(h>Table(Snow,z)+35||map.GroundNormal(x,z).y<.74f)continue;
                    bool first=Rand(ref rand)<Prob[zone];int kind=first?KindA[zone]:KindB[zone];if(kind==5&&(h>25||!Coastal(map,x,z)))kind=1;
                    float scale=Mathf.Lerp(first?MinA[zone]:MinB[zone],first?MaxA[zone]:MaxB[zone],Rand(ref rand)),yaw=Rand(ref rand)*6.28f,tint=Rand(ref rand);count++;
                    if(x<x0||x>=x0+tile||z<z0||z>=z0+tile)continue;
                    // Reserve the complete lane plus trunk clearance, even around large original trees.
                    float trunk=(kind==5?.25f:kind==4?.2f:.32f)*scale;
                    if(dist<MapData.RoadHalfWidth(roadH,z)+trunk+.65f)continue;var pos=new Vector3(x-x0,h-.2f,z-z0);if(kind==3)Tree(v,t,c,pos,kind,scale,yaw,tint);else {woodland.Add(pos,kind,scale,yaw,tint);Tree(pv,pt,pc,pos,kind,scale,yaw,tint);}
                    obs.Add(new TerrainStream.Obstacle(x,z,trunk));
                }
                rand=unchecked((uint)((i*91183)^(j*71993)^4242));float rough=Table(Rough,sz+Tile/2);
                for(int a=0;a<90*(rough+.3f);a++){
                    float x=sx+Rand(ref rand)*Tile,z=sz+Rand(ref rand)*Tile,h=map.Ground(x,z),ad=999;if(map.NearRoad(x,z,out _,out float d))ad=d;
                    if(ad<4.2f&&Rand(ref rand)>.35f)continue;
                    float r=(ad<40?.6f+Rand(ref rand)*1.6f:1.2f+Rand(ref rand)*Rand(ref rand)*6)*(zone==3||zone==5?1.4f:1);
                    if(NearPoi(x,z,32.5f+r)||ad<3.8f+r*1.4f||!Dry(map,x,z,h))continue;
                    float shade=Rand(ref rand),rx=r*(.8f+Rand(ref rand)*.5f),ry=r*(.55f+Rand(ref rand)*.4f),rz=r*(.8f+Rand(ref rand)*.5f);
                    float yaw=Rand(ref rand)*6.28f;Rand(ref rand);Rand(ref rand);
                    if(x<x0||x>=x0+tile||z<z0||z>=z0+tile)continue;
                    Rock(v,t,c,new Vector3(x-x0,h-.3f*r,z-z0),new Vector3(rx,ry,rz),yaw,shade,zone==3);
                    if(ry>.28f)obs.Add(new TerrainStream.Obstacle(x,z,Mathf.Max(rx,rz)*1.05f));
                }
            }
            // Optional dense broadleaf forest pockets. A world-space jittered grid
            // gives coherent groves and guaranteed spacing across streamed tile edges.
            int palms=CoastalGrove(map,x0,z0,tile,woodland,pv,pt,pc,obs);
            int roadside=RoadCanopy(map,x0,z0,tile,woodland,pv,pt,pc,obs,Mathf.Min(32,56-palms));
            // Reserve lush background groves as well; total added trees <=56 per tile.
            Grove(map,x0,z0,tile,woodland,pv,pt,pc,obs,Mathf.Max(0,40-palms-Mathf.Max(0,roadside-16)));
        }
        // Coastal groves need adjacent sea, not merely low-elevation inland terrain.
        // Sample the immutable raw sea surface in eight radial directions.
        static bool Coastal(MapData map,float x,float z){
            if(!map.Contains(x,z)||map.RawHeight(x,z)<1.2f)return false;
            for(int i=0;i<8;i++){
                float a=i*Mathf.PI/4f,dx=Mathf.Cos(a),dz=Mathf.Sin(a);
                for(int j=0;j<2;j++){
                    float r=j==0?55:125;
                    float xx=x+dx*r,zz=z+dz*r;
                    if(map.Contains(xx,zz)&&map.RawHeight(xx,zz)<-.6f)return true;
                }
            }return false;
        }
        // Sunny beaches / headlands, coherent patch density, no POI or track obstruction.
        // Total supplemental grove budget remains 40 trees/tile across palms+hero trees.
        static int CoastalGrove(MapData map,float x0,float z0,float tile,WoodlandCards woodland,List<Vector3> pv,List<int> pt,List<Color> pc,List<TerrainStream.Obstacle> obs){
            const float spacing=20f;int extra=0;
            for(int j=Mathf.FloorToInt(z0/spacing)-1;j<=Mathf.FloorToInt((z0+tile)/spacing)+1;j++)
            for(int i=Mathf.FloorToInt(x0/spacing)-1;i<=Mathf.FloorToInt((x0+tile)/spacing)+1;i++){
                if(extra>=30)return extra;
                uint seed=unchecked((uint)((i*73856093)^(j*19349663)^5639));
                float x=(i+.5f)*spacing+(Rand(ref seed)-.5f)*8f,z=(j+.5f)*spacing+(Rand(ref seed)-.5f)*8f;
                if(x<x0||x>=x0+tile||z<z0||z>=z0+tile)continue;
                float h=map.Ground(x,z);
                if(h<1.6f||h>25||!Dry(map,x,z,h)||NearPoi(x,z,38)||!Coastal(map,x,z))continue;
                float patch=Smooth(.23f,.69f,Noise(x*.004f+94,z*.004f+13));
                patch*=1-Smooth(16,25,h);
                if(Rand(ref seed)>patch*.92f||map.GroundNormal(x,z).y<.82f)continue;
                float scale=Mathf.Lerp(1.7f,2.6f,Rand(ref seed)),yaw=Rand(ref seed)*6.283f,tint=Rand(ref seed),radius=.26f*scale;
                float dist=999,roadH=h;if(map.NearRoad(x,z,out float rh,out float d)){dist=d;roadH=rh;}
                if(dist<MapData.RoadHalfWidth(roadH,z)+radius+1.5f)continue;
                bool free=true;foreach(var o in obs){float dx=x-o.Position.x,dz=z-o.Position.y;float clearance=radius+o.Radius+.6f;if(dx*dx+dz*dz<clearance*clearance){free=false;break;}}
                if(!free)continue;
                var p=new Vector3(x-x0,h-.3f,z-z0);
                woodland.Add(p,5,scale,yaw,tint);Tree(pv,pt,pc,p,5,scale,yaw,tint);
                obs.Add(new TerrainStream.Obstacle(x,z,radius));extra++;
            }
            return extra;
        }
        // Actual old-growth tree tunnel. Sample the stored road itself rather than
        // random forest patches, then place thick trunks outside the drivable lane.
        // Every root is screened against the closest existing road, even in junctions.
        // Overhanging branches deliberately cross the trail only well above car height.
        static int RoadCanopy(MapData map,float x0,float z0,float tile,WoodlandCards woodland,List<Vector3> pv,List<int> pt,List<Color> pc,List<TerrainStream.Obstacle> obs,int budget){
            int count=0,understory=0,kx=Mathf.FloorToInt(x0/tile),kz=Mathf.FloorToInt(z0/tile);
            for(int dz=-1;dz<=1;dz++)for(int dx=-1;dx<=1;dx++)
            foreach(int i in map.RoadSegmentsIn(kx+dx,kz+dz,tile)){
                if(count>=budget)return count;
                if(i%7!=0)continue;
                Vector3 a=map.Route[i],b=map.Route[i+1];
                float vx=b.x-a.x,vz=b.z-a.z,len=Mathf.Sqrt(vx*vx+vz*vz);
                if(len<.1f||len>32f)continue;
                float mx=(a.x+b.x)*.5f,mz=(a.z+b.z)*.5f,roadY=(a.y+b.y)*.5f;
                if(roadY<9||roadY>230f||(roadY>170&&mz>1100)||NearPoi(mx,mz,48))continue;
                float tx=vx/len,tz=vz/len,sx=-tz,sz=tx;
                for(int side=-1;side<=1;side+=2){
                    if(count>=budget)return count;
                    uint seed=unchecked((uint)(i*73856093)^(uint)(side*19349663)^6299u);
                    float scale=Mathf.Lerp(2.7f,3.55f,Rand(ref seed)),radius=.76f*scale;
                    float bias=Rand(ref seed)*3.2f,tint=Rand(ref seed),halfWidth=MapData.RoadHalfWidth(roadY,mz);
                    // Exactly one deterministic offset per side: tile-boundary
                    // ownership cannot create duplicate fallback trees.
                    {
                        float setback=halfWidth+radius+2.3f+bias;
                        float x=mx+sx*side*setback,z=mz+sz*side*setback;
                        if(x<x0||x>=x0+tile||z<z0||z>=z0+tile)continue;
                        float h=map.Ground(x,z);
                        if(h<9||h>236||!Dry(map,x,z,h)||NearPoi(x,z,43)||map.GroundNormal(x,z).y<.71f)continue;
                        if(h<26&&Coastal(map,x,z))continue;
                        if(!map.NearRoad(x,z,out float rh,out float dist))continue;
                        if(dist<MapData.RoadHalfWidth(rh,z)+radius+1.6f||dist>19)continue;
                        // At least 5.8m vertical separation from the road at the
                        // lowest fork. Apply to both original route and nearest trail.
                        if(h-.25f+3.8f*scale<Mathf.Max(roadY,rh)+5.8f)continue;
                        if(Mathf.Abs(h-roadY)>9f)continue;
                        bool free=true;
                        foreach(var o in obs){
                            float ox=x-o.Position.x,oz=z-o.Position.y,min=Mathf.Max(5.8f,radius+o.Radius+.8f);
                            if(ox*ox+oz*oz<min*min){free=false;break;}
                        }
                        if(!free)continue;
                        float yaw=Mathf.Atan2(-(mz-z),mx-x);
                        var p=new Vector3(x-x0,h-.25f,z-z0);
                        woodland.Add(p,7,scale,yaw,tint);
                        OldGrowthLOD(pv,pt,pc,p,scale,yaw,tint);
                        obs.Add(new TerrainStream.Obstacle(x,z,radius));count++;
                        // Tall fern fans and low crowns frame the shoulder but remain
                        // outside the route clearance, no new colliders or renderers.
                        for(int fern=-1;fern<=1;fern+=2){
                            if(understory>=40)break;
                            float fx=x+(mx-x)*.22f+tx*fern*3.25f,fz=z+(mz-z)*.22f+tz*fern*3.25f;
                            float fs=Mathf.Lerp(.95f,1.35f,Rand(ref seed));
                            if(fx<x0||fx>=x0+tile||fz<z0||fz>=z0+tile)continue;
                            float fh=map.Ground(fx,fz);
                            if(!Dry(map,fx,fz,fh)||NearPoi(fx,fz,40))continue;
                            if(map.NearRoad(fx,fz,out float frh,out float fd)&&fd<MapData.RoadHalfWidth(frh,fz)+fs*1.65f+.45f)continue;
                            woodland.AddUnderstory(new Vector3(fx-x0,fh-.02f,fz-z0),yaw+fern*.8f,tint,fs);understory++;
                        }
                    }
                }
            }
            return count;
        }
        // Elongated canopy silhouette pointing toward the trail. Far tiles retain
        // an uninterrupted forest skyline without the expensive alpha card canopy.
        static void OldGrowthLOD(List<Vector3> v,List<int> t,List<Color> c,Vector3 p,float s,float yaw,float tint){
            Color bark=Tint(new Color(.29f,.22f,.13f),.8f+tint*.25f),leaf=Tint(new Color(.17f,.34f,.15f),.83f+tint*.22f);
            Vector3 d=new(Mathf.Cos(yaw),0,-Mathf.Sin(yaw));
            Vector3 p1=p+(d*.18f+Vector3.up*3.8f)*s,p2=p+(d*.65f+Vector3.up*7.7f)*s;
            PalmTrunkLOD(v,t,c,p,p1,.76f*s,.42f*s,bark);
            PalmTrunkLOD(v,t,c,p1,p2,.42f*s,.14f*s,bark);
            Rock(v,t,c,p+(d*3.5f+Vector3.up*7.25f)*s,new Vector3(3.2f,2.1f,2.55f)*s,-yaw,tint,false,leaf);
            Rock(v,t,c,p+(-d*.95f+Vector3.up*7f)*s,new Vector3(3.3f,2.25f,3.1f)*s,-yaw,tint,false,leaf);
        }
        static void Grove(MapData map,float x0,float z0,float tile,WoodlandCards woodland,List<Vector3> pv,List<int> pt,List<Color> pc,List<TerrainStream.Obstacle> obs,int budget){
            const float spacing=20f;
            int extra=0,understory=0;
            for(int j=Mathf.FloorToInt(z0/spacing)-1;j<=Mathf.FloorToInt((z0+tile)/spacing)+1;j++)
            for(int i=Mathf.FloorToInt(x0/spacing)-1;i<=Mathf.FloorToInt((x0+tile)/spacing)+1;i++){
                uint seed=unchecked((uint)((i*73856093)^(j*19349663)^2791));
                float x=(i+.5f)*spacing+(Rand(ref seed)-.5f)*10f,z=(j+.5f)*spacing+(Rand(ref seed)-.5f)*10f;
                if(x<x0||x>=x0+tile||z<z0||z>=z0+tile)continue;
                float h=map.Ground(x,z);if(h<5||h>215||!Dry(map,x,z,h)||NearPoi(x,z,38))continue;
                float patch=Smooth(.22f,.63f,Noise(x*.0024f+73,z*.0024f-37))*Smooth(.08f,.50f,Noise(x*.009f+11,z*.009f+61));
                if(h<26&&Coastal(map,x,z))patch*=.20f;
                patch*=1-Smooth(155,215,h);
                if(Rand(ref seed)>patch*.92f||map.GroundNormal(x,z).y<.76f)continue;
                float scale=Mathf.Lerp(2.65f,3.8f,Rand(ref seed)),yaw=Rand(ref seed)*6.283f,tint=Rand(ref seed);
                float radius=.51f*scale;
                float dist=999,roadH=h;if(map.NearRoad(x,z,out float rh,out float d)){dist=d;roadH=rh;}
                if(dist<MapData.RoadHalfWidth(roadH,z)+radius+1.6f)continue;
                // Keep the new root circle clear of existing trunks/rocks in the current tile.
                bool free=true;foreach(var o in obs){float dx=x-o.Position.x,dz=z-o.Position.y;float clearance=radius+o.Radius+.6f;if(dx*dx+dz*dz<clearance*clearance){free=false;break;}}
                if(!free||extra>=budget)continue;
                var p=new Vector3(x-x0,h-.3f,z-z0);
                woodland.Add(p,6,scale,yaw,tint);
                HeroLOD(pv,pt,pc,p,scale,yaw,tint);
                obs.Add(new TerrainStream.Obstacle(x,z,radius));extra++;
                // Ferns and small leaf fans live in the detailed mesh only. No
                // extra renderer, per-object allocation, collider or distant cost.
                if(understory<24){
                    float fx=x+Mathf.Cos(yaw)*4.5f,fz=z+Mathf.Sin(yaw)*4.5f;
                    if(fx>=x0&&fx<x0+tile&&fz>=z0&&fz<z0+tile&&(!map.NearRoad(fx,fz,out float frh,out float fd)||fd>MapData.RoadHalfWidth(frh,fz)+1.2f)){
                        float fh=map.Ground(fx,fz);if(Dry(map,fx,fz,fh)&&map.GroundNormal(fx,fz).y>.74f){
                            woodland.AddUnderstory(new Vector3(fx-x0,fh-.02f,fz-z0),yaw,tint);understory++;
                        }
                    }
                }
            }
        }
        // Three broad crown lobes, cheap distant silhouette (77 triangles).
        static void HeroLOD(List<Vector3> v,List<int> t,List<Color> c,Vector3 p,float s,float yaw,float tint){
            Color bark=Tint(new Color(.29f,.22f,.13f),.8f+tint*.25f),leaf=Tint(new Color(.19f,.36f,.16f),.82f+tint*.24f);
            Tube(v,t,c,p,.51f*s,.12f*s,6.6f*s,yaw,bark);
            Rock(v,t,c,p+Vector3.up*6.9f*s,new Vector3(3.1f,2.1f,3.1f)*s,yaw,tint,false,leaf);
            for(int i=0;i<2;i++){float a=yaw+i*Mathf.PI;
                Rock(v,t,c,p+new Vector3(Mathf.Cos(a)*2.1f,6.05f,Mathf.Sin(a)*2.1f)*s,new Vector3(2.15f,1.65f,2.15f)*s,a,tint,false,leaf);
            }
        }
        static Color Tint(Color a,float f){a.r*=f;a.g*=f;a.b*=f;a.a=0;return a;}
        static void Tree(List<Vector3> v,List<int> t,List<Color> c,Vector3 p,int k,float s,float yaw,float tint){
            Color bark=Tint(k==4?new Color(.78f,.75f,.66f):new Color(.36f,.26f,.17f),.85f+tint*.28f);
            Color green=Tint(k==2?new Color(.17f,.32f,.16f):new Color(.26f,.46f,.19f),.8f+tint*.35f);
            if(k==2){Tube(v,t,c,p,.34f*s,.07f*s,8.8f*s,yaw,bark);for(int j=0;j<5;j++){float f=j/4f;Tube(v,t,c,p+Vector3.up*(2.2f+f*4.6f)*s,(2.7f*(1-f*.82f)+.25f)*s,0,(3.4f-f*1.9f)*s,yaw,Tint(green,.85f+f*.2f));}}
            else if(k==3){Tube(v,t,c,p,.30f*s,.14f*s,4.4f*s,yaw,bark);for(int j=0;j<4;j++){float a=yaw+j*Mathf.PI/2;Branch(v,t,c,p+Vector3.up*s*(2.6f+j*.3f),p+new Vector3(Mathf.Cos(a)*1.3f,4.4f,Mathf.Sin(a)*1.3f)*s,.10f*s,bark);}}
            else if(k==5){
                // Curved crown in the existing cheap distant mesh: two tapered
                // trunk sections + six two-segment arched leaf ribbons.
                Vector3 lean=new Vector3(Mathf.Cos(yaw),0,Mathf.Sin(yaw));
                Vector3 a0=p,a1=p+(lean*.38f+Vector3.up*3.3f)*s,a3=p+(lean*1.1f+Vector3.up*6.25f)*s;
                PalmTrunkLOD(v,t,c,a0,a1,.25f*s,.19f*s,bark);
                PalmTrunkLOD(v,t,c,a1,a3,.19f*s,.13f*s,bark);
                for(int i=0;i<6;i++){
                    float a=yaw+i*6.283f/6,cs=Mathf.Cos(a),sn=Mathf.Sin(a);
                    Vector3 d=new(cs,0,sn),side=new(-sn,0,cs);
                    Vector3 mid=a3+(d*1.42f+Vector3.up*.72f)*s,end=a3+(d*2.95f-Vector3.up*.72f)*s;
                    PalmRibbonLOD(v,t,c,a3,mid,side,.10f*s,.57f*s,green);
                    PalmRibbonLOD(v,t,c,mid,end,side,.57f*s,.025f*s,Tint(green,.91f));
                }
            }
            else{float h=k==0?8.4f:k==4?5.8f:3.6f;Tube(v,t,c,p,(k==0?.26f:k==4?.18f:.34f)*s,.08f*s,h*s,yaw,bark);
                int n=k==0?5:4;for(int i=0;i<n;i++){float a=yaw+i*2.39996f;float yy=k==0?3.3f+i*1.2f:k==4?4f+i*.6f:3.5f+i*.42f;
                    float r=k==0?1.2f:k==4?.95f:1.6f;Rock(v,t,c,p+new Vector3(Mathf.Cos(a)*r*.40f,yy,Mathf.Sin(a)*r*.40f)*s,new Vector3(r,r*.85f,r)*s,a,tint,false,green);}
            }
        }
        static void PalmRibbonLOD(List<Vector3> v,List<int> t,List<Color> c,Vector3 a,Vector3 b,Vector3 side,float ra,float rb,Color col){
            // Duplicate the back face so both sky and ground views see the palms.
            int k=v.Count;for(int f=0;f<2;f++)foreach(var q in new[]{a-side*ra,a+side*ra,b-side*rb,b+side*rb}){v.Add(q);c.Add(col);}
            t.AddRange(new[]{k,k+2,k+1,k+1,k+2,k+3,k+4,k+5,k+6,k+5,k+7,k+6});
        }
        static void PalmTrunkLOD(List<Vector3> v,List<int> t,List<Color> c,Vector3 a,Vector3 b,float ra,float rb,Color col){
            const int n=6;int k=v.Count;Vector3 axis=(b-a).normalized;
            Vector3 side=Vector3.Cross(axis,Vector3.right).normalized,cross=Vector3.Cross(side,axis);
            for(int j=0;j<2;j++)for(int i=0;i<n;i++){float angle=i*6.283185f/n;Vector3 dir=side*Mathf.Cos(angle)+cross*Mathf.Sin(angle);v.Add((j==0?a:b)+dir*(j==0?ra:rb));c.Add(col);}
            for(int i=0;i<n;i++){int q=(i+1)%n;t.AddRange(new[]{k+i,k+n+i,k+q,k+q,k+n+i,k+n+q});}
        }
        static void Tube(List<Vector3> v,List<int> t,List<Color> c,Vector3 p,float r0,float r1,float h,float yaw,Color col){
            const int n=7;int j=v.Count;for(int y=0;y<2;y++)for(int i=0;i<n;i++){float a=yaw+i*6.283f/n,r=y==0?r0:r1;v.Add(p+new Vector3(Mathf.Cos(a)*r,y*h,Mathf.Sin(a)*r));c.Add(col);}
            for(int i=0;i<n;i++){int k=(i+1)%n;t.AddRange(new[]{j+i,j+n+i,j+k,j+k,j+n+i,j+n+k});}
        }
        static void Branch(List<Vector3> v,List<int> t,List<Color> c,Vector3 a,Vector3 b,float w,Color col){
            Vector3 d=(b-a).normalized,r=Vector3.Cross(Vector3.up,d).normalized*w,u=Vector3.Cross(d,r).normalized*w*.36f;int j=v.Count;
            foreach(var p in new[]{a-r-u,a+r-u,a+r+u,a-r+u,b-r*.1f-u*.1f,b+r*.1f-u*.1f,b+r*.1f+u*.1f,b-r*.1f+u*.1f}){v.Add(p);c.Add(col);}
            t.AddRange(new[]{j,j+4,j+1,j+1,j+4,j+5,j+1,j+5,j+2,j+2,j+5,j+6,j+2,j+6,j+3,j+3,j+6,j+7,j+3,j+7,j,j,j+7,j+4});
        }
        static void Rock(List<Vector3> v,List<int> t,List<Color> c,Vector3 p,Vector3 r,float yaw,float tint,bool red,Color? foliage=null){
            int j=v.Count;Color baseColor=foliage??(red?new Color(.66f,.40f,.25f):new Color(.57f,.54f,.49f));float cs=Mathf.Cos(yaw),sn=Mathf.Sin(yaw);const int sides=7;
            for(int ring=0;ring<2;ring++)for(int k=0;k<sides;k++){float a=k*6.283f/sides+ring*.3f;float q=(.75f+.35f*Hash(k,Mathf.RoundToInt(tint*251)+ring*13))*(ring==0?.85f:.68f);float xx=Mathf.Cos(a)*r.x*q,zz=Mathf.Sin(a)*r.z*q;v.Add(p+new Vector3(xx*cs-zz*sn,ring==0?-.22f*r.y:.48f*r.y,xx*sn+zz*cs));c.Add(Tint(baseColor,.78f+.27f*Hash(k+31,ring+15)));}
            v.Add(p+Vector3.up*r.y*.90f);c.Add(Tint(baseColor,1.08f));for(int k=0;k<sides;k++){int l=(k+1)%sides;t.AddRange(new[]{j+k,j+sides+k,j+l,j+l,j+sides+k,j+sides+l,j+sides+k,j+2*sides,j+sides+l});}
        }
    }
}
