using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
namespace AmiriOffroad.Native {
    // Tire and front bumper momentum drive a world-anchored water solver.
    // Each sheet is a curved, connected volume of displaced surface water;
    // airborne droplets supplement it rather than replacing the real wake.
    public sealed class SkyVehicleWaterFX : MonoBehaviour {
        readonly Vector3[] previous=new Vector3[4],wheel=new Vector3[4];
        readonly float[] force=new float[4],budget=new float[4],carry=new float[4],carryBudget=new float[4],priorForce=new float[4];
        readonly Runoff[] runoff=new Runoff[6];
        const float BankReachMultiplier=4f, BankLifetime=2.8f;
        readonly float[] exitTime={-99,-99,-99,-99};
        readonly Vector3[] exitRoot=new Vector3[4],exitDir=new Vector3[4];
        struct Runoff {
            public bool live,returned; public Vector3 root,direction,across,vehicleAtExit;
            public float birth,reach,halfWidth,strength,level;
        }
        readonly bool[] wasWet=new bool[4],wet=new bool[4],front=new bool[4];
        readonly List<Vector3> pos=new List<Vector3>(650);
        readonly List<Vector2> uv=new List<Vector2>(650);
        readonly List<Color> col=new List<Color>(650);
        readonly List<int> tris=new List<int>(2800);
        VehicleMotor motor;SkyAdventureWorld world;SkyWaterSurfaceResponse surface;Mesh mesh;MeshRenderer display;ParticleSystem spray;
        float nextBake;uint random=9417;
        public void Init(VehicleMotor vehicle,SkyAdventureWorld terrain){
            motor=vehicle;world=terrain;surface=new SkyWaterSurfaceResponse(world);
            var wakeMat=Resources.Load<Material>("Materials/SkyWaterWake");
            if(wakeMat){
                mesh=new Mesh{name="Continuous curling liquid wheel sheets"};mesh.MarkDynamic();gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
                display=gameObject.AddComponent<MeshRenderer>();display.sharedMaterial=wakeMat;display.shadowCastingMode=ShadowCastingMode.Off;display.receiveShadows=false;display.enabled=false;
            }
            var sprayMat=Resources.Load<Material>("Materials/SkyWaterSpray");
            if(!sprayMat)return;
            var go=new GameObject("Secondary atomized water drops");go.transform.SetParent(transform,false);
            spray=go.AddComponent<ParticleSystem>();spray.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=spray.main;main.loop=true;main.playOnAwake=false;main.maxParticles=480;main.startLifetime=.7f;main.startSize=.10f;
            main.simulationSpace=ParticleSystemSimulationSpace.World;main.gravityModifier=1.12f;main.startSpeed=0;
            var em=spray.emission;em.enabled=false;var shape=spray.shape;shape.enabled=false;
            var fade=spray.colorOverLifetime;fade.enabled=true;var gradient=new Gradient();
            gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},new[]{new GradientAlphaKey(.25f,0),new GradientAlphaKey(1,.08f),new GradientAlphaKey(.80f,.50f),new GradientAlphaKey(0,1)});
            fade.color=new ParticleSystem.MinMaxGradient(gradient);
            var r=go.GetComponent<ParticleSystemRenderer>();r.sharedMaterial=sprayMat;r.renderMode=ParticleSystemRenderMode.Stretch;r.lengthScale=1.65f;r.velocityScale=.12f;r.shadowCastingMode=ShadowCastingMode.Off;
            spray.Play();
        }
        static float Sat(float value)=>Mathf.Clamp01(value);
        // Tire circumference reaches the water before the wheel center. Probe
        // geometric points on the footprint so slow entry creates a real bow.
        bool FindContact(Vector3 center,float radius,Vector3 direction,out Vector3 point,out float dep,out float immersion){
            point=Vector3.zero;dep=0;immersion=0;float best=-.065f;bool found=false;
            for(int j=-1;j<=1;j++){
                float offset=j*radius*.66f;
                Vector3 p=center+direction*offset;
                if(!world.TryWater(p.x,p.z,out float level,out float depth)||depth<.016f)continue;
                float bottom=center.y-Mathf.Sqrt(Mathf.Max(0,radius*radius-offset*offset));
                float submerged=level-bottom;
                if(submerged<=best)continue;
                best=submerged;point=new Vector3(p.x,level,p.z);dep=depth;immersion=Mathf.Max(0,submerged);found=true;
            }
            return found;
        }
        float R(){unchecked{random=random*1664525u+1013904223u;return (random>>8)/16777216f;}}
        void LateUpdate(){
            if(!motor||!world||surface==null)return;
            if(NativeUpdateGate.IsBlocked){surface.Clear();if(display)display.enabled=false;if(spray)spray.Clear();System.Array.Clear(runoff,0,runoff.Length);System.Array.Clear(carry,0,carry.Length);return;}
            if(motor.InputSuspended){for(int i=0;i<4;i++)wasWet[i]=false;System.Array.Clear(runoff,0,runoff.Length);if(display)display.enabled=false;return;}
            int q=motor.EffectsQuality;Vector3 movement=motor.WaterMotion;float speed=movement.magnitude,dt=Mathf.Min(.08f,Time.unscaledDeltaTime),now=Time.unscaledTime;
            Vector3 right=Vector3.ProjectOnPlane(motor.transform.right,Vector3.up).normalized;
            Vector3 forward=Vector3.ProjectOnPlane(motor.transform.forward,Vector3.up).normalized;
            Vector3 dir=speed>.12f?movement/speed:forward;bool ahead=Vector3.Dot(dir,forward)>=0;
            if(dir.sqrMagnitude<.01f)dir=Vector3.forward;if(right.sqrMagnitude<.01f)right=Vector3.right;
            Vector3 lead=Vector3.zero;float leadForce=0;int leadCount=0;
            bool hotReset=false;int count=Mathf.Min(4,motor.WaterWheelCount);
            for(int i=0;i<4;i++){
                wet[i]=false;force[i]=0;
                if(i>=count||!motor.GetWaterWheel(i,out Vector3 center,out float radius,out bool isFront)){wasWet[i]=false;continue;}
                Vector3 motion=motor.WaterMotionAt(center);float wheelSpeed=motion.magnitude;
                Vector3 wheelDir=wheelSpeed>.12f?motion/wheelSpeed:dir;
                if(!FindContact(center,radius,wheelDir,out Vector3 contact,out float depth,out float immersion)){
                    if(wasWet[i]&&wheelSpeed>.18f&&!world.TryWater(center.x,center.z,out _,out _))
                        BeginExit(i,center,wheelDir,right,wheelSpeed,now);
                    if(carry[i]>.01f){if(spray)EmitCarry(i,center,radius,wheelDir,right,wheelSpeed,dt);carry[i]=Mathf.Max(0,carry[i]-dt*.75f);}
                    wasWet[i]=false;budget[i]=0;continue;
                }
                wet[i]=true;front[i]=isFront;wheel[i]=contact;
                // Contact is the measured submerged tire, not throttle or a
                // fixed effect on the car. Stationary cars create no spray.
                float wetness=Mathf.Max(.32f*Sat(depth/.16f),Mathf.Sqrt(Sat((immersion+.025f)/.22f)));
                // Physical pressure grows rapidly at walking speed, then levels
                // off. Wheel velocity includes sliding and turning, not throttle.
                float f=Mathf.Pow(Sat(wheelSpeed/6.5f),.78f)*wetness;force[i]=f;priorForce[i]=f;carry[i]=Mathf.Max(carry[i],wetness);
                if(!surface.Contains(wheel[i])){surface.Touch(wheel[i],now);hotReset=true;}
                else surface.Touch(wheel[i],now);
                float move=wasWet[i]&&!hotReset?Vector3.Distance(previous[i],wheel[i]):0;
                bool enter=!wasWet[i]||hotReset||move>4f;
                int stamps=enter?1:Mathf.Clamp(Mathf.CeilToInt(move/.12f),1,20);
                float weight=Mathf.Clamp((enter?wheelSpeed*dt:move)/.21f,0,2.0f)/stamps;
                float side=Vector3.Dot(center-motor.transform.position,right)<0?-1:1;
                if(enter){
                    // A new wheel entering standing water creates a coherent
                    // downstroke and displaced circumference even at low speed.
                    surface.Stamp(wheel[i],.38f,-.065f*wetness,-.45f*wetness,.06f);
                    surface.Stamp(wheel[i]+right*side*.51f,.62f,.075f*wetness,.52f*wetness,.13f);
                }
                if(wheelSpeed>.18f){
                    for(int j=1;j<=stamps;j++){
                        Vector3 p=enter?wheel[i]:Vector3.Lerp(previous[i],wheel[i],j/(float)stamps);
                        // Four swept negative tire grooves with positive displaced
                        // ridges on both sides. No gap at higher frame-to-frame speed.
                        surface.Stamp(p,.39f,-.155f*f*weight,-.52f*f*weight,.20f*f*weight);
                        surface.Stamp(p+right*side*.58f,.66f,.096f*f*weight,.39f*f*weight,.37f*f*weight);
                        surface.Stamp(p-right*side*.40f,.52f,.055f*f*weight,.28f*f*weight,.23f*f*weight);
                        surface.Stamp(p+wheelDir*.55f+side*right*.15f,.68f,.071f*f*weight,.32f*f*weight,.27f*f*weight);
                        // Longer churning trough behind each tire. The surface,
                        // not a detached particle emitter, carries the trail.
                        surface.Stamp(p-wheelDir*.65f,.42f,-.034f*f*weight,-.085f*f*weight,.34f*f*weight);
                    }
                    if(isFront==ahead){lead+=wheel[i];leadForce+=f;leadCount++;}
                    if(spray)Emit(i,center,wheel[i],wheelDir,right,side,wheelSpeed,f,q,dt,enter);
                }
                previous[i]=wheel[i];wasWet[i]=true;
            }
            if(leadCount>=2&&speed>.22f){
                // Front pressure wave spanning the axle expands into a wide V.
                lead/=leadCount;float f=leadForce/leadCount,weight=Mathf.Clamp(speed*dt/.21f,0,2.0f);
                for(int i=-4;i<=4;i++){
                    float u=i/4f;Vector3 p=lead+right*(u*1.48f)+dir*(1.12f-.60f*Mathf.Abs(u));
                    float a=f*(1-.32f*Mathf.Abs(u))*weight;
                    surface.Stamp(p,.64f,.050f*a,.28f*a,.30f*a);
                    surface.Stamp(p-dir*.62f,.61f,-.060f*a,-.28f*a,.12f*a);
                }
                // A pair of diagonal, receding surface wakes continuously
                // joins the bow with the tracks outside the car's body.
                for(int side=-1;side<=1;side+=2)for(int j=0;j<5;j++){
                    float u=j/4f;Vector3 p=lead+right*side*(1.02f+u*.85f)-dir*(.16f+u*2.4f);
                    float a=f*weight*(1-u*.70f);
                    surface.Stamp(p,.55f,.023f*a,.13f*a,.20f*a);
                }
            }
            surface.Advance(dt,now);
            if(spray){var main=spray.main;int max=q==0?104:q==1?256:480;if(main.maxParticles!=max)main.maxParticles=max;}
            if(mesh&&now>=nextBake){
                nextBake=now+(q==0?.055f:.025f);pos.Clear();uv.Clear();col.Clear();tris.Clear();
                for(int i=0;i<4;i++)if(wet[i]&&force[i]>.075f)DrawSheet(wheel[i],force[i],dir,right,Vector3.Dot(wheel[i]-motor.transform.position,right)<0?-1:1,now,q);
                if(leadCount>=2&&leadForce>.12f)DrawBow(lead,leadForce/leadCount,dir,right,now,q);
                for(int i=0;i<runoff.Length;i++)if(runoff[i].live)DrawRunoff(i,now,q);
                // Nothing is rendered when dry; avoid touching native mesh buffers until the next visible wake.
                if(tris.Count==0){display.enabled=false;return;}
                mesh.Clear(false);mesh.SetVertices(pos);mesh.SetUVs(0,uv);mesh.SetColors(col);mesh.SetTriangles(tris,0,false);mesh.RecalculateNormals();mesh.RecalculateBounds();
                display.enabled=true;
            }
        }
        // Only real shallow-water exit events generate the outflow sheet.
        // Locate the physical bank between the last submerged tread and the
        // newly dry wheel. A second tire of the same axle expands it into a
        // broad body-width sheet, rather than two painted wheel stripes.
        void BeginExit(int index,Vector3 center,Vector3 direction,Vector3 right,float speed,float now){
            Vector3 old=previous[index];
            if(!surface.Contains(old)||Vector3.Dot(center-old,direction)<.035f||Vector3.Distance(center,old)>3.5f)return;
            Vector3 start=old,end=new Vector3(center.x,old.y,center.z);
            if(!world.TryWater(start.x,start.z,out _,out _))return;
            for(int j=0;j<7;j++){
                Vector3 mid=(start+end)*.5f;
                if(world.TryWater(mid.x,mid.z,out _,out _))start=mid;else end=mid;
            }
            Vector3 root=start-direction*.045f;root.y=old.y;
            Vector3 across=Vector3.Cross(Vector3.up,direction).normalized;
            if(across.sqrMagnitude<.05f)across=right;
            float power=Mathf.Max(.17f,priorForce[index]);
            exitTime[index]=now;exitRoot[index]=root;exitDir[index]=direction;
            runoff[index]=new Runoff{live=true,root=root,direction=direction,across=across,vehicleAtExit=motor.transform.position,
                birth=now,reach=BankReachMultiplier*Mathf.Clamp(.22f+speed*.095f, .25f,.90f),halfWidth=.31f+.13f*power,strength=power,level=old.y};
            int partner=index^1,axle=index/2;
            if(now-exitTime[partner]<.45f&&Vector3.Dot(exitDir[partner],direction)>.53f&&
               Mathf.Abs(exitRoot[partner].y-root.y)<.32f&&Vector3.Distance(exitRoot[partner],root)<3.9f){
                // Full-width displaced water momentarily follows the vehicle
                // across the bank, then retracts towards its source.
                Vector3 middle=(root+exitRoot[partner])*.5f;middle.y=old.y;
                float half=Mathf.Clamp(Vector3.Distance(root,exitRoot[partner])*.5f+.32f,.86f,1.50f);
                runoff[4+axle]=new Runoff{live=true,root=middle,direction=direction,across=across,vehicleAtExit=motor.transform.position,
                    birth=now,reach=BankReachMultiplier*Mathf.Clamp(.36f+speed*.115f,.36f,1.18f),halfWidth=half,strength=Mathf.Max(power,priorForce[partner]),level=old.y};
                runoff[index].live=false;runoff[partner].live=false;
            }
        }
        void EmitCarry(int index,Vector3 center,float radius,Vector3 dir,Vector3 right,float speed,float dt){
            if(speed<.2f){carryBudget[index]=0;return;}
            carryBudget[index]+=dt*carry[index]*Mathf.Min(10,2+speed*1.5f);
            int count=Mathf.Min(3,Mathf.FloorToInt(carryBudget[index]));carryBudget[index]-=count;
            for(int j=0;j<count;j++){
                Vector3 p=center-dir*radius*.65f+right*(R()-.5f)*.24f-Vector3.up*radius*.32f;
                Vector3 v=dir*(speed*.25f+R()*.25f)+Vector3.up*(.18f+.42f*R())+right*(R()-.5f)*.5f;
                spray.Emit(new ParticleSystem.EmitParams{position=p,velocity=v,startColor=new Color(.61f,.76f,.80f,.60f),startLifetime=.22f+.19f*R(),startSize=.015f+.033f*R()},1);
            }
        }
        void DrawRunoff(int index,float now,int q){
            Runoff a=runoff[index];float age=now-a.birth;
            if(age>=BankLifetime){runoff[index].live=false;return;}
            float travel=Mathf.Max(0,Vector3.Dot(motor.transform.position-a.vehicleAtExit,a.direction));
            // The leading edge follows the actual car briefly, releases and
            // moves backwards. No water is permanently left on dry ground.
            float grow=Mathf.SmoothStep(0,1,Sat(age/.36f));
            float relax=1-Mathf.SmoothStep(0,1,Sat((age-.62f)/(BankLifetime-.62f)));
            // Larger coherent mass at the bank; car travel pulls the lip outward
            // before it reverses. Four times the former maximum dry-bank reach.
            float reach=Mathf.Min(a.reach, .14f+travel+a.reach*.46f*grow)*grow*relax;
            if(reach<.035f)return;
            if(!a.returned&&age>1.02f){
                // The returning sheet joins the same numerical surface field.
                surface.Stamp(a.root-a.direction*.19f,.78f,.058f*a.strength,.21f*a.strength,.07f);
                a.returned=true;runoff[index]=a;
            }
            // Preserve sampling density over the expanded sheet, while keeping
            // one mesh and a bounded number of vertices on low-end devices.
            int rows=Mathf.Clamp(Mathf.CeilToInt(reach/(q==0?.37f:.21f)),q==0?8:12,q==0?16:28),cols=q==0?6:10,first=pos.Count;
            uint blocked=0;
            for(int j=0;j<=rows;j++){
                float u=j/(float)rows;
                for(int k=0;k<=cols;k++){
                    float v=k/(float)cols,across=2*v-1;
                    float edge=1-Mathf.SmoothStep(0,1,Sat((Mathf.Abs(across)-.57f)/.43f));
                    float endFade=1-Mathf.SmoothStep(0,1,Sat((u-.72f)/.28f));
                    float tipLength=1-.28f*across*across+.045f*Mathf.Sin(across*7+age*4);
                    Vector3 p=a.root+a.direction*(-.21f+u*(.21f+reach*tipLength))+
                        a.across*(across*a.halfWidth*(.82f+.18f*Mathf.Sin(u*Mathf.PI)));
                    float opacity=0,air=0;
                    uint bit=1u<<k;
                    float head=.30f+.18f*a.strength;
                    if(world.TryWater(p.x,p.z,out float wl,out _)){
                        p.y=wl+.028f+surface.HeightAt(p.x,p.z);
                        if((blocked&bit)==0)opacity=.38f+.24f*a.strength;
                    }else if(world.Sample(p.x,p.z,out float ground,out Vector3 normal)&&normal.y>.76f&&ground<=a.level+head&&ground>=a.level-.24f){
                        float flow=1-Mathf.SmoothStep(0,1,Sat((ground-a.level)/head));
                        float thickness=(.025f+.085f*a.strength)*Mathf.Sin(u*Mathf.PI)*relax*flow;
                        p.y=ground+.023f+thickness;
                        if((blocked&bit)==0)opacity=(.76f+.20f*a.strength)*flow;
                    }else{
                        // A column may not jump a dry gap, a cliff or a high ridge.
                        blocked|=bit;p.y=a.level+.01f;
                    }
                    opacity*=edge*endFade*relax*Mathf.SmoothStep(0,1,Sat(u/.12f));
                    air=(.10f+.10f*a.strength)*Mathf.Sin(u*Mathf.PI);
                    pos.Add(transform.InverseTransformPoint(p));uv.Add(new Vector2(v,u+age*.1f));col.Add(new Color(.30f+.70f*air,.80f,.90f,Sat(opacity)));
                }
            }
            for(int j=0;j<rows;j++)for(int k=0;k<cols;k++){
                int i=first+j*(cols+1)+k,next=i+cols+1;Quad(i,i+1,next,next+1);
            }
        }
        void Emit(int index,Vector3 center,Vector3 point,Vector3 dir,Vector3 right,float side,float speed,float f,int quality,float dt,bool entry){
            float rate=(quality==0?20:quality==1?36:62)*f;
            budget[index]+=dt*rate+(entry?5*f:0);int count=Mathf.Min(12,Mathf.FloorToInt(budget[index]));if(count<=0)return;budget[index]-=count;
            for(int k=0;k<count;k++){
                float jitter=(R()-.5f)*.35f;Vector3 p=point+right*(side*(.34f+.28f*R())+jitter)+dir*((R()-.4f)*.76f);
                if(!world.TryWater(p.x,p.z,out float level,out _))continue;
                p.y=level+surface.HeightAt(p.x,p.z)+.08f;
                float outward=(.65f+2.35f*f)*(.6f+.7f*R());float upward=(.48f+1.65f*f)*(.62f+.65f*R());
                Vector3 velocity=right*(side*outward)+Vector3.up*upward-dir*(.30f+speed*.40f)*R();
                Color tint=Color.Lerp(new Color(.56f,.78f,.83f,.72f),new Color(.95f,.99f,.98f,.96f),R());
                spray.Emit(new ParticleSystem.EmitParams{position=p,velocity=velocity,startColor=tint,startLifetime=.43f+.58f*R(),startSize=.018f+(.04f+.065f*f)*R(),rotation=R()*360},1);
            }
        }
        int V(Vector3 p,float u,float v,float alpha,float aeration,float height){
            if(world.TryWater(p.x,p.z,out float level,out _))p.y=level+.026f+surface.HeightAt(p.x,p.z)+height;
            else {p.y+=height;if(height<.05f)alpha=0;}
            pos.Add(transform.InverseTransformPoint(p));uv.Add(new Vector2(u,v));col.Add(new Color(.30f+.70f*aeration,.80f,.90f,Sat(alpha)));return pos.Count-1;
        }
        void Quad(int a,int b,int c,int d){tris.Add(a);tris.Add(b);tris.Add(c);tris.Add(c);tris.Add(b);tris.Add(d);}
        void DrawSheet(Vector3 point,float f,Vector3 dir,Vector3 right,float side,float time,int q){
            // A curling water fan attached to the rising liquid surface.
            // The leading edge is smooth water, the curved tips aerate
            // into broken lace and droplets. Forms a sheet, not a ribbon.
            int along=q==0?9:15,across=q==0?7:11,start=pos.Count;
            for(int j=0;j<=along;j++){
                float s=j/(float)along,shape=Mathf.Sin(s*Mathf.PI);
                float wobble=.92f+.08f*Mathf.Sin(s*18-time*8+point.z*.4f);
                for(int k=0;k<=across;k++){
                    float u=k/(float)across;
                    float lift=Mathf.Pow(Mathf.Sin(u*Mathf.PI*.91f),1.15f)*shape*wobble*(.025f+.37f*f);
                    float reach=.10f+u*(.32f+.88f*f)*(.52f+.48f*shape)-.22f*f*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.62f,1,u));
                    Vector3 p=point+right*side*reach+dir*(.58f-1.70f*s-u*.72f*f);
                    float edge=Mathf.Pow(Mathf.Max(0,shape),.68f),tip=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.43f,1,u));
                    float alpha=Mathf.Sqrt(f)*edge*(.76f+.12f*tip)*(1-.23f*tip);
                    V(p,u,s,alpha,.07f+.60f*tip,lift);
                }
            }
            for(int j=0;j<along;j++)for(int k=0;k<across;k++){
                int a=start+j*(across+1)+k,b=a+across+1;Quad(a,a+1,b,b+1);
            }
        }
        void DrawBow(Vector3 leading,float f,Vector3 dir,Vector3 right,float now,int q){
            int segments=q==0?12:22,rows=7,start=pos.Count;
            for(int j=0;j<=segments;j++){
                float s=j/(float)segments,theta=Mathf.Lerp(-1.46f,1.46f,s),edge=Mathf.Sin(s*Mathf.PI);
                Vector3 axis=dir*Mathf.Cos(theta)+right*Mathf.Sin(theta);
                for(int k=0;k<=rows;k++){
                    float u=k/(float)rows;Vector3 p=leading+dir*.36f+axis*(.25f+u*(.75f+.58f*f));
                    float h=Mathf.Sin(Mathf.PI*u)*edge*(.025f+.24f*f);
                    V(p,u,s,Mathf.Sqrt(f)*edge*Mathf.Sin(Mathf.PI*u)*.80f,.06f+.55f*u,h);
                }
            }
            for(int j=0;j<segments;j++)for(int k=0;k<rows;k++){int a=start+j*(rows+1)+k,b=a+rows+1;Quad(a,a+1,b,b+1);}
        }
        void OnDestroy(){if(mesh)Destroy(mesh);surface?.Dispose();}
    }
}
