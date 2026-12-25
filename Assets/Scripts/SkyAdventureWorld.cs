using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace AmiriOffroad.Native {
    // Separate floating-world campaign. All driving height samples are taken
    // from the exact triangles visible on the island tops and bridge decks.
    // The hanging cliffs, vegetation and cloud ocean never act as solid ground.
    public sealed class SkyAdventureWorld : MonoBehaviour {
        const int Count=SkyStageLayout.Count;
        const float Grid=2.5f,Gate=84f;
        static readonly float[] Y=SkyStageLayout.Expand(new[]{180f,196f,212f,233f,254f,280f},SkyStageLayout.Elevation);
        static readonly float[] Rise=SkyStageLayout.Expand(new[]{0f,0f,18f,12f,8f,13f},SkyStageLayout.Rise);
        static readonly float[] RX=SkyStageLayout.Expand(new[]{88f,98f,104f,106f,112f,110f},SkyStageLayout.RX),RZ=SkyStageLayout.Expand(new[]{94f,96f,92f,95f,98f,96f},SkyStageLayout.RZ);
        static readonly float[] RoadWidth=SkyStageLayout.Expand(new[]{3.8f,3.3f,2.85f,2.7f,2.85f,2.65f},SkyStageLayout.HalfWidth);
        static readonly float[] RoadBend=SkyStageLayout.Expand(new[]{13f,63f,21f,-48f,25f,34f},SkyStageLayout.Bend),RoadHump=SkyStageLayout.Expand(new[]{3f,5.5f,8f,0f,0f,0f},SkyStageLayout.Hump);
        // Stage weather is stored by renderer, never copied from the player's weather.
        static readonly string[] AppearanceKeys={"_PhotoQuality"};
        readonly Island[] islands=new Island[Count];
        readonly Bridge[] bridges=new Bridge[Count-1];
        Material terrainSource,roadSource,landMaterial,deckMaterial,stoneMaterial,crystalMaterial,timberMaterial,snowVolumeMaterial,weatherParticleMaterial;
        bool initialized;
        float streamRetryAt,appearanceRetryAt;
        int bridgePhase,checkpointPhase,mudPhase;float precisionHold;
        bool driverKnown;Vector3 lastDriver;
        readonly Vector2[] mudContactPrevious=new Vector2[4];readonly bool[] mudContactPrior=new bool[4];
        MeshRenderer targetBeacon;readonly List<Mesh> targetMeshes=new List<Mesh>();
        public int StageCount=>Count;
        public static bool IsRedCanyon(int stage)=>stage>=6&&stage<=15;
        public bool RedCanyon=>IsRedCanyon(CurrentStage);
        static readonly string[] StageNames={"MISTY FOREST","CLIFF WALK","ANCIENT RISE","HANGING PASS","WILD RIVER","FROZEN SUMMIT"};
        public string StageName=>SkyStageLayout.Added(CurrentStage)?SkyStageLayout.Name(CurrentStage):StageNames[Mathf.Clamp(CurrentStage,0,SkyStageLayout.OriginalCount-1)];
        // Explicit weather profiles of the six authored islands. New stages use a
        // bounded deterministic route profiles; no fixed-size indexing beyond the original map.
        public static IslandEnvironment.Weather WeatherForStage(int i){
            if(IsRedCanyon(i))return i%3==0?IslandEnvironment.Weather.Sand:IslandEnvironment.Weather.Clear;
            switch(i){
                case 0:return IslandEnvironment.Weather.Fog;
                case 1:return IslandEnvironment.Weather.Clear;
                case 2:return IslandEnvironment.Weather.Rain;
                case 3:return IslandEnvironment.Weather.Sand;
                case 4:return IslandEnvironment.Weather.Rain;
                case 5:return IslandEnvironment.Weather.Snow;
                default:
                    // Assign each new stage a deterministic climate consistent
                    // with its actual route hazards, not a player weather menu.
                    int region=Mathf.Max(0,i-SkyStageLayout.OriginalCount)/8;
                    switch(SkyStageLayout.Type(i)){
                        case SkyStageLayout.Kind.Alpine:return IslandEnvironment.Weather.Snow;
                        case SkyStageLayout.Kind.Ford:
                        case SkyStageLayout.Kind.Mud:return IslandEnvironment.Weather.Rain;
                        case SkyStageLayout.Kind.Shelf:return region%2==0?IslandEnvironment.Weather.Fog:IslandEnvironment.Weather.Sand;
                        case SkyStageLayout.Kind.Broken:return region%2==0?IslandEnvironment.Weather.Sand:IslandEnvironment.Weather.Clear;
                        case SkyStageLayout.Kind.Causeway:return region%2==0?IslandEnvironment.Weather.Fog:IslandEnvironment.Weather.Clear;
                        case SkyStageLayout.Kind.Ridge:return region%2==0?IslandEnvironment.Weather.Clear:IslandEnvironment.Weather.Fog;
                        default:return region%2==0?IslandEnvironment.Weather.Clear:IslandEnvironment.Weather.Fog;
                    }
            }
        }
        public IslandEnvironment.Weather StageWeather=>WeatherForStage(CurrentStage);
        static bool IsSnowy(int stage)=>WeatherForStage(stage)==IslandEnvironment.Weather.Snow;
        static float StageSnow(int stage)=>IsSnowy(stage)?1f:0;
        static float StageWet(int stage)=>WeatherForStage(stage)==IslandEnvironment.Weather.Rain?.82f:0;
        public int VisualQuality {get;set;}=1;
        // Zero-based index. UI may show CurrentStage+1.
        public int CurrentStage{get;private set;}
        public bool Completed{get;private set;}
        public bool RouteReady=>IslandReady(CurrentStage)&&(CurrentStage==Count-1||(BridgeReady(CurrentStage)&&IslandReady(CurrentStage+1)));
        public Vector3 Spawn {
            get {
                float z=CenterZ(CurrentStage)-64f;
                return Point(CurrentStage,z);
            }
        }
        public Vector3 Forward {
            get {
                float z=CenterZ(CurrentStage)-64f;
                return (Point(CurrentStage,z+1)-Point(CurrentStage,z-1)).normalized;
            }
        }
        // Actual pending gate/bridge target, separate from the nearby safe
        // steering cue. Distances should never report the 6m lookahead as though
        // it were the remaining distance to a missed checkpoint.
        public Vector3 Target {
            get {
                if(MudTargetFirst(CurrentStage))return Point(CurrentStage,islands[CurrentStage].MudGates[mudPhase]);
                if(checkpointPhase<CheckpointCount(CurrentStage))return CheckpointPoint(CurrentStage,checkpointPhase);
                if(CurrentStage<Count-1){
                    float start=CenterZ(CurrentStage)+Gate,end=CenterZ(CurrentStage+1)-Gate;
                    if(bridgePhase==0)return BridgePoint(CurrentStage,start+8f);
                    if(bridgePhase==1)return BridgePoint(CurrentStage,(start+end)*.5f);
                    if(bridgePhase==2)return BridgePoint(CurrentStage,end-8f);
                    return Point(CurrentStage+1,end+8f);
                }
                return Point(CurrentStage,CenterZ(CurrentStage)+68f);
            }
        }
        public Vector3 Exit=>GuideTo(Target);
        void LateUpdate(){
            if(!initialized||!RouteReady||Completed){if(targetBeacon)targetBeacon.enabled=false;return;}
            if(!targetBeacon&&deckMaterial){
                // Double-sided, crossed downward chevrons are legible from
                // either direction without collisions or invisible barriers.
                var p=new List<Vector3>();var t=new List<int>();var c=new List<Color>();
                for(int plane=0;plane<2;plane++){
                    Vector3 side=plane==0?Vector3.right:Vector3.forward;
                    int k=p.Count;
                    p.Add(Vector3.up*.70f);p.Add(Vector3.up*2.05f-side*.68f);p.Add(Vector3.up*1.66f);
                    p.Add(Vector3.up*.70f);p.Add(Vector3.up*1.66f);p.Add(Vector3.up*2.05f+side*.68f);
                    for(int j=0;j<6;j++)c.Add(j==0||j==3?new Color(1f,.89f,.24f,0):new Color(1f,.57f,.10f,0));
                    t.AddRange(new[]{k,k+1,k+2,k,k+2,k+1,k+3,k+4,k+5,k+3,k+5,k+4});
                }
                targetBeacon=MakeMesh(transform,"Active route checkpoint - visual arrow only",deckMaterial,p,t,c,null,targetMeshes);
            }
            if(targetBeacon){targetBeacon.enabled=true;targetBeacon.transform.position=Target;}
        }
        // Use intermediate points on the actual lane instead of an arrow through
        // a mountain or the abyss. The exact checkpoint remains the final target.
        Vector3 RoutePoint(int i,float z){
            if(i<Count-1&&z>=CenterZ(i)+Gate&&z<=CenterZ(i+1)-Gate)return BridgePoint(i,z);
            if(i<Count-1&&z>CenterZ(i+1)-Gate)return Point(i+1,z);
            return Point(i,z);
        }
        Vector3 GuideTo(Vector3 target){
            if(!driverKnown)return target;
            int i=CurrentStage;
            // When a driver goes off the winding trail, reacquire its closest
            // actual section first. A straight arrow to a distant gate otherwise
            // points across the cliff or mountain on the switchbacks.
            float minZ=CenterZ(i)-Gate,maxZ=i<Count-1?CenterZ(i+1)+Gate:CenterZ(i)+Gate;
            Vector3 nearest=RoutePoint(i,Mathf.Clamp(lastDriver.z,minZ,maxZ));
            float best=(new Vector2(nearest.x-lastDriver.x,nearest.z-lastDriver.z)).sqrMagnitude;
            if(best>2.25f)for(float z=Mathf.Max(minZ,lastDriver.z-18f);z<=Mathf.Min(maxZ,lastDriver.z+18f);z+=1.5f){
                Vector3 p=RoutePoint(i,z);float d=(new Vector2(p.x-lastDriver.x,p.z-lastDriver.z)).sqrMagnitude;
                if(d<best){best=d;nearest=p;}
            }
            if(best>6.25f)return nearest;
            if(Mathf.Abs(target.z-lastDriver.z)<=5f)return target;
            return RoutePoint(i,Mathf.MoveTowards(nearest.z,target.z,6f));
        }
        static float BridgeCurve(int i)=>SkyStageLayout.Added(i)?SkyStageLayout.BridgeCurve(i):i==0?1.9f:i==1?-2.3f:i%2==0?2.8f:-3.1f;
        const float BridgeLength=300f-2f*Gate;
        static readonly int BridgeRows=Mathf.CeilToInt(BridgeLength/1.8f)+1;
        static Vector3 BridgeRow(int i,int row){
            float u=row/(BridgeRows-1f),wave=Mathf.Sin(Mathf.PI*u);wave*=wave;
            return new Vector3(BridgeCurve(i)*wave,Mathf.Lerp(Y[i]+Rise[i],Y[i+1],u)+1.4f*wave,CenterZ(i)+Gate+BridgeLength*u);
        }
        static Vector3 BridgePoint(int i,float z){
            // Exactly the same linear row interpolation as Bridge.Sample and the
            // two rendered triangles, including the portions buried into each cap.
            float f=Mathf.Clamp01((z-CenterZ(i)-Gate)/BridgeLength)*(BridgeRows-1);
            int row=Mathf.Min(BridgeRows-2,Mathf.FloorToInt(f));
            Vector3 p=Vector3.Lerp(BridgeRow(i,row),BridgeRow(i,row+1),Mathf.Clamp01(f-row));
            p.z=z;return p;
        }
        static float BridgeLandingHeight(int i,float z){
            // Extrapolate the first/last deck row onto the inner cap so the
            // 2.5m ground grid also matches the exact join, rather than linearly
            // interpolating a flat vertex to a sloping one across the deck edge.
            float f=(z-CenterZ(i)-Gate)/BridgeLength*(BridgeRows-1);
            int row=Mathf.Clamp(Mathf.FloorToInt(f),0,BridgeRows-2);
            return Mathf.LerpUnclamped(BridgeRow(i,row).y,BridgeRow(i,row+1).y,f-row);
        }
        static float CenterZ(int i)=>i*300f;
        // Add authored driving-school maneuvers after the original route gates,
        // on the broad northern apron. Keep every original checkpoint and bridge.
        static int TrailGateCount(int i)=>SkyStageLayout.Added(i)?SkyStageLayout.GateCount(i):2;
        static int PrecisionKind(int i)=>!SkyStageLayout.Added(i)?-1:(i-SkyStageLayout.OriginalCount)%3;
        static int PrecisionCount(int i)=>PrecisionKind(i)==0?3:PrecisionKind(i)==1?2:PrecisionKind(i)==2?1:0;
        static int CheckpointCount(int i)=>TrailGateCount(i)+PrecisionCount(i);
        static bool MudStage(int i)=>i==0||i==4||SkyStageLayout.HasMud(i);
        static float MudBegin(int i)=>CenterZ(i)+(i==0?-24f:i==4?6f:SkyStageLayout.MudBegin(i));
        static float MudEnd(int i)=>CenterZ(i)+(i==0?-8f:i==4?25f:SkyStageLayout.MudEnd(i));
        bool MudPending(int i)=>islands[i]!=null&&mudPhase<islands[i].MudGates.Count;
        int MudCompletedCount(int i){
            var contacts=islands[i]?.MudContacts;if(contacts==null)return 0;
            int completed=0;foreach(byte mask in contacts)if(mask==3)completed++;
            return completed;
        }
        bool MudTargetFirst(int i){
            if(!MudPending(i))return false;
            // Earlier regular flags can still guide the driver to the mud entry.
            // Once the next flag lies beyond the mud, always guide the muddy lane.
            return (driverKnown&&lastDriver.z>=MudBegin(i)-5f)||checkpointPhase>=TrailGateCount(i)||islands[i].MudGates[mudPhase]<=CheckpointZ(i,checkpointPhase);
        }
        static float CheckpointZ(int i,int gate){
            int step=gate-TrailGateCount(i);
            if(step<0)return CenterZ(i)+(SkyStageLayout.Added(i)?SkyStageLayout.GateZ(i,gate):i==1?(gate==0?-12f:24f):(gate==0?-28f:28f));
            int kind=PrecisionKind(i);
            return CenterZ(i)+(kind==0?54f+step*10f:kind==1?(step==0?74f:59f):68f);
        }
        static float CheckpointX(int i,int gate){
            int step=gate-TrailGateCount(i);float z=CheckpointZ(i,gate);
            return RoadX(i,z)+(step>=0&&PrecisionKind(i)==0?(step%2==0?1.2f:-1.2f):0);
        }
        Vector3 CheckpointPoint(int i,int gate){
            float z=CheckpointZ(i,gate),x=CheckpointX(i,gate),y=RoadY(i,z);
            if(islands[i]!=null&&islands[i].Sample(x,z,out float h,out _))y=h;
            return new Vector3(x,y,z);
        }
        public string ChallengeInstruction {
            get {
                if(!RouteReady)return !IslandReady(CurrentStage)?"LOADING STAGE "+(CurrentStage+1)+" - WAIT":!BridgeReady(CurrentStage)?"LOADING BRIDGE TO STAGE "+(CurrentStage+2)+" - WAIT":"LOADING STAGE "+(CurrentStage+2)+" - WAIT";
                if(MudTargetFirst(CurrentStage)){
                    bool back=driverKnown&&lastDriver.z>islands[CurrentStage].MudGates[mudPhase]+3.8f;
                    return "MUD "+MudCompletedCount(CurrentStage)+"/"+islands[CurrentStage].MudGates.Count+" PASSED - "+(back?"RETURN":"DRIVE");
                }
                int step=checkpointPhase-TrailGateCount(CurrentStage);
                if(step<0)return "FOLLOW TRAIL - CHECKPOINT "+(checkpointPhase+1)+"/"+TrailGateCount(CurrentStage);
                if(checkpointPhase>=CheckpointCount(CurrentStage))return CurrentStage==Count-1?"FOLLOW TRAIL TO FINISH":"FOLLOW BRIDGE TO STAGE "+(CurrentStage+2);
                // The actual bridge remains available to turn back if a precision
                // gate was missed. Do not silently send the player onto a dead end.
                bool beyond=driverKnown&&lastDriver.z>CenterZ(CurrentStage)+Gate+5f;
                int kind=PrecisionKind(CurrentStage);
                return (beyond?"RETURN - ":"")+(kind==0?"SLOW SLALOM "+(step+1)+"/3":kind==1?(step==0?"DRIVE TO FAR GATE":"REVERSE TO BLUE GATE"):"PARK AND HOLD");
            }
        }
        bool PrecisionPassed(Vector3 player,VehicleMotor vehicle,Vector3 cp){
            if(!vehicle)return false;
            int kind=PrecisionKind(CurrentStage),step=checkpointPhase-TrailGateCount(CurrentStage);
            Vector3 flat=Vector3.ProjectOnPlane(vehicle.transform.forward,Vector3.up).normalized;
            float signed=vehicle.Speed,actual=vehicle.WaterMotion.magnitude;
            float tangent=RoadX(CurrentStage,cp.z+.5f)-RoadX(CurrentStage,cp.z-.5f);
            Vector3 lane=new Vector3(tangent,0,1).normalized;
            bool aligned=Vector3.Dot(flat,lane)>(kind==0?.65f:.88f);
            bool inside=Mathf.Abs(player.x-cp.x)<.90f&&Mathf.Abs(player.z-cp.z)<1.35f&&aligned&&vehicle.GroundedWheels>=3
                &&islands[CurrentStage].Sample(player.x,player.z,out float ground,out _)&&Mathf.Abs(player.y-ground)<3f;
            if(kind==0)return inside&&signed>.15f&&actual<3.6f;
            if(kind==1)return inside&&actual<3.6f&&(step==0?signed>.15f:signed<-.15f);
            if(inside&&actual<.18f)precisionHold+=Mathf.Min(.1f,Time.deltaTime);else precisionHold=0;
            return precisionHold>=.8f;
        }
        // Spatially bounded samples are independent of campaign length.
        static int CandidateIsland(float z)=>Mathf.Clamp(Mathf.RoundToInt(z/300f),0,Count-1);
        static int CandidateBridge(float z)=>Mathf.Clamp(Mathf.FloorToInt(z/300f),0,Count-2);
        static Vector3 Center(int i)=>new Vector3(0,Y[i],CenterZ(i));
        static float S(float a,float b,float x){float t=Mathf.Clamp01((x-a)/(b-a));return t*t*(3-2*t);}
        static float RoadX(int i,float z){
            float d=z-CenterZ(i);
            // Follow the deck center even on the cap's overlap/landing.
            if(i>0&&d< -Gate)return BridgePoint(i-1,z).x;
            if(i<Count-1&&d>Gate)return BridgePoint(i,z).x;
            if(SkyStageLayout.Added(i))return SkyStageLayout.RoadX(i,d);
            if(Mathf.Abs(d)>=70f)return 0;
            float t=(d+70f)/140f,window=Mathf.Sin(Mathf.PI*t);
            if(i==1||i==3)return RoadBend[i]*window*window;
            float cycles=i==0||i==4?4f:i==5?3f:2f;
            return RoadBend[i]*Mathf.Sin(t*Mathf.PI*cycles)*window*window;
        }
        static float RoadY(int i,float z){
            // Both cap landings overlap each bridge. Formerly only the incoming
            // cap followed the deck, leaving the flat northern cap hanging over
            // a descending bridge. Its abrupt lip could be over 4m above the
            // invisible deck from stage 7 onward. Sample the exact shared ramp
            // on both ends; a few centimeters of clearance keeps the visible
            // deck from z-fighting without adding a suspension-sized step.
            float start=CenterZ(i)+Gate,end=CenterZ(i)-Gate;
            if(i>0&&z<end+7f)return Mathf.Lerp(Y[i],BridgeLandingHeight(i-1,z)-.055f,1-S(end+2.5f,end+7f,z));
            if(i<Count-1&&z>start-7f)return Mathf.Lerp(Y[i]+Rise[i],BridgeLandingHeight(i,z)-.055f,S(start-7f,start-2.5f,z));
            if(SkyStageLayout.Added(i))return SkyStageLayout.RoadY(i,z-CenterZ(i));
            if(i>=2)return Y[i]+Rise[i]*S(-25f,40f,z-CenterZ(i));
            float u=Mathf.Clamp01((z-CenterZ(i)+70f)/140f);
            float hump=Mathf.Sin(u*Mathf.PI);
            return Y[i]+RoadHump[i]*hump*hump;
        }
        static float RadiusFactor(int i,float x,float z){
            float zz=z-CenterZ(i),nx=x/RX[i],nz=zz/RZ[i];
            float angle=Mathf.Atan2(nz,nx),r=Mathf.Sqrt(nx*nx+nz*nz);
            float edge=1f+.055f*Mathf.Sin(angle*3f+i*.91f)+.035f*Mathf.Cos(angle*7f+i*.8f);
            // A genuine cliff shelf on the second island: pinch its east rim
            // so the curved route runs close to the visible abyss.
            if(i==1&&x>0)edge*=1-.22f*S(.35f,.97f,Mathf.Cos(angle));
            if(i==3&&x<0)edge*=1-.19f*S(.35f,.97f,-Mathf.Cos(angle));
            // Gate regions keep a clean full-width platform extending past the bridge.
            if(Mathf.Abs(x)<14f&&Mathf.Abs(zz)>72f)edge=Mathf.Max(edge,1.005f);
            return r/edge;
        }
        // Native, steep karst towers sculpted from the actual island mesh.
        // All added height is masked out of a generous corridor around the exact road.
        static float KarstMass(float x,float z,float cx,float cz,float rx,float rz,float height,int seed){
            float nx=(x-cx)/rx,nz=(z-cz)/rz,r=Mathf.Sqrt(nx*nx+nz*nz);
            float a=Mathf.Atan2(nz,nx);
            float ragged=r*(1+.14f*Mathf.Sin(a*5+seed)+.08f*Mathf.Cos(a*9-seed));
            float core=(1-S(.34f,1.03f,ragged))*height;
            float skirt=(1-S(.76f,1.83f,r))*height*.18f;
            float crown=(1-S(.12f,.65f,r))*(3+5*Mathf.Sin(a*3+seed)*Mathf.Min(1,r*2));
            return Mathf.Max(0,core+skirt+crown);
        }
        static float KarstHeight(int i,float x,float zz){
            float a,b,c;
            if(i==0){
                a=KarstMass(x,zz,-44,-22,15,23,53,1);
                b=KarstMass(x,zz,50,9,19,17,70,3);
                c=KarstMass(x,zz,-55,46,18,13,46,5);
            }else if(i==1){
                a=KarstMass(x,zz,-47,-19,19,26,80,2);
                b=KarstMass(x,zz,-67,24,16,17,60,4);
                c=KarstMass(x,zz,73,-52,14,17,52,8);
            }else{
                a=KarstMass(x,zz,-59,-11,18,20,82,3);
                b=KarstMass(x,zz,53,15,21,24,69,7);
                c=KarstMass(x,zz,-35,54,14,17,50,9);
            }
            return Mathf.Max(a,Mathf.Max(b,c))+.24f*(a+b+c-Mathf.Max(a,Mathf.Max(b,c)));
        }
        // Rough track cross sections are part of the actual triangle mesh.
        // Protect the spawn, bridge seams, scenic lake masks and water fords.
        static float HazardWeight(int i,float z){
            float zz=z-CenterZ(i),weight=S(-59,-49,zz)*(1-S(53,65,zz));
            if(i==1||i==3)weight*=1-S(-43,-35,zz)*(1-S(43,50,zz));
            return weight;
        }
        static float TrailWidth(int i,float z){
            float zz=z-CenterZ(i);
            float taper=HazardWeight(i,z)*(.76f+.24f*Mathf.Sin(zz*.23f+i));
            float narrow=i<3?2.30f:i==4?2.24f:2.15f;
            if(SkyStageLayout.Added(i))return Mathf.Lerp(RoadWidth[i],SkyStageLayout.NarrowHalf(i),taper)*SkyStageLayout.WidthProjection(i,zz);
            return Mathf.Lerp(RoadWidth[i],Mathf.Min(RoadWidth[i],narrow),taper);
        }
        static float RoughTrail(int i,float x,float z){
            float zz=z-CenterZ(i),dx=x-RoadX(i,z),w=TrailWidth(i,z);
            float wetSafe=S(1.36f,1.78f,SkyShallowFord.Radius(i,x,z))*S(1.32f,1.65f,SkyCrystalBasin.Radius(i,x,z));
            float weight=HazardWeight(i,z)*(1-S(w+.35f,w+3.4f,Mathf.Abs(dx)))*wetSafe;
            float severity=SkyStageLayout.Added(i)?SkyStageLayout.Roughness(i):i==5?1.08f:1+.095f*i;
            // Larger but still bounded rolling hummocks and depressions. Do not
            // increase shoulder drop, road grade transitions, water or bridge seams.
            float grade=Mathf.Abs(RoadY(i,z+.5f)-RoadY(i,z-.5f))/LaneProjection(i,z);
            float extra=1-S(.18f,.34f,grade);
            float bump=(.105f+.030f*extra)*Mathf.Sin(zz*.91f+dx*.90f+i)+(.085f+.025f*extra)*Mathf.Sin(zz*.48f-dx*1.3f+i*.7f)+(.10f+.025f*extra)*Mathf.Cos(zz*.63f+dx*.83f);
            float rut=-(.16f+.045f*extra)*Mathf.Exp(-Mathf.Pow((Mathf.Abs(dx)-.86f)/.75f,2));
            float camber=.18f*Mathf.Sin(zz*.16f+i*.8f)*Mathf.Clamp(dx/Mathf.Max(1,w),-1,1);
            float shoulder=-.56f*S(w-.28f,w+1.55f,Mathf.Abs(dx));
            return weight*severity*(bump+rut+camber+shoulder);
        }
        static float LaneProjection(int i,float z){
            float tangent=RoadX(i,z+.5f)-RoadX(i,z-.5f);
            return Mathf.Sqrt(1+tangent*tangent);
        }
        static float MudHalfWidth(int i,float z){
            float projection=LaneProjection(i,z);
            // Express mud in perpendicular road metres, not X-coordinate metres;
            // on curves the whole visible driving lane must remain muddy.
            return Mathf.Max(2.95f,TrailWidth(i,z)/projection+.80f)*projection;
        }
        static float MudShoulder(int i,float x,float z){
            if(!MudStage(i))return 0;
            float projection=LaneProjection(i,z),offset=Mathf.Abs(x-RoadX(i,z))/projection;
            float edge=MudHalfWidth(i,z)/projection;
            float along=S(MudBegin(i)-5f,MudBegin(i)+2f,z)*(1-S(MudEnd(i)-2f,MudEnd(i)+5f,z));
            float bank=S(edge+.55f,edge+2.45f,offset)*(1-S(edge+3.20f,edge+6.50f,offset));
            float wetSafe=S(1.36f,1.78f,SkyShallowFord.Radius(i,x,z))*S(1.32f,1.65f,SkyCrystalBasin.Radius(i,x,z));
            // Visible natural berms and broken rocky shoulder, same sampled cap.
            return along*bank*wetSafe*(1.50f+.45f*Mathf.Sin(z*.47f+i)+.18f*Mathf.Cos(x*.63f));
        }
        // Two deliberately muddy inclines, early and late in the campaign.
        // Geometry itself climbs; the soft layer is placed on the same mesh.
        static float MudRamp(int i,float x,float z){
            float zz=z-CenterZ(i),dx=Mathf.Abs(x-RoadX(i,z)),rise=0;
            if(i==0)rise=2.35f*S(-29,-11,zz)*(1-S(-6,25,zz));
            else if(i==4)rise=1.25f*S(4,23,zz)*(1-S(26,54,zz));
            else if(SkyStageLayout.HasMud(i))rise=2.1f*S(-34,-9,zz)*(1-S(10,34,zz));
            float protect=(1-S(3.5f,7.8f,dx))*S(1.36f,1.78f,SkyShallowFord.Radius(i,x,z))*S(1.32f,1.65f,SkyCrystalBasin.Radius(i,x,z));
            return rise*protect;
        }
        static float TopHeight(int i,float x,float z){
            float zz=z-CenterZ(i),phase=i*1.35f;
            float wave=4.8f*Mathf.Sin(x*.060f+phase)*Mathf.Cos(zz*.056f-.5f*phase)
                      +2.6f*Mathf.Sin(x*.135f+zz*.112f+phase);
            float hillA=Mathf.Exp(-((x+RX[i]*.54f)*(x+RX[i]*.54f)/760f+(zz-12f)*(zz-12f)/2600f));
            float hillB=Mathf.Exp(-((x-RX[i]*.55f)*(x-RX[i]*.55f)/650f+(zz+22f)*(zz+22f)/1800f));
            int relief=Mathf.Min(i,9);
            float scenic=Y[i]+wave+hillA*(12f+4f*relief)+hillB*(9f+3f*relief)-4.5f*S(.76f,1f,RadiusFactor(i,x,z));
            // An unbroken narrow graded road through sculpted high/low surroundings.
            float width=SkyStageLayout.Added(i)?TrailWidth(i,z):RoadWidth[i];
            float side=S(width+2.9f,width+17f,Mathf.Abs(x-RoadX(i,z)));
            float protectedOffset=Mathf.Abs(x-RoadX(i,z));
            scenic+=KarstHeight(i,x,zz)*S(width+8f,width+21f,protectedOffset);
            float ridge=SkyRidgeFeature.Sculpt(i,x,z,Mathf.Lerp(RoadY(i,z),scenic,side),RoadX(i,z),width);
            float basin=SkyCrystalBasin.Sculpt(i,x,z,ridge,protectedOffset,width);
            return SkyShallowFord.Sculpt(i,x,z,basin)+RoughTrail(i,x,z)+MudRamp(i,x,z)+MudShoulder(i,x,z);
        }
        public void Init(Material terrain,Material road){
            if(initialized)return;
            terrainSource=terrain;roadSource=road;
            if(terrain)landMaterial=new Material(terrain);
            else if(road)landMaterial=new Material(road);
            if(terrain)deckMaterial=new Material(terrain);
            else if(road)deckMaterial=new Material(road);
            if(deckMaterial){stoneMaterial=new Material(deckMaterial);stoneMaterial.SetFloat("_SkyMasonry",1);timberMaterial=new Material(deckMaterial);timberMaterial.SetFloat("_SkyTimber",1);}
            var waterTemplate=Resources.Load<Material>("Materials/SkyCrystalWater");if(waterTemplate)crystalMaterial=new Material(waterTemplate);
            var snowTemplate=Resources.Load<Material>("Materials/VolumeSnow");if(snowTemplate){snowVolumeMaterial=new Material(snowTemplate);snowVolumeMaterial.SetFloat("_MudMode",0);}
            weatherParticleMaterial=Resources.Load<Material>("Materials/WeatherParticle");
            initialized=true;
            ResetStage(0);
        }
        Vector3 Point(int i,float z){
            float x=RoadX(i,z),height=RoadY(i,z);
            if(islands[i]!=null&&islands[i].Sample(x,z,out float h,out _))height=h;
            return new Vector3(x,height,z);
        }
        // The same sampled triangles used by the water mesh define vehicle
        // contact depth. No invisible sea below the floating island.
        public bool TryWater(float x,float z,out float level,out float depth){
            level=0;depth=0;
            for(int i=CandidateIsland(z),last=i;i<=last;i++){
                Island island=islands[i];if(island==null||!island.Sample(x,z,out float ground,out _))continue;
                level=SkyCrystalBasin.Level(i);depth=level-ground;if(depth>.012f&&island.WaterTriangle(x,z,false,level))return true;
                level=SkyShallowFord.Level(i);depth=level-ground;if(depth>.012f&&island.WaterTriangle(x,z,true,level))return true;
            }
            level=depth=0;return false;
        }
        public bool Sample(float x,float z,out float height,out Vector3 normal){
            height=0;normal=Vector3.up;bool found=false;
            for(int i=CandidateIsland(z),last=i;i<=last;i++){
                Island a=islands[i];
                if(a!=null&&a.Sample(x,z,out float h,out Vector3 n)&&(!found||h>height)){
                    found=true;height=h;normal=n;
                }
            }
            for(int i=CandidateBridge(z),last=i;i<=last;i++){
                Bridge b=bridges[i];
                if(b!=null&&b.Sample(x,z,out float h,out Vector3 n)&&(!found||h>height)){
                    found=true;height=h;normal=n;
                }
            }
            return found;
        }
        public bool IsRoad(float x,float z){
            int bridge=CandidateBridge(z);if(bridges[bridge]!=null&&bridges[bridge].Sample(x,z,out _,out _))return true;
            for(int i=CandidateIsland(z),last=i;i<=last;i++)
                if(islands[i]!=null&&islands[i].Sample(x,z,out _,out _)&&Mathf.Abs(x-RoadX(i,z))<=TrailWidth(i,z)+.32f)return true;
            return false;
        }
        public bool TryMud(float x,float z,out float depth,out float support,out float stoneMix){
            depth=support=stoneMix=0;
            var a=islands[CandidateIsland(z)];if(a!=null&&a.Mud&&a.Mud.Sample(x,z,out depth,out support,out stoneMix))return true;
            return false;
        }
        public void PressMud(int wheel,float x,float z,float loadFraction,float dt,int sideBit){
            foreach(var a in islands)if(a!=null&&a.Mud){
                if(a.Mud.Sample(x,z,out _,out _,out _))a.Mud.Press(wheel,x,z,loadFraction,dt);else a.Mud.Release(wheel);
            }
            // Called only for real loaded, grounded wheel contacts in the
            // motor's FixedUpdate. No guessed offsets or render-frame chassis
            // center can reject a valid tire path.
            RecordMudContact(wheel,x,z,sideBit);
        }
        public void ReleaseMudWheel(int wheel){
            if(wheel>=0&&wheel<mudContactPrior.Length)mudContactPrior[wheel]=false;
            foreach(var a in islands)if(a!=null&&a.Mud)a.Mud.Release(wheel);
        }
        void ResetMudEvidence(){
            Array.Clear(mudContactPrior,0,mudContactPrior.Length);
            var contacts=islands[CurrentStage]?.MudContacts;
            if(contacts!=null)Array.Clear(contacts,0,contacts.Length);
            mudPhase=0;
        }
        void RecordMudContact(int wheel,float x,float z,int sideBit){
            if(wheel<0||wheel>=mudContactPrior.Length||!MudPending(CurrentStage))return;
            Island a=islands[CurrentStage];
            if(a.MudContacts==null||a.Mud==null||!a.Mud.SampleDepth(x,z,out float depth)||depth<.055f){mudContactPrior[wheel]=false;return;}
            Vector2 to=new Vector2(x,z),from=mudContactPrior[wheel]?mudContactPrevious[wheel]:to;
            float distance=Vector2.Distance(from,to);
            // Never credit a teleport, airborne interval or extrapolation over
            // grass. Sweep loaded tire contacts across the actual mud mesh only.
            if(distance>3f){from=to;distance=0;}
            mudContactPrevious[wheel]=to;mudContactPrior[wheel]=true;
            int steps=Mathf.Max(1,Mathf.CeilToInt(distance/.28f));
            for(int n=0;n<=steps;n++){
                Vector2 p=Vector2.Lerp(from,to,n/(float)steps);
                if(!a.Mud.SampleDepth(p.x,p.y,out float d)||d<.055f)continue;
                for(int gate=mudPhase;gate<a.MudGates.Count;gate++){
                    if(a.MudContacts[gate]==3||Mathf.Abs(p.y-a.MudGates[gate])>1.35f)continue;
                    a.MudContacts[gate]|=(byte)sideBit;
                }
            }
            // Each section needs real muddy contact from both physical sides.
            // Preserve evidence of later sections already driven, so returning
            // for one missed section does not invalidate the rest of the strip.
            while(mudPhase<a.MudGates.Count&&a.MudContacts[mudPhase]==3)mudPhase++;
        }
        public IslandTerrainPhysics.Surface DrivingSurface(float x,float z){
            if(TryMud(x,z,out float mudDepth,out _,out _)&&mudDepth>.035f)return IslandTerrainPhysics.Surface.Mud;
            int bridge=CandidateBridge(z);if(bridges[bridge]!=null&&bridges[bridge].Sample(x,z,out _,out _))return IslandTerrainPhysics.Surface.Rock;
            for(int i=CandidateIsland(z),last=i;i<=last;i++){
                var a=islands[i];if(a==null||!a.Sample(x,z,out _,out Vector3 n))continue;
                bool road=Mathf.Abs(x-RoadX(i,z))<=TrailWidth(i,z)+.35f;
                if(a.Deck!=null&&a.Deck.Sample(x,z,out _,out _))return IslandTerrainPhysics.Surface.Rock;
                // The final alpine island has genuine traction patches, but
                // steep climbs retain rock grip so skill can complete the route.
                if(IsSnowy(i)&&n.y>.975f&&a.SnowDepthAt(x,z)>.055f)return IslandTerrainPhysics.Surface.Snow;
                if(n.y<.84f)return IslandTerrainPhysics.Surface.Rock;
                return road?IslandTerrainPhysics.Surface.Gravel:IslandTerrainPhysics.Surface.Grass;
            }
            return IslandTerrainPhysics.Surface.Grass;
        }
        // Keep only current and one destination island and a single connector.
        // On normal progression, the following world is prepared on approach.
        public void ResetStage(int index){
            if(!initialized)return;
            CurrentStage=Mathf.Clamp(index,0,Count-1);bridgePhase=0;checkpointPhase=0;mudPhase=0;precisionHold=0;driverKnown=false;Completed=false;
            // Retain the valid current+destination pair on rescue/restart, and
            // dispose unrelated stages before generating a newly selected pair.
            RetireUnused();
            streamRetryAt=appearanceRetryAt=0;
            MaintainRoutePair();ResetMudEvidence();
        }
        bool IslandReady(int i)=>i>=0&&i<Count&&islands[i]!=null&&islands[i].Ready&&islands[i].Root&&islands[i].Root.activeSelf&&islands[i].DriveRenderer&&islands[i].DriveRenderer.enabled;
        bool BridgeReady(int i)=>i>=0&&i<Count-1&&bridges[i]!=null&&bridges[i].Ready&&bridges[i].Root&&bridges[i].Root.activeSelf&&bridges[i].DriveRenderer&&bridges[i].DriveRenderer.enabled;
        // Exactly two cap roots and one bridge, independent of which flags,
        // precision maneuver or side of the island the player is approaching.
        // A reset, rescue or stage transition must never leave a visible bridge
        // pointing into an unloaded destination.
        void MaintainRoutePair(){
            if(RouteReady||Time.unscaledTime<streamRetryAt)return;
            int i=CurrentStage;
            EnsureIsland(i);
            if(i<Count-1){EnsureBridge(i);EnsureIsland(i+1);}
            if(!RouteReady)streamRetryAt=Time.unscaledTime+1f;
        }
        static void TryVisual(string name,Action action){
            try{action();}catch(Exception error){Debug.LogWarning("Sky optional "+name+": "+error);}
        }
        void RetireUnused(bool keepNext=true){
            for(int i=0;i<Count;i++)
                if(islands[i]!=null&&i!=CurrentStage&&(!keepNext||i!=CurrentStage+1)){islands[i].Dispose();islands[i]=null;}
            for(int i=0;i<Count-1;i++)
                if(bridges[i]!=null&&(!keepNext||i!=CurrentStage)){bridges[i].Dispose();bridges[i]=null;}
        }
        bool OnLane(int i,Vector3 p,float allowance){
            return islands[i]!=null&&Mathf.Abs(p.x-RoadX(i,p.z))<=TrailWidth(i,p.z)+allowance
                &&islands[i].Sample(p.x,p.z,out float ground,out _)&&Mathf.Abs(p.y-ground)<6f;
        }
        // Interpolate only short frame-to-frame motions, never a reset or a
        // multiplayer teleport. Thin gates must be crossed even on a slow device.
        void TrailGateAt(Vector3 player){
            int i=CurrentStage;
            while(checkpointPhase<TrailGateCount(i)){
                Vector3 cp=CheckpointPoint(i,checkpointPhase);
                // Regular flags are advisory route milestones, not precision tests.
                // If a driver rejoins the legal lane beyond a missed ordinary
                // flag, do not send them back after completing a real mud task.
                if(player.z<cp.z-6.5f||!OnLane(i,player,1.25f))break;
                checkpointPhase++;precisionHold=0;
            }
            // Ordinary flags guide the driver; they must not create a hidden
            // progression lock. A driver who reaches the supported northern apron
            // may begin its precision task even if a standard flag was missed.
            if(checkpointPhase<TrailGateCount(i)&&PrecisionCount(i)>0
                &&player.z>=CenterZ(i)+49f&&player.z<=CenterZ(i)+Gate&&OnLane(i,player,1.25f)){
                checkpointPhase=TrailGateCount(i);precisionHold=0;
            }
        }
        // Progress each real muddy section in order; off-lane grass cannot
        // satisfy these samples. Missing a section is recoverable by driving back.
        static bool MudFootprint(Island a,float x,float z){
            if(a.Mud==null||!a.Mud.Sample(x,z,out float center,out _,out _)||center<.075f)return false;
            float tangent=RoadX(a.Index,z+.5f)-RoadX(a.Index,z-.5f),norm=Mathf.Sqrt(1+tangent*tangent);
            for(int side=-1;side<=1;side+=2){
                float dx=side*.94f/norm,dz=-side*.94f*tangent/norm;
                if(!a.Mud.Sample(x+dx,z+dz,out float depth,out _,out _)||depth<.075f)return false;
            }
            return true;
        }
        static void PrepareMudGates(Island a,float begin,float end){
            // Verify every authored gate against the built physical mud, rather
            // than requiring a location where water or a steep slope removed it.
            // Sample closely enough that the driver must actually travel the strip.
            int count=Mathf.Max(3,Mathf.CeilToInt((end-begin-4.8f)/2.25f)+1);
            for(int n=0;n<count;n++){
                float target=Mathf.Lerp(begin+2.4f,end-2.4f,n/(count-1f));
                for(int probe=0;probe<=6;probe++){
                    float z=target+(probe==0?0:(probe%2==0?1:-1)*((probe+1)/2)*.20f);
                    if(a.MudGates.Count>0&&z<=a.MudGates[a.MudGates.Count-1]+1.20f)continue;
                    if(MudFootprint(a,RoadX(a.Index,z),z)){a.MudGates.Add(z);break;}
                }
            }
            a.MudContacts=new byte[a.MudGates.Count];
        }
        void BridgeGateAt(Bridge b,Vector3 player){
            if(player.z<b.Start-5f){bridgePhase=0;return;}
            if(!b.Sample(player.x,player.z,out float dh,out _)||Mathf.Abs(player.y-dh)>=7f)return;
            float mid=(b.Start+b.End)*.5f;
            if(bridgePhase==0&&player.z<=b.Start+18f){
                bridgePhase=1;
                if(PrecisionCount(CurrentStage)==0)checkpointPhase=TrailGateCount(CurrentStage);
            }
            if(bridgePhase==1&&player.z>=mid-7f&&player.z<=mid+12f)bridgePhase=2;
            if(bridgePhase==2&&player.z>=b.End-14f)bridgePhase=3;
        }
        public void Tick(Vector3 player,VehicleMotor vehicle=null){
            if(!initialized)return;
            MaintainRoutePair();
            // Optional birds, weather and appearance updates must not suppress
            // core creation/progression if an individual visual has a problem.
            if(Time.unscaledTime>=appearanceRetryAt){
                try{SyncAppearance();}catch(Exception error){appearanceRetryAt=Time.unscaledTime+3f;Debug.LogWarning("Sky appearance retry: "+error);}
            }
            if(!RouteReady||Completed)return;
            Vector3 previous=lastDriver;
            int steps=1;
            if(driverKnown&&Vector3.Distance(previous,player)<=25f)steps=Mathf.Max(1,Mathf.CeilToInt(Vector3.Distance(previous,player)/1.5f));
            else previous=player;
            lastDriver=player;driverKnown=true;
            int i=CurrentStage;
            // Sweep ordinary gates only. Actual signed speed, alignment, wheel
            // contact and parking hold are still required for every precision gate.
            for(int k=1;k<=steps;k++){
                Vector3 p=Vector3.Lerp(previous,player,k/(float)steps);
                TrailGateAt(p);
            }
            if(!MudPending(i)&&checkpointPhase>=TrailGateCount(i)&&checkpointPhase<CheckpointCount(i)){
                Vector3 cp=CheckpointPoint(i,checkpointPhase);
                if(PrecisionPassed(player,vehicle,cp)){checkpointPhase++;precisionHold=0;}
            }
            if(i==Count-1){
                if(MudPending(i)||checkpointPhase<CheckpointCount(i))return;
                Vector3 goal=Point(i,CenterZ(i)+68f);
                for(int k=1;k<=steps;k++){
                    Vector3 p=Vector3.Lerp(previous,player,k/(float)steps);
                    if(Mathf.Abs(p.z-goal.z)<7f&&OnLane(i,p,1.5f)){Completed=true;break;}
                }
                return;
            }
            Bridge b=bridges[i];if(b==null)return;
            // A bridge can only be completed by traversing the sampled real deck
            // end-to-end. Regular flags do not prevent legitimate crossing; added
            // precision maneuvers remain required before the bridge crossing starts.
            if(MudPending(i)||(PrecisionCount(i)>0&&checkpointPhase<CheckpointCount(i))){bridgePhase=0;return;}
            for(int k=1;k<=steps;k++){
                Vector3 p=Vector3.Lerp(previous,player,k/(float)steps);
                BridgeGateAt(b,p);
                // Use the entire supported incoming road rather than a fragile
                // 20m trigger window. Require the three actual deck zones first.
                if(bridgePhase==3&&p.z>=b.End+4f&&p.z<=CenterZ(i+1)+48f&&OnLane(i+1,p,1.6f)){
                    CurrentStage=i+1;bridgePhase=0;checkpointPhase=0;mudPhase=0;precisionHold=0;RetireUnused();
                    streamRetryAt=0;MaintainRoutePair();ResetMudEvidence();
                    break;
                }
            }
        }
        void ApplyLocalWeather(GameObject root,float wet,float snow,float red=0){
            // Preserve existing road-mask property blocks and material-specific values.
            var block=new MaterialPropertyBlock();
            foreach(var renderer in root.GetComponentsInChildren<Renderer>(true)){
                var mat=renderer.sharedMaterial;if(!mat)continue;
                bool hasWet=mat.HasProperty("_Wet"),hasSnow=mat.HasProperty("_SnowAmount"),rough=mat.HasProperty("_WaterRoughness"),canyon=mat.HasProperty("_RedCanyon");
                if(!hasWet&&!hasSnow&&!rough&&!canyon)continue;
                renderer.GetPropertyBlock(block);
                if(hasWet)block.SetFloat("_Wet",wet);
                if(hasSnow)block.SetFloat("_SnowAmount",snow);
                if(canyon)block.SetFloat("_RedCanyon",red);
                if(rough)block.SetFloat("_WaterRoughness",Mathf.Clamp01(wet*.8f+snow*.25f));
                renderer.SetPropertyBlock(block);block.Clear();
            }
        }
        void SyncAppearance(){
            foreach(var a in islands)if(a!=null&&a.CanyonBirdMesh&&Time.unscaledTime>=a.NextBirdUpdate){a.NextBirdUpdate=Time.unscaledTime+.05f;UpdateCanyonBirds(a);}
            // A snowy destination already has snow before the car arrives.
            foreach(var a in islands)if(a!=null&&a.Snowfall&&a.WeatherQuality!=VisualQuality){
                a.WeatherQuality=VisualQuality;var em=a.Snowfall.emission;em.rateOverTime=SnowRate(VisualQuality);
            }
            if(!terrainSource||!landMaterial)return;
            foreach(string k in AppearanceKeys){
                if(terrainSource.HasProperty(k)){
                    float value=terrainSource.GetFloat(k);
                    if(landMaterial.HasProperty(k))landMaterial.SetFloat(k,value);
                    if(deckMaterial&&deckMaterial.HasProperty(k))deckMaterial.SetFloat(k,value);
                    if(stoneMaterial&&stoneMaterial.HasProperty(k))stoneMaterial.SetFloat(k,value);
                    if(crystalMaterial&&crystalMaterial.HasProperty(k))crystalMaterial.SetFloat(k,value);
                    if(timberMaterial&&timberMaterial.HasProperty(k))timberMaterial.SetFloat(k,value);
                }
            }
        }
        sealed class Island {
            public int Index,NX,NZ;public bool Ready;public MeshRenderer DriveRenderer;
            public float MinX,MinZ;
            public float[] H,SnowDepth;
            public ParticleSystem Snowfall;
            public Mesh CanyonBirdMesh;public List<Vector3> CanyonBirdVertices;public float NextBirdUpdate;
            public int WeatherQuality=-1;
            public float SnowDepthAt(float x,float z){
                if(SnowDepth==null)return 0;
                float fx=(x-MinX)/Grid,fz=(z-MinZ)/Grid;
                if(fx<0||fz<0||fx>NX-1||fz>NZ-1)return 0;
                int ix=Mathf.Min(NX-2,Mathf.FloorToInt(fx)),iz=Mathf.Min(NZ-2,Mathf.FloorToInt(fz));
                float u=fx-ix,v=fz-iz;int a=iz*NX+ix,b=a+NX,c=a+1,d=b+1;
                return u+v<=1f?SnowDepth[a]+(SnowDepth[c]-SnowDepth[a])*u+(SnowDepth[b]-SnowDepth[a])*v
                    :SnowDepth[d]+(SnowDepth[b]-SnowDepth[d])*(1-u)+(SnowDepth[c]-SnowDepth[d])*(1-v);
            }
            public bool[] V;
            public GameObject Root;
            public Texture2D Mask;
            public SkyRidgeFeature.Boardwalk Deck;public SkyMudField Mud;public readonly List<float> MudGates=new List<float>();public byte[] MudContacts;
            public readonly List<Mesh> Meshes=new List<Mesh>();
            bool WetVertex(int vertex,bool ford,float level){
                if(H[vertex]>=level)return false;
                float px=MinX+(vertex%NX)*Grid,pz=MinZ+(vertex/NX)*Grid;
                return (ford?SkyShallowFord.Radius(Index,px,pz):SkyCrystalBasin.Radius(Index,px,pz))<=(ford?.91f:.95f);
            }
            public bool WaterTriangle(float x,float z,bool ford,float level){
                float fx=(x-MinX)/Grid,fz=(z-MinZ)/Grid;
                if(fx<0||fz<0||fx>NX-1||fz>NZ-1)return false;
                int ix=Mathf.Min(NX-2,Mathf.FloorToInt(fx)),iz=Mathf.Min(NZ-2,Mathf.FloorToInt(fz));
                int a=iz*NX+ix,b=a+NX,c=a+1,d=b+1;
                return fx-ix+fz-iz<=1f?(V[a]&&V[b]&&V[c]&&(WetVertex(a,ford,level)||WetVertex(b,ford,level)||WetVertex(c,ford,level))):(V[c]&&V[b]&&V[d]&&(WetVertex(c,ford,level)||WetVertex(b,ford,level)||WetVertex(d,ford,level)));
            }
            public bool Sample(float x,float z,out float height,out Vector3 normal){
                bool found=SampleTerrain(x,z,out height,out normal);
                if(Deck!=null&&Deck.Sample(x,z,out float h,out Vector3 n)&&(!found||h>height)){height=h;normal=n;found=true;}
                return found;
            }
            public bool SampleTerrain(float x,float z,out float height,out Vector3 normal){
                height=0;normal=Vector3.up;
                float fx=(x-MinX)/Grid,fz=(z-MinZ)/Grid;
                if(fx<0||fz<0||fx>NX-1||fz>NZ-1)return false;
                int ix=Mathf.Min(NX-2,Mathf.FloorToInt(fx)),iz=Mathf.Min(NZ-2,Mathf.FloorToInt(fz));
                float u=fx-ix,v=fz-iz;int a=iz*NX+ix,b=a+NX,c=a+1,d=b+1;
                if(u+v<=1f){
                    if(!V[a]||!V[b]||!V[c])return false;
                    height=H[a]+(H[c]-H[a])*u+(H[b]-H[a])*v;
                    normal=new Vector3(-(H[c]-H[a])/Grid,1,-(H[b]-H[a])/Grid).normalized;
                }else{
                    if(!V[c]||!V[b]||!V[d])return false;
                    height=H[d]+(H[b]-H[d])*(1-u)+(H[c]-H[d])*(1-v);
                    normal=new Vector3(-(H[d]-H[b])/Grid,1,-(H[d]-H[c])/Grid).normalized;
                }
                return true;
            }
            public void Dispose(){
                if(Root){Root.SetActive(false);UnityEngine.Object.Destroy(Root);}
                foreach(Mesh m in Meshes)if(m)UnityEngine.Object.Destroy(m);
                if(Mask)UnityEngine.Object.Destroy(Mask);
            }
        }
        sealed class Bridge {
            public int Index;public bool Ready;public MeshRenderer DriveRenderer;
            public float Start,End,Step,HalfWidth;
            public float[] X,H;
            public GameObject Root;
            public readonly List<Mesh> Meshes=new List<Mesh>();
            public bool Sample(float x,float z,out float height,out Vector3 normal){
                height=0;normal=Vector3.up;
                if(z<Start||z>End)return false;
                float f=(z-Start)/Step;int j=Mathf.Min(H.Length-2,Mathf.FloorToInt(f));float u=Mathf.Clamp01(f-j);
                float center=Mathf.Lerp(X[j],X[j+1],u);
                if(Mathf.Abs(x-center)>HalfWidth)return false;
                height=Mathf.Lerp(H[j],H[j+1],u);normal=new Vector3(0,1,-(H[j+1]-H[j])/Step).normalized;
                return true;
            }
            public void Dispose(){
                if(Root){Root.SetActive(false);UnityEngine.Object.Destroy(Root);}
                foreach(Mesh m in Meshes)if(m)UnityEngine.Object.Destroy(m);
            }
        }
        static uint RandNext(ref uint s){unchecked{s=s*1664525u+1013904223u;return s;}}
        static float Rand(ref uint s)=>RandNext(ref s)/4294967296f;
        static MeshRenderer MakeMesh(Transform parent,string label,Material mat,List<Vector3> pos,List<int> indices,List<Color> colors,List<Vector2> uv,List<Mesh> owned,List<Vector3> normals=null){
            var go=new GameObject(label);go.transform.SetParent(parent,false);
            var mesh=new Mesh{name=label};
            if(pos.Count>65535)mesh.indexFormat=IndexFormat.UInt32;
            mesh.SetVertices(pos);mesh.SetTriangles(indices,0);
            if(colors!=null&&colors.Count==pos.Count)mesh.SetColors(colors);
            if(uv!=null&&uv.Count==pos.Count)mesh.SetUVs(0,uv);
            if(normals!=null&&normals.Count==pos.Count)mesh.SetNormals(normals);else mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=go.AddComponent<MeshRenderer>();renderer.sharedMaterial=mat;
            renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
            owned.Add(mesh);
            return renderer;
        }
        struct BoundaryEdge {public int A,B,Count;}
        static void UseEdge(Dictionary<ulong,BoundaryEdge> data,int a,int b){
            uint lo=(uint)Mathf.Min(a,b),hi=(uint)Mathf.Max(a,b);
            ulong key=((ulong)lo<<32)|hi;
            if(data.TryGetValue(key,out var e)){e.Count++;data[key]=e;}
            else data.Add(key,new BoundaryEdge{A=a,B=b,Count=1});
        }
        static void AddTri(List<int> t,Dictionary<ulong,BoundaryEdge> edge,int a,int b,int c){
            t.Add(a);t.Add(b);t.Add(c);UseEdge(edge,a,b);UseEdge(edge,b,c);UseEdge(edge,c,a);
        }
        void EnsureIsland(int i){
            if(i<0||i>=Count||IslandReady(i))return;
            // A half-built array entry is not a completed world. Clear and
            // retry rather than permanently suppressing generation.
            if(islands[i]!=null){islands[i].Dispose();islands[i]=null;}
            try{BuildIsland(i);}
            catch(Exception error){
                Debug.LogError("Sky island "+(i+1)+" generation failed; will retry: "+error);
                if(islands[i]!=null){islands[i].Dispose();islands[i]=null;}
            }
        }
        void BuildIsland(int i){
            Island a=new Island();a.Index=i;islands[i]=a;
            var root=new GameObject("Sky island "+(i+1));root.transform.SetParent(transform,false);a.Root=root;
            float ex=Mathf.Ceil(RX[i]*1.12f/Grid)*Grid,ez=Mathf.Ceil(RZ[i]*1.12f/Grid)*Grid;
            a.MinX=-ex;a.MinZ=CenterZ(i)-ez;a.NX=Mathf.RoundToInt(ex*2/Grid)+1;a.NZ=Mathf.RoundToInt(ez*2/Grid)+1;
            int vertices=a.NX*a.NZ;a.H=new float[vertices];a.V=new bool[vertices];
            var p=new List<Vector3>(vertices);var col=new List<Color>(vertices);var uv=new List<Vector2>(vertices);var t=new List<int>();
            var boundary=new Dictionary<ulong,BoundaryEdge>();
            for(int j=0;j<a.NZ;j++)for(int k=0;k<a.NX;k++){
                float x=a.MinX+k*Grid,z=a.MinZ+j*Grid,h=TopHeight(i,x,z),r=RadiusFactor(i,x,z);
                int ix=j*a.NX+k;a.H[ix]=h;a.V[ix]=r<=1&&SkyRidgeFeature.KeepTerrain(i,x,z,RoadX(i,z))&&SkyStageLayout.KeepCliffShelf(i,x,z-CenterZ(i),RoadX(i,z),TrailWidth(i,z));
                p.Add(new Vector3(x,h,z));uv.Add(new Vector2(k/(a.NX-1f),j/(a.NZ-1f)));
                float patch=.5f+.5f*Mathf.Sin(x*.11f+z*.073f+i);
                Color lush=Color.Lerp(new Color(.105f,.18f,.09f,1),new Color(.25f,.34f,.15f,1),patch);
                Color stone=new Color(.24f,.265f,.27f,1);float rock=Mathf.Max(S(.77f,1f,r)*.75f,S(Y[i]+24f,Y[i]+65f,h)*.82f);
                if(i>=2)rock=Mathf.Max(rock,S(Y[i]+5f,Y[i]+19f,h)*.70f);
                if(i==5)rock=Mathf.Max(rock,.40f);
                if(IsRedCanyon(i)){lush=Color.Lerp(new Color(.60f,.35f,.23f),new Color(.77f,.52f,.35f),patch);stone=Color.Lerp(new Color(.52f,.27f,.17f),new Color(.70f,.38f,.23f),patch);}
                Color groundColor=Color.Lerp(lush,stone,rock);
                float shoreline=SkyCrystalBasin.Radius(i,x,z),depth=SkyCrystalBasin.Level(i)-h;
                if(shoreline<1.10f&&depth>=-1.10f){
                    float bank=(1-S(.92f,1.10f,shoreline))*S(-1.10f,-.18f,depth);
                    Color pebble=Color.Lerp(new Color(.37f,.40f,.35f,1),new Color(.72f,.66f,.49f,1),patch);
                    groundColor=Color.Lerp(groundColor,pebble,bank*.92f);
                }
                col.Add(groundColor);
            }
            for(int j=0;j<a.NZ-1;j++)for(int k=0;k<a.NX-1;k++){
                int m=j*a.NX+k,b=m+a.NX,c=m+1,d=b+1;
                if(a.V[m]&&a.V[b]&&a.V[c])AddTri(t,boundary,m,b,c);
                if(a.V[c]&&a.V[b]&&a.V[d])AddTri(t,boundary,c,b,d);
            }
            var rend=MakeMesh(root.transform,"Grassy sculpted canopy cap",landMaterial,p,t,col,uv,a.Meshes);a.DriveRenderer=rend;
            // Same terrain triangles carry the dirt path; no raised ribbon to clip wheels.
            const int M=386;
            a.Mask=new Texture2D(M,M,TextureFormat.RGBA32,false,true){name="Sky trail mask "+i,wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};
            var px=new Color32[M*M];
            for(int j=0;j<M;j++){
                float vv=(j+.5f-1f)/(M-2f);
                float z=a.MinZ+(a.NZ-1)*Grid*vv;
                float rowRoadX=RoadX(i,z),w=TrailWidth(i,z);
                float rowNoise=.11f*Mathf.Sin(z*.63f+i);
                for(int k=0;k<M;k++){
                    float u=(k+.5f-1f)/(M-2f);
                    float x=a.MinX+(a.NX-1)*Grid*u;
                    float dx=Mathf.Abs(x-rowRoadX);
                    float edgeNoise=rowNoise+.06f*Mathf.Sin(z*1.72f+x*.47f);
                    float center=1-S(.36f+edgeNoise,.77f+edgeNoise,dx);
                    float shoulder=S(w-.82f+edgeNoise,w+.28f+edgeNoise,dx);
                    byte m=(byte)Mathf.RoundToInt(255*(1-S(w-.4f,w+1.3f,dx)));
                    byte grass=(byte)Mathf.RoundToInt(255*Mathf.Max(center,shoulder));
                    px[j*M+k]=new Color32(m,grass,(byte)(255-grass),255);
                }
            }
            a.Mask.SetPixels32(px);a.Mask.Apply(false,true);
            var block=new MaterialPropertyBlock();block.SetTexture("_RoadMask",a.Mask);block.SetFloat("_SkyTrailMaskSize",M);rend.SetPropertyBlock(block);
            // Make snow a complete static cap at island creation, not a local
            // patch rebuilt around the car. Physical samples use the same triangles.
            if(IsSnowy(i))CreateIslandSnow(a,p,t);
            CreateCliff(a,p,boundary);
            a.Deck=SkyRidgeFeature.CreateBoardwalk(root.transform,i,timberMaterial,z=>RoadX(i,z),z=>RoadY(i,z),a.Meshes);
            SkyCrystalBasin.Create(root.transform,i,p,t,crystalMaterial,a.Meshes);
            SkyCrystalBasin.Create(root.transform,i,p,t,crystalMaterial,a.Meshes,true);
            if(MudStage(i)){
                var mud=new GameObject("Deep cohesive mud on uphill track");mud.transform.SetParent(root.transform,false);
                a.Mud=mud.AddComponent<SkyMudField>();
                float begin=MudBegin(i),end=MudEnd(i);
                a.Mud.Init(this,landMaterial,begin,end,2.95f,z=>RoadX(i,z),92771+i*1703,z=>MudHalfWidth(i,z));
                PrepareMudGates(a,begin,end);
            }
            // Core sampled driving terrain is complete. Optional art failures can
            // never leave an invisible destination or block campaign progression.
            a.Ready=true;
            TryVisual("forest "+(i+1),()=>CreateForest(a));
            if(!IsSnowy(i)&&!IsRedCanyon(i))TryVisual("grass "+(i+1),()=>CreateTrailGrass(a));
            if(IsRedCanyon(i))TryVisual("canyon birds "+(i+1),()=>CreateCanyonBirds(a));
            TryVisual("checkpoints "+(i+1),()=>CreateCheckpoints(a));
            if(SkyStageLayout.Added(i))TryVisual("waymarkers "+(i+1),()=>CreateTrailBreadcrumbs(a));
            TryVisual("rim decor "+(i+1),()=>SkyIslandDecor.Populate(root.transform,i,Center(i),RX[i],
                landMaterial,(x,z)=>a.SampleTerrain(x,z,out _,out _),
                (x,z)=>a.SampleTerrain(x,z,out float h,out _)?h:float.NaN));
            TryVisual("ridge decor "+(i+1),()=>SkyRidgeFeature.Populate(root.transform,i,Center(i),RX[i],landMaterial,stoneMaterial,a.Meshes));
            TryVisual("weather material "+(i+1),()=>ApplyLocalWeather(root,StageWet(i),StageSnow(i),IsRedCanyon(i)?1:0));
            if(IsSnowy(i))TryVisual("snowfall "+(i+1),()=>CreateIslandSnowfall(a));
        }
        void CreateIslandSnow(Island a,List<Vector3> baseTop,List<int> triangles){
            if(!snowVolumeMaterial)return;
            int i=a.Index,n=a.H.Length;var depths=new float[n];float cz=CenterZ(i);
            // Compute depth from the unmodified cap, never from the car position.
            // Shallow snow on the driveable strip and deep powder on open land.
            for(int k=0;k<n;k++){
                if(!a.V[k])continue;Vector3 p=baseTop[k];int x=k%a.NX,z=k/a.NX;
                float dx=(a.H[z*a.NX+Mathf.Min(a.NX-1,x+1)]-a.H[z*a.NX+Mathf.Max(0,x-1)])/(2*Grid);
                float dz=(a.H[Mathf.Min(a.NZ-1,z+1)*a.NX+x]-a.H[Mathf.Max(0,z-1)*a.NX+x])/(2*Grid);
                float up=1/Mathf.Sqrt(1+dx*dx+dz*dz);
                float rim=1-S(.86f,.99f,RadiusFactor(i,p.x,p.z));
                // Protect the entire incoming/outgoing gate stripe and any water
                // triangles from raised snow; their visible/physical seams stay exact.
                float seam=1-S(Gate-13,Gate-4,Mathf.Abs(p.z-cz));
                float water=S(1.30f,1.65f,SkyCrystalBasin.Radius(i,p.x,p.z))*S(1.32f,1.75f,SkyShallowFord.Radius(i,p.x,p.z));
                float shoulder=S(TrailWidth(i,p.z)+.2f,TrailWidth(i,p.z)+5f,Mathf.Abs(p.x-RoadX(i,p.z)));
                float wind=.78f+.22f*Mathf.Sin(p.x*.19f+p.z*.12f+i);
                depths[k]=Mathf.Lerp(.10f,.30f,shoulder)*rim*seam*water*S(.60f,.89f,up)*wind;
            }
            var pSnow=new List<Vector3>(n);var color=new List<Color>(n);var ts=new List<int>(triangles.Count);
            for(int k=0;k<n;k++){
                float d=depths[k];Vector3 p=baseTop[k];p.y+=d;
                // This is exactly the height the native suspension samples.
                a.H[k]=p.y;pSnow.Add(p);
                float shade=.92f+.08f*Mathf.Sin(p.x*.20f+p.z*.16f);
                color.Add(new Color(shade*.88f,shade*.94f,shade*.98f,S(.008f,.06f,d)));
            }
            for(int k=0;k<triangles.Count;k+=3){int x=triangles[k],y=triangles[k+1],z=triangles[k+2];if(Mathf.Max(depths[x],Mathf.Max(depths[y],depths[z]))>.008f){ts.Add(x);ts.Add(y);ts.Add(z);}}
            a.SnowDepth=depths;
            if(ts.Count>0)MakeMesh(a.Root.transform,"Whole island volumetric snow cap",snowVolumeMaterial,pSnow,ts,color,null,a.Meshes);
        }
        static float SnowRate(int quality)=>quality<=0?55:quality==1?95:135;
        void CreateIslandSnowfall(Island a){
            if(!weatherParticleMaterial)return;
            // Bounded world-space snowfall deck over the complete streamed island.
            // It remains in place, visible no matter where the camera/car moves.
            var go=new GameObject("Island-wide snowfall");go.transform.SetParent(a.Root.transform,false);
            go.transform.position=Center(a.Index)+Vector3.up*39;go.transform.rotation=Quaternion.Euler(90,0,0);
            var ps=go.AddComponent<ParticleSystem>();ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var m=ps.main;m.loop=true;m.playOnAwake=false;m.maxParticles=1400;m.simulationSpace=ParticleSystemSimulationSpace.World;
            m.startLifetime=10f;m.startSpeed=new ParticleSystem.MinMaxCurve(2.2f,4.2f);m.startSize=new ParticleSystem.MinMaxCurve(.14f,.28f);m.startColor=new Color(.93f,.97f,1,.78f);
            var sh=ps.shape;sh.shapeType=ParticleSystemShapeType.Box;sh.scale=new Vector3(RX[a.Index]*2,RZ[a.Index]*2,86f);
            var em=ps.emission;em.rateOverTime=SnowRate(VisualQuality);a.WeatherQuality=VisualQuality;
            var r=go.GetComponent<ParticleSystemRenderer>();r.sharedMaterial=weatherParticleMaterial;r.renderMode=ParticleSystemRenderMode.Billboard;r.shadowCastingMode=ShadowCastingMode.Off;
            ps.Simulate(10f,true,true,false);ps.Play();a.Snowfall=ps;
        }
        static Vector3 CliffPoint(int i,Vector3 top,float t){
            Vector3 center=Center(i);
            float x=top.x-center.x,z=top.z-center.z;
            float a=Mathf.Atan2(z,x);
            // Sheer upper escarpment, fractured horizontal ledges and vertical flutes;
            // the rock only tapers in the cloud-hidden lower third. Exact seam at t=0.
            float shaft=1-.075f*S(0,.38f,t)-.13f*S(.34f,.71f,t)-.795f*S(.68f,1,t);
            float flutes=.045f*Mathf.Sin(a*17+i*2)+.027f*Mathf.Cos(a*31-i);
            float strata=.035f*Mathf.Sin(t*46+a*2.1f)+.022f*Mathf.Cos(t*81-a*4);
            float factor=Mathf.Max(0,shaft*(1+(flutes+strata)*Mathf.Sin(t*Mathf.PI)));
            float baseTip=Y[i]-142f-4f*Mathf.Min(i,10);
            float yy=Mathf.Lerp(top.y,baseTip,t)+4.2f*Mathf.Sin(a*7+i*.4f)*Mathf.Sin(t*Mathf.PI);
            return new Vector3(center.x+x*factor,yy,center.z+z*factor);
        }
        void CreateCliff(Island a,List<Vector3> top,Dictionary<ulong,BoundaryEdge> edges){
            var p=new List<Vector3>();var t=new List<int>();var c=new List<Color>();
            float[] levels={0,.035f,.08f,.14f,.21f,.29f,.38f,.46f,.55f,.64f,.72f,.81f,.90f,1};
            foreach(var pair in edges){
                BoundaryEdge e=pair.Value;if(e.Count!=1)continue;
                for(int j=0;j<levels.Length-1;j++){
                    int k=p.Count;float u=levels[j],v=levels[j+1];
                    p.Add(CliffPoint(a.Index,top[e.A],u));p.Add(CliffPoint(a.Index,top[e.B],u));
                    p.Add(CliffPoint(a.Index,top[e.A],v));p.Add(CliffPoint(a.Index,top[e.B],v));
                    Color moss=new Color(.145f,.23f,.105f,1),rock=new Color(.21f,.235f,.25f,1),dark=new Color(.115f,.145f,.16f,1);
                    if(IsRedCanyon(a.Index)){moss=new Color(.60f,.35f,.23f,1);rock=new Color(.69f,.38f,.23f,1);dark=new Color(.29f,.13f,.09f,1);}
                    float band=.87f+.13f*Mathf.Sin(j*2.17f+top[e.A].x*.031f);
                    Color color=Color.Lerp(Color.Lerp(moss,rock,S(0,.11f,u)),dark,S(.48f,1,u))*band;
                    Color color2=Color.Lerp(Color.Lerp(moss,rock,S(0,.11f,v)),dark,S(.48f,1,v))*band;
                    color.a=color2.a=1;
                    c.Add(color);c.Add(color);c.Add(color2);c.Add(color2);
                    // Opposite winding to the cap boundary: outside-facing rock.
                    t.Add(k);t.Add(k+2);t.Add(k+1);
                    if(v<.999f){t.Add(k+1);t.Add(k+2);t.Add(k+3);}
                }
            }
            // Three separate tall basalt/karst needles, entirely outside the driving
            // cap. Geometry is part of this streamed mesh, not an additional world.
            AddNeedle(p,t,c,a.Index,-RX[a.Index]-29,CenterZ(a.Index)-35,14,51,1);
            AddNeedle(p,t,c,a.Index,RX[a.Index]+35,CenterZ(a.Index)+22,19,76,4);
            AddNeedle(p,t,c,a.Index,-RX[a.Index]-57,CenterZ(a.Index)+57,12,39,8);
            if(p.Count>0)MakeMesh(a.Root.transform,"Fractured vertical cliffs and hanging rock towers",landMaterial,p,t,c,null,a.Meshes);
        }
        static void AddNeedle(List<Vector3> p,List<int> t,List<Color> c,int stage,float x,float z,float radius,float above,int seed){
            const int around=14,levels=13;int first=p.Count;
            for(int row=0;row<levels;row++){
                float u=row/(levels-1f);
                float y=Mathf.Lerp(Y[stage]-104,Y[stage]+above,u);
                float profile=Mathf.Lerp(.22f,1,S(0,.28f,u))*(1-.34f*S(.52f,.86f,u)-.61f*S(.83f,1,u));
                for(int k=0;k<around;k++){
                    float a=2*Mathf.PI*k/around;
                    float ridge=1+.17f*Mathf.Sin(a*5+seed)+.08f*Mathf.Cos(a*9+seed)+.10f*Mathf.Sin(row*2.09f+a*3);
                    p.Add(new Vector3(x+Mathf.Cos(a)*radius*profile*ridge+u*2.6f*Mathf.Sin(seed),
                        y+2.8f*Mathf.Sin(a*3+seed)*Mathf.Sin(u*Mathf.PI),
                        z+Mathf.Sin(a)*radius*profile*ridge+u*3.4f*Mathf.Cos(seed)));
                    Color stone=Color.Lerp(new Color(.14f,.17f,.19f,1),new Color(.27f,.30f,.31f,1),.5f+.35f*Mathf.Sin(row*1.84f+seed));
                    Color moss=new Color(.18f,.25f,.13f,1);
                    c.Add(Color.Lerp(stone,moss,S(.83f,1,u)*.6f));
                }
            }
            for(int row=0;row<levels-1;row++)for(int k=0;k<around;k++){
                int a=first+row*around+k,b=first+row*around+(k+1)%around,e=a+around,f=b+around;
                t.AddRange(new[]{a,e,b,b,e,f});
            }
            int tip=p.Count;p.Add(new Vector3(x+2.6f*Mathf.Sin(seed),Y[stage]+above+1,z+3.4f*Mathf.Cos(seed)));
            c.Add(new Color(.19f,.25f,.15f,1));
            for(int k=0;k<around;k++)t.AddRange(new[]{first+(levels-1)*around+k,tip,first+(levels-1)*around+(k+1)%around});
        }
        void CreateForest(Island a){
            Material woodland=Resources.Load<Material>("Materials/OriginalWoodland");
            if(!woodland)return;
            var cards=new WoodlandCards();uint seed=unchecked((uint)(44291+a.Index*731));
            var canopy=new List<SkyCanopyShafts.Tree>(96);
            var vines=new List<SkyRidgeFeature.VineTree>(6);
            int trees=0,under=0;
            float cz=CenterZ(a.Index);
            // Deterministic grouped native branches and fern cards, no extra textures
            // and no per-tree GameObjects. The route and bridge entrances remain open.
            for(float zz=cz-84;zz<=cz+84;zz+=12.5f)
            for(float xx=-RX[a.Index];xx<=RX[a.Index];xx+=12.5f){
                if(trees>=(IsRedCanyon(a.Index)?16:a.Index==0?90:a.Index==1?66:IsSnowy(a.Index)?18:48))break;
                float x=xx+(Rand(ref seed)-.5f)*5f,z=zz+(Rand(ref seed)-.5f)*5f;
                float r=RadiusFactor(a.Index,x,z),dx=Mathf.Abs(x-RoadX(a.Index,z));
                if(SkyCrystalBasin.Radius(a.Index,x,z)<1.02f||SkyShallowFord.Radius(a.Index,x,z)<1.12f||r>.93f||dx<(SkyStageLayout.Added(a.Index)?TrailWidth(a.Index,z):RoadWidth[a.Index])+5.6f||Mathf.Abs(z-cz)>76f&&Mathf.Abs(x)<20f)continue;
                if(!a.SampleTerrain(x,z,out float h,out Vector3 n)||n.y<.69f)continue;
                if(Rand(ref seed)<(IsRedCanyon(a.Index)?.60f:IsSnowy(a.Index)?.55f:.10f)+S(.75f,.93f,r)*.5f)continue;
                float s=Mathf.Lerp(1.55f,2.65f,Rand(ref seed)),yaw=Rand(ref seed)*Mathf.PI*2f,tint=Rand(ref seed);
                int species=IsRedCanyon(a.Index)?(Rand(ref seed)<.8f?8:2):dx<16f?7:Rand(ref seed)<.72f?6:1;
                if(species==7){
                    if(h-.16f+3.8f*s<RoadY(a.Index,z)+5.8f)continue;
                    yaw=Mathf.Atan2(0,RoadX(a.Index,z)-x);
                }
                cards.Add(new Vector3(x,h-.16f,z),species,s,yaw,tint);trees++;
                SkyScenicCollision.Tree(a.Root.transform,new Vector3(x,h-.16f,z),species,s);
                if(!IsRedCanyon(a.Index))canopy.Add(new SkyCanopyShafts.Tree(new Vector3(x,h-.16f,z),s,species));
                if(species==7&&vines.Count<6)vines.Add(new SkyRidgeFeature.VineTree(new Vector3(x,h-.16f,z),s,yaw,tint));
                if(!IsRedCanyon(a.Index)&&under<45&&Rand(ref seed)<.68f){
                    float fx=x+Mathf.Cos(yaw)*2.8f,fz=z+Mathf.Sin(yaw)*2.8f;
                    if(SkyCrystalBasin.Radius(a.Index,fx,fz)>1.02f&&SkyShallowFord.Radius(a.Index,fx,fz)>1.10f&&Mathf.Abs(fx-RoadX(a.Index,fz))>(SkyStageLayout.Added(a.Index)?TrailWidth(a.Index,fz):RoadWidth[a.Index])+2.8f&&a.Sample(fx,fz,out float fh,out _)){
                        cards.AddUnderstory(new Vector3(fx,fh-.02f,fz),yaw,tint,.95f);under++;
                    }
                }
            }
            if(cards.Vertices.Count>0)MakeMesh(a.Root.transform,"Lush floating canopy and ferns",woodland,
                cards.Vertices,cards.Indices,cards.Colors,cards.UV,a.Meshes,cards.Normals);
            SkyRidgeFeature.CreateVines(a.Root.transform,a.Index,vines,landMaterial,a.Meshes,z=>RoadX(a.Index,z),z=>RoadY(a.Index,z),RoadWidth[a.Index],(x,z)=>a.SampleTerrain(x,z,out float vh,out _)?vh:float.NaN);
            if(canopy.Count>0){
                var rays=new GameObject("Canopy sunlight and drifting mist");rays.transform.SetParent(a.Root.transform,false);
                rays.AddComponent<SkyCanopyShafts>().Init(canopy,(x,z)=>a.SampleTerrain(x,z,out float h,out _)?h:float.NaN,()=>VisualQuality);
            }
        }
        // Original Red Canyon danger flock: two groups of four vultures,
        // one group of six crows. One small dynamic mesh per streamed island.
        void CreateCanyonBirds(Island a){
            a.CanyonBirdVertices=new List<Vector3>(14*18);
            var indices=new List<int>(14*36);var colors=new List<Color>(14*18);
            // Two double-sided triangular wing panels, body and tail for each bird.
            for(int i=0;i<14;i++){
                Color col=i<8?new Color(.173f,.149f,.133f,0):new Color(.09f,.094f,.102f,0);
                for(int j=0;j<18;j++){a.CanyonBirdVertices.Add(Vector3.zero);colors.Add(col);}
                for(int j=0;j<18;j+=3){int k=i*18+j;indices.AddRange(new[]{k,k+1,k+2,k,k+2,k+1});}
            }
            var mr=MakeMesh(a.Root.transform,"Red Canyon circling vultures and crows",deckMaterial,a.CanyonBirdVertices,indices,colors,null,a.Meshes);
            a.CanyonBirdMesh=mr.GetComponent<MeshFilter>().sharedMesh;a.CanyonBirdMesh.MarkDynamic();var normals=new List<Vector3>(14*18);for(int i=0;i<14*18;i++)normals.Add(Vector3.up);a.CanyonBirdMesh.SetNormals(normals);UpdateCanyonBirds(a);
        }
        void UpdateCanyonBirds(Island a){
            var vs=a.CanyonBirdVertices;float time=Time.unscaledTime;
            for(int i=0;i<14;i++){
                bool vulture=i<8;int group=i<4?0:i<8?1:2;
                float span=vulture?2.6f:.95f,dir=i%2==0?1:-1,phase=(a.Index*1.148f+i*2.399f)+time*(vulture?.25f:.9f)*dir;
                float rad=vulture?25f+(i%4)*6f:10f+(i%6)*2.5f;
                float x=(group-1)*33f+Mathf.Cos(phase)*rad,z=CenterZ(a.Index)+(group==1?24f:-18f)+Mathf.Sin(phase)*rad;
                float h=Y[a.Index]+(vulture?53f+(i%4)*6f:24f+(i%6)*2f)+Mathf.Sin(time*.7f+i)*3;
                if(a.SampleTerrain(x,z,out float land,out _))h=Mathf.Max(h,land+(vulture?28:9));
                Vector3 pos=new Vector3(x,h,z);
                Quaternion rot=Quaternion.Euler(0,Mathf.Atan2(-Mathf.Sin(phase)*dir,Mathf.Cos(phase)*dir)*Mathf.Rad2Deg,-.35f*dir*Mathf.Rad2Deg*(vulture?1:.5f));
                float flap=vulture?(Mathf.Sin(time*.5f+i)>.92f?Mathf.Sin(time*6)*.4f:.08f):Mathf.Sin(time*9+i)*.7f;
                int k=i*18;
                for(int side=-1;side<=1;side+=2){
                    Quaternion wing=Quaternion.AngleAxis(flap*side*Mathf.Rad2Deg,Vector3.forward);
                    Vector3 root=new Vector3(0,0,span*.12f),tip=new Vector3(side*span*.5f,0,-span*.02f),back=new Vector3(0,0,-span*.12f),elbow=new Vector3(side*span*.42f,0,-span*.16f);
                    vs[k++]=pos+rot*(wing*root);vs[k++]=pos+rot*(wing*tip);vs[k++]=pos+rot*(wing*back);
                    vs[k++]=pos+rot*(wing*tip);vs[k++]=pos+rot*(wing*elbow);vs[k++]=pos+rot*(wing*back);
                }
                vs[k++]=pos+rot*new Vector3(-span*.08f,0,-span*.20f);vs[k++]=pos+rot*new Vector3(span*.08f,0,-span*.20f);vs[k++]=pos+rot*new Vector3(0,span*.05f,span*.28f);
                vs[k++]=pos+rot*new Vector3(-span*.10f,0,-span*.34f);vs[k++]=pos+rot*new Vector3(span*.10f,0,-span*.34f);vs[k++]=pos+rot*new Vector3(0,0,-span*.09f);
            }
            a.CanyonBirdMesh.SetVertices(vs);a.CanyonBirdMesh.RecalculateBounds();
        }
        void CreateTrailGrass(Island a){
            Material grass=Resources.Load<Material>("Materials/SkyTrailGrass");if(!grass)return;
            var p=new List<Vector3>(4100);var t=new List<int>(4100);var c=new List<Color>(4100);var normals=new List<Vector3>(4100);
            uint seed=unchecked((uint)(90371+a.Index*391));float cz=CenterZ(a.Index);
            // Low, uneven native blades only along the green strip and margins.
            // One mesh/draw; no physics collider, no grass on suspended bridges.
            for(float z=cz-73;z<cz+73;z+=.92f)
            for(int strip=-1;strip<=1;strip++){
                float jitter=(Rand(ref seed)-.5f)*.65f,zz=z+jitter;
                float xx=RoadX(a.Index,zz)+(strip==0?(Rand(ref seed)-.5f)*.58f:strip*(TrailWidth(a.Index,zz)-.23f+Rand(ref seed)*1.02f));
                if(a.Deck!=null&&a.Deck.Sample(xx,zz,out _,out _))continue;
                if(IsSnowy(a.Index)&&Rand(ref seed)>.30f)continue;
                if(SkyShallowFord.Radius(a.Index,xx,zz)<1.11f||!a.SampleTerrain(xx,zz,out float h,out Vector3 n)||n.y<.65f)continue;
                int blades=strip==0?4:3;
                for(int k=0;k<blades;k++){
                    float spin=Rand(ref seed)*Mathf.PI*2f,dx=(Rand(ref seed)-.5f)*.13f,dz=(Rand(ref seed)-.5f)*.17f;
                    if(!a.SampleTerrain(xx+dx,zz+dz,out float hh,out _))continue;
                    float tall=Mathf.Lerp(.065f,strip==0?.14f:.205f,Rand(ref seed)),wide=Mathf.Lerp(.018f,.035f,Rand(ref seed));
                    Vector3 side=new Vector3(Mathf.Cos(spin),0,Mathf.Sin(spin))*wide,baseP=new Vector3(xx+dx,hh+.01f,zz+dz);
                    Vector3 tip=baseP+Vector3.up*tall+new Vector3(Mathf.Sin(spin),0,-Mathf.Cos(spin))*tall*.29f;
                    Color dark=Color.Lerp(new Color(.07f,.145f,.038f,0),new Color(.14f,.29f,.055f,0),Rand(ref seed));
                    Color light=Color.Lerp(new Color(.15f,.34f,.06f,1),new Color(.31f,.49f,.095f,1),Rand(ref seed));
                    int j=p.Count;p.Add(baseP-side);p.Add(baseP+side);p.Add(tip);c.Add(dark);c.Add(dark);c.Add(light);
                    normals.Add(n);normals.Add(n);normals.Add(n);t.Add(j);t.Add(j+1);t.Add(j+2);
                }
            }
            if(p.Count>0)MakeMesh(a.Root.transform,"Natural central grass and trail margins",grass,p,t,c,null,a.Meshes,normals);
        }
        // Low, non-colliding painted trail stones delineate the driveable
        // winding lane in the canyon, fog or snow. They are sampled from the
        // existing surface, never placed on thin air or the bridge deck.
        void CreateTrailBreadcrumbs(Island a){
            var p=new List<Vector3>();var t=new List<int>();var c=new List<Color>();int i=a.Index;
            for(float d=-68;d<=82;d+=9f){
                float z=CenterZ(i)+d,x=RoadX(i,z),w=TrailWidth(i,z);
                if(MudStage(i)&&z>=MudBegin(i)-1f&&z<=MudEnd(i)+1f)continue;
                for(int side=-1;side<=1;side+=2){
                    float px=x+side*(w+.36f);
                    if(!a.Sample(px,z,out float h,out _))continue;
                    const float r=.115f;float H=(d>76||d< -60)?.90f:.62f;int k=p.Count;
                    p.Add(new Vector3(px-r,h-.03f,z-r));p.Add(new Vector3(px+r,h-.03f,z-r));
                    p.Add(new Vector3(px+r,h-.03f,z+r));p.Add(new Vector3(px-r,h-.03f,z+r));
                    p.Add(new Vector3(px-r*.7f,h+H,z-r*.7f));p.Add(new Vector3(px+r*.7f,h+H,z-r*.7f));
                    p.Add(new Vector3(px+r*.7f,h+H,z+r*.7f));p.Add(new Vector3(px-r*.7f,h+H,z+r*.7f));
                    Color baseColor=new Color(.29f,.20f,.12f,0),tip=new Color(.99f,.67f,.17f,0);
                    for(int m=0;m<4;m++)c.Add(baseColor);for(int m=0;m<4;m++)c.Add(tip);
                    t.AddRange(new[]{k,k+4,k+1,k+1,k+4,k+5,k+1,k+5,k+2,k+2,k+5,k+6,k+2,k+6,k+3,k+3,k+6,k+7,k+3,k+7,k,k,k+7,k+4,k+4,k+7,k+5,k+5,k+7,k+6});
                }
            }
            if(p.Count>0&&deckMaterial)MakeMesh(a.Root.transform,"Painted low trail-edge waymarkers",deckMaterial,p,t,c,null,a.Meshes);
        }
        void CreateCheckpoints(Island a){
            var p=new List<Vector3>();var t=new List<int>();var c=new List<Color>();
            int regular=CheckpointCount(a.Index),mudMarkers=a.MudGates.Count>1?2:a.MudGates.Count;
            for(int gate=0;gate<regular+mudMarkers;gate++){
                bool mud=gate>=regular,precision=!mud&&gate>=TrailGateCount(a.Index);
                float z=mud?a.MudGates[gate==regular?0:a.MudGates.Count-1]:CheckpointZ(a.Index,gate);
                float x=mud?RoadX(a.Index,z):CheckpointX(a.Index,gate);
                for(int side=-1;side<=1;side+=2){
                    float px=x+side*(mud?MudHalfWidth(a.Index,z)+.45f:precision?1.65f:a.Deck!=null?a.Deck.HalfWidth-.20f:TrailWidth(a.Index,z)+.9f);
                    if(!a.Sample(px,z,out float h,out _))continue;
                    float h0=h-.04f,h1=h+(precision?1.25f:3.4f),half=precision?.18f:.13f;
                    if(!mud&&deckMaterial)SkyScenicCollision.Box(a.Root.transform,new Vector3(px,(h0+h1)*.5f,z),new Vector3(half*2,h1-h0,half*2));
                    int k=p.Count;
                    p.Add(new Vector3(px-half,h0,z-half));p.Add(new Vector3(px+half,h0,z-half));p.Add(new Vector3(px+half,h0,z+half));p.Add(new Vector3(px-half,h0,z+half));
                    p.Add(new Vector3(px-half,h1,z-half));p.Add(new Vector3(px+half,h1,z-half));p.Add(new Vector3(px+half,h1,z+half));p.Add(new Vector3(px-half,h1,z+half));
                    Color marker=mud?new Color(.52f,.28f,.075f,0):precision?(PrecisionKind(a.Index)==1&&gate-TrailGateCount(a.Index)==1?new Color(.12f,.55f,.94f,0):new Color(.98f,.50f,.07f,0)):new Color(.35f,.22f,.13f,0);for(int m=0;m<8;m++)c.Add(marker);
                    t.AddRange(new[]{k,k+4,k+1,k+1,k+4,k+5,k+1,k+5,k+2,k+2,k+5,k+6,k+2,k+6,k+3,k+3,k+6,k+7,k+3,k+7,k,k,k+7,k+4,k+4,k+7,k+5,k+5,k+7,k+6});
                    // Brass/cyan pennants flank the gate, never spanning the road.
                    int f=p.Count;float endX=px+side*.92f;
                    p.Add(new Vector3(px,h1-.12f,z));p.Add(new Vector3(endX,h1-.62f,z));p.Add(new Vector3(px,h1-1.10f,z));
                    p.Add(new Vector3(px,h1-.12f,z-.035f));p.Add(new Vector3(endX,h1-.62f,z-.035f));p.Add(new Vector3(px,h1-1.10f,z-.035f));
                    Color flag=mud?new Color(.99f,.45f,.10f,0):precision?new Color(.97f,.95f,.83f,0):gate==0?new Color(.98f,.73f,.16f,0):new Color(.22f,.76f,.76f,0);
                    for(int m=0;m<6;m++)c.Add(flag);
                    t.AddRange(new[]{f,f+1,f+2,f+3,f+5,f+4});
                }
            }
            if(p.Count>0)MakeMesh(a.Root.transform,"Sequential trail gate flags",deckMaterial,p,t,c,null,a.Meshes);
        }
        void EnsureBridge(int i){
            if(i<0||i>=Count-1||BridgeReady(i))return;
            if(bridges[i]!=null){bridges[i].Dispose();bridges[i]=null;}
            try{BuildBridge(i);}
            catch(Exception error){
                Debug.LogError("Sky bridge "+(i+1)+" generation failed; will retry: "+error);
                if(bridges[i]!=null){bridges[i].Dispose();bridges[i]=null;}
            }
        }
        void BuildBridge(int i){
            Bridge b=new Bridge();b.Index=i;bridges[i]=b;b.Start=CenterZ(i)+Gate;b.End=CenterZ(i+1)-Gate;
            b.HalfWidth=SkyStageLayout.Added(i)?SkyStageLayout.BridgeHalfWidth(i):i==0?2.75f:i==1?1.72f:i==2?1.95f:i==3?1.72f:i==4?1.60f:1.72f;
            int rows=BridgeRows;b.Step=BridgeLength/(rows-1);
            b.X=new float[rows];b.H=new float[rows];
            b.Root=new GameObject("Driveable suspended bridge "+(i+1));b.Root.transform.SetParent(transform,false);
            for(int j=0;j<rows;j++){
                Vector3 point=BridgeRow(i,j);b.X[j]=point.x;b.H[j]=point.y;
            }
            var p=new List<Vector3>();var t=new List<int>();var c=new List<Color>();
            for(int j=0;j<rows-1;j++){
                int k=p.Count;float z0=b.Start+j*b.Step,z1=b.Start+(j+1)*b.Step,x0=b.X[j],x1=b.X[j+1],h0=b.H[j],h1=b.H[j+1],w=b.HalfWidth;
                p.Add(new Vector3(x0-w,h0,z0));p.Add(new Vector3(x0+w,h0,z0));
                p.Add(new Vector3(x1-w,h1,z1));p.Add(new Vector3(x1+w,h1,z1));
                float tone=j%3==0?.91f:j%3==1?1:.96f;
                Color deck=i%2==0?new Color(.245f*tone,.235f*tone,.211f*tone,0):new Color(.235f*tone,.26f*tone,.27f*tone,0);
                c.Add(deck);c.Add(deck);c.Add(deck);c.Add(deck);
                t.AddRange(new[]{k,k+2,k+1,k+1,k+2,k+3});
                // Thin hanging deck body and cable supports, not invisible ground.
                for(int side=-1;side<=1;side+=2){
                    int q=p.Count;float s=side*w;
                    p.Add(new Vector3(x0+s,h0,z0));p.Add(new Vector3(x1+s,h1,z1));
                    p.Add(new Vector3(x0+s,h0-.65f,z0));p.Add(new Vector3(x1+s,h1-.65f,z1));
                    Color edge=new Color(.14f,.16f,.17f,0);for(int m=0;m<4;m++)c.Add(edge);
                    if(side<0)t.AddRange(new[]{q,q+2,q+1,q+1,q+2,q+3});
                    else t.AddRange(new[]{q,q+1,q+2,q+1,q+3,q+2});
                }
            }
            // Island 2 to 3 is a weathered masonry arch. The existing exactly sampled
            // deck triangles remain unchanged; only a scenic solid arch under it changes.
            if(i%2==1)AddStoneArch(b,p,t,c);
            Color rope=new Color(.12f,.14f,.15f,0);
            if(i%2==0)for(int side=-1;side<=1;side+=2){
                for(int j=0;j<rows-1;j+=3){
                    int next=Mathf.Min(rows-1,j+3);
                    Vector3 a=CablePoint(b,j,side),z=CablePoint(b,next,side);
                    CableBeam(p,t,c,a,z,.085f,rope);
                    if(j%6==0){
                        Vector3 deck=new Vector3(b.X[j]+side*(b.HalfWidth+.06f),b.H[j]-.15f,b.Start+j*b.Step);
                        CableBeam(p,t,c,a,deck,.045f,rope);
                    }
                }
            }
            b.DriveRenderer=MakeMesh(b.Root.transform,i%2==0?"Weathered narrow plank deck":"Ancient stone arch bridge",i%2==1&&stoneMaterial?stoneMaterial:timberMaterial,p,t,c,null,b.Meshes);
            b.Ready=true;
            TryVisual("bridge weather "+(i+1),()=>ApplyLocalWeather(b.Root,(StageWet(i)+StageWet(i+1))*.5f,(StageSnow(i)+StageSnow(i+1))*.5f));
        }
        static void AddStoneArch(Bridge b,List<Vector3> p,List<int> t,List<Color> c){
            for(int j=0;j<b.X.Length-1;j++){
                float u=j/(b.X.Length-1f),v=(j+1)/(b.X.Length-1f);
                float h0=b.H[j]-.65f,h1=b.H[j+1]-.65f;
                float z0=b.Start+j*b.Step,z1=b.Start+(j+1)*b.Step;
                float low0=h0-4.5f-36f*(1-Mathf.Sin(u*Mathf.PI));
                float low1=h1-4.5f-36f*(1-Mathf.Sin(v*Mathf.PI));
                for(int side=-1;side<=1;side+=2){
                    int k=p.Count;float x0=b.X[j]+side*b.HalfWidth,x1=b.X[j+1]+side*b.HalfWidth;
                    p.Add(new Vector3(x0,h0,z0));p.Add(new Vector3(x1,h1,z1));p.Add(new Vector3(x0,low0,z0));p.Add(new Vector3(x1,low1,z1));
                    float tone=.82f+.17f*Mathf.Sin(j*1.81f);
                    Color stone=new Color(.19f*tone,.215f*tone,.225f*tone,0);
                    for(int m=0;m<4;m++)c.Add(stone);
                    if(side<0)t.AddRange(new[]{k,k+2,k+1,k+1,k+2,k+3});else t.AddRange(new[]{k,k+1,k+2,k+1,k+3,k+2});
                }
                int q=p.Count;
                p.Add(new Vector3(b.X[j]-b.HalfWidth,low0,z0));p.Add(new Vector3(b.X[j]+b.HalfWidth,low0,z0));
                p.Add(new Vector3(b.X[j+1]-b.HalfWidth,low1,z1));p.Add(new Vector3(b.X[j+1]+b.HalfWidth,low1,z1));
                for(int m=0;m<4;m++)c.Add(new Color(.12f,.14f,.15f,0));
                t.AddRange(new[]{q,q+1,q+2,q+1,q+3,q+2});
            }
        }
        static Vector3 CablePoint(Bridge b,int row,int side){
            float u=row/(b.H.Length-1f),sag=Mathf.Sin(Mathf.PI*u);
            return new Vector3(b.X[row]+side*(b.HalfWidth+.24f),b.H[row]-.75f-6.5f*sag,b.Start+row*b.Step);
        }
        static void CableBeam(List<Vector3> p,List<int> t,List<Color> c,Vector3 a,Vector3 b,float radius,Color color){
            Vector3 axis=(b-a).normalized;if(axis.sqrMagnitude<.01f)return;
            Vector3 right=Vector3.Cross(axis,Vector3.up);
            if(right.sqrMagnitude<.01f)right=Vector3.Cross(axis,Vector3.right);
            right=right.normalized*radius;Vector3 top=Vector3.Cross(right,axis).normalized*radius;
            int k=p.Count;
            p.Add(a+right);p.Add(a+top);p.Add(a-right);p.Add(a-top);
            p.Add(b+right);p.Add(b+top);p.Add(b-right);p.Add(b-top);
            for(int j=0;j<8;j++)c.Add(color);
            for(int j=0;j<4;j++){int n=(j+1)%4;t.AddRange(new[]{k+j,k+j+4,k+n,k+n,k+j+4,k+n+4});}
        }
        void OnDestroy(){
            foreach(var a in islands)if(a!=null)a.Dispose();
            foreach(var b in bridges)if(b!=null)b.Dispose();
            foreach(var mesh in targetMeshes)if(mesh)Destroy(mesh);
            if(landMaterial)Destroy(landMaterial);
            if(deckMaterial)Destroy(deckMaterial);
            if(stoneMaterial)Destroy(stoneMaterial);
            if(crystalMaterial)Destroy(crystalMaterial);
            if(timberMaterial)Destroy(timberMaterial);
            if(snowVolumeMaterial)Destroy(snowVolumeMaterial);
        }
    }
}
