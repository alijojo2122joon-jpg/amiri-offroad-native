using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
namespace AmiriOffroad.Native {
    // Tire and front bumper momentum drive a world-anchored water solver.
    // Each sheet is a curved, connected volume of displaced surface water;
    // airborne droplets supplement it rather than replacing the real wake.
    public sealed class SkyVehicleWaterFX : MonoBehaviour {
        readonly Vector3[] previous=new Vector3[4],wheel=new Vector3[4];
        readonly float[] force=new float[4],budget=new float[4];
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
        float R(){unchecked{random=random*1664525u+1013904223u;return (random>>8)/16777216f;}}
        void LateUpdate(){
            if(!motor||!world||surface==null)return;
            if(NativeUpdateGate.IsBlocked){surface.Clear();if(display)display.enabled=false;if(spray)spray.Clear();return;}
            if(motor.InputSuspended){for(int i=0;i<4;i++)wasWet[i]=false;return;}
            int q=motor.EffectsQuality;float speed=Mathf.Abs(motor.Speed),dt=Mathf.Min(.08f,Time.unscaledDeltaTime),now=Time.unscaledTime;
            Vector3 right=Vector3.ProjectOnPlane(motor.transform.right,Vector3.up).normalized;
            Vector3 dir=Vector3.ProjectOnPlane(motor.transform.forward,Vector3.up).normalized*(motor.Speed<0?-1:1);
            if(dir.sqrMagnitude<.01f)dir=Vector3.forward;if(right.sqrMagnitude<.01f)right=Vector3.right;
            Vector3 lead=Vector3.zero;float leadForce=0;int leadCount=0;
            bool hotReset=false;int count=Mathf.Min(4,motor.WaterWheelCount);
            for(int i=0;i<4;i++){
                wet[i]=false;force[i]=0;
                if(i>=count||!motor.GetWaterWheel(i,out Vector3 center,out float radius,out bool isFront)){wasWet[i]=false;continue;}
                if(!world.TryWater(center.x,center.z,out float level,out float depth)||level<center.y-radius-.065f||depth<.016f){wasWet[i]=false;budget[i]=0;continue;}
                wet[i]=true;front[i]=isFront;wheel[i]=new Vector3(center.x,level,center.z);
                // Contact is the measured submerged tire, not throttle or a
                // fixed effect on the car. Stationary cars create no spray.
                float immersion=Mathf.Max(0,level-(center.y-radius));
                float wetness=Mathf.Max(.38f*Sat(depth/.16f),Mathf.Sqrt(Sat((immersion+.025f)/.24f)));
                float f=Sat(speed/7.5f)*wetness;force[i]=f;
                if(!surface.Contains(wheel[i])){surface.Touch(wheel[i],now);hotReset=true;}
                else surface.Touch(wheel[i],now);
                float move=wasWet[i]&&!hotReset?Vector3.Distance(previous[i],wheel[i]):0;
                bool enter=!wasWet[i]||hotReset||move>4f;
                int stamps=enter?1:Mathf.Clamp(Mathf.CeilToInt(move/.16f),1,20);
                float weight=Mathf.Clamp((enter?speed*dt:move)/.23f,.02f,2.0f)/stamps;
                float side=Vector3.Dot(center-motor.transform.position,right)<0?-1:1;
                if(enter){
                    // A new wheel entering standing water creates a coherent
                    // downstroke and displaced circumference even at low speed.
                    surface.Stamp(wheel[i],.43f,-.045f*wetness,-.32f*wetness,.09f);
                    surface.Stamp(wheel[i]+right*side*.47f,.56f,.055f*wetness,.40f*wetness,.14f);
                }
                if(speed>.25f){
                    for(int j=1;j<=stamps;j++){
                        Vector3 p=enter?wheel[i]:Vector3.Lerp(previous[i],wheel[i],j/(float)stamps);
                        // Four swept negative tire grooves with positive displaced
                        // ridges on both sides. No gap at higher frame-to-frame speed.
                        surface.Stamp(p,.44f,-.115f*f*weight,-.34f*f*weight,.16f*f*weight);
                        surface.Stamp(p+right*.43f,.58f,.055f*f*weight,.22f*f*weight,.27f*f*weight);
                        surface.Stamp(p-right*.43f,.58f,.055f*f*weight,.22f*f*weight,.27f*f*weight);
                        surface.Stamp(p+dir*.58f+side*right*.12f,.64f,.065f*f*weight,.25f*f*weight,.28f*f*weight);
                    }
                    if(isFront==(motor.Speed>=0)){lead+=wheel[i];leadForce+=f;leadCount++;}
                    if(spray)Emit(i,center,wheel[i],dir,right,side,speed,f,q,dt,enter);
                }
                previous[i]=wheel[i];wasWet[i]=true;
            }
            if(leadCount>0&&speed>.45f){
                // Front pressure wave spanning the axle expands into a wide V.
                lead/=leadCount;float f=leadForce/leadCount,weight=Mathf.Clamp(speed*dt/.23f,.02f,2.0f);
                for(int i=-3;i<=3;i++){
                    float u=i/3f;Vector3 p=lead+right*(u*1.32f)+dir*(1.05f-.45f*Mathf.Abs(u));
                    float a=f*(1-.26f*Mathf.Abs(u))*weight;
                    surface.Stamp(p,.65f,.030f*a,.18f*a,.20f*a);
                    surface.Stamp(p-dir*.58f,.57f,-.036f*a,-.18f*a,.10f*a);
                }
            }
            surface.Advance(dt,now);
            if(spray){var main=spray.main;int max=q==0?104:q==1?256:480;if(main.maxParticles!=max)main.maxParticles=max;}
            if(mesh&&now>=nextBake){
                nextBake=now+(q==0?.075f:.035f);pos.Clear();uv.Clear();col.Clear();tris.Clear();
                for(int i=0;i<4;i++)if(wet[i]&&force[i]>.09f)DrawSheet(wheel[i],force[i],dir,right,Vector3.Dot(wheel[i]-motor.transform.position,right)<0?-1:1,now,q);
                if(leadCount>0&&leadForce>.12f)DrawBow(lead,leadForce/leadCount,dir,right,now,q);
                mesh.Clear(false);mesh.SetVertices(pos);mesh.SetUVs(0,uv);mesh.SetColors(col);mesh.SetTriangles(tris,0,false);mesh.RecalculateNormals();mesh.RecalculateBounds();
                display.enabled=tris.Count>0;
            }
        }
        void Emit(int index,Vector3 center,Vector3 point,Vector3 dir,Vector3 right,float side,float speed,float f,int quality,float dt,bool entry){
            float rate=(quality==0?32:quality==1?70:120)*f;
            budget[index]+=dt*rate+(entry?5*f:0);int count=Mathf.Min(12,Mathf.FloorToInt(budget[index]));if(count<=0)return;budget[index]-=count;
            for(int k=0;k<count;k++){
                float jitter=(R()-.5f)*.35f;Vector3 p=point+right*(side*(.34f+.28f*R())+jitter)+dir*((R()-.4f)*.76f);
                if(!world.TryWater(p.x,p.z,out float level,out _))continue;
                p.y=level+surface.HeightAt(p.x,p.z)+.08f;
                float outward=(1.25f+4.7f*f)*(.6f+.7f*R());float upward=(1.3f+3.5f*f)*(.62f+.65f*R());
                Vector3 velocity=right*(side*outward)+Vector3.up*upward-dir*(.30f+speed*.40f)*R();
                Color tint=Color.Lerp(new Color(.56f,.78f,.83f,.72f),new Color(.95f,.99f,.98f,.96f),R());
                spray.Emit(new ParticleSystem.EmitParams{position=p,velocity=velocity,startColor=tint,startLifetime=.43f+.58f*R(),startSize=.028f+(.07f+.11f*f)*R(),rotation=R()*360},1);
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
            int along=q==0?7:11,across=q==0?5:8,start=pos.Count;
            for(int j=0;j<=along;j++){
                float s=j/(float)along,shape=Mathf.Sin(s*Mathf.PI);
                float wobble=.92f+.08f*Mathf.Sin(s*18-time*8+point.z*.4f);
                for(int k=0;k<=across;k++){
                    float u=k/(float)across;
                    float lift=Mathf.Pow(Mathf.Sin(u*Mathf.PI*.86f),1.2f)*shape*wobble*(.14f+.78f*f);
                    float reach=.22f+u*(.65f+1.45f*f)*(.52f+.48f*shape);
                    Vector3 p=point+right*side*reach+dir*(.58f-1.85f*s-u*.87f*f);
                    float edge=Mathf.Pow(Mathf.Max(0,shape),.65f),tip=Mathf.SmoothStep(.0f,1,u);
                    float alpha=f*edge*(.76f+.22f*tip)*(1-.33f*tip);
                    V(p,u,s,alpha,tip*.90f,lift);
                }
            }
            for(int j=0;j<along;j++)for(int k=0;k<across;k++){
                int a=start+j*(across+1)+k,b=a+across+1;Quad(a,a+1,b,b+1);
            }
        }
        void DrawBow(Vector3 leading,float f,Vector3 dir,Vector3 right,float now,int q){
            int segments=q==0?9:16,rows=5,start=pos.Count;
            for(int j=0;j<=segments;j++){
                float s=j/(float)segments,theta=Mathf.Lerp(-1.46f,1.46f,s),edge=Mathf.Sin(s*Mathf.PI);
                Vector3 axis=dir*Mathf.Cos(theta)+right*Mathf.Sin(theta);
                for(int k=0;k<=rows;k++){
                    float u=k/(float)rows;Vector3 p=leading+dir*.38f+axis*(.52f+u*(.77f+.62f*f));
                    float h=Mathf.Sin(Mathf.PI*u)*edge*(.15f+.33f*f);
                    V(p,u,s,f*edge* Mathf.Sin(Mathf.PI*u)*.70f,.20f+.62f*u,h);
                }
            }
            for(int j=0;j<segments;j++)for(int k=0;k<rows;k++){int a=start+j*(rows+1)+k,b=a+rows+1;Quad(a,a+1,b,b+1);}
        }
        void OnDestroy(){if(mesh)Destroy(mesh);surface?.Dispose();}
    }
}
