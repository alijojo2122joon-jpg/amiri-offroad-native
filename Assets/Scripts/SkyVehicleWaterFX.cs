using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
namespace AmiriOffroad.Native {
    // All splash/wake emitters are driven by actual wheel contact with sampled
    // water depth. Bounded history, one dynamic wake mesh, one particle system.
    public sealed class SkyVehicleWaterFX : MonoBehaviour {
        struct TrailPoint {public Vector3 P,Side;public float Time,Depth,Strength;}
        readonly List<TrailPoint>[] history={new List<TrailPoint>(24),new List<TrailPoint>(24),new List<TrailPoint>(24),new List<TrailPoint>(24)};
        readonly Vector3[] wheel=new Vector3[4];readonly float[] waterY=new float[4],waterDepth=new float[4],budget=new float[4];
        readonly bool[] wet=new bool[4],front=new bool[4];
        readonly List<Vector3> pos=new List<Vector3>(420);
        readonly List<Vector2> uv=new List<Vector2>(420);
        readonly List<Color> col=new List<Color>(420);
        readonly List<int> tris=new List<int>(960);
        VehicleMotor motor;SkyAdventureWorld world;Mesh mesh;MeshRenderer display;ParticleSystem spray;
        float nextBake;uint random=9417;
        public void Init(VehicleMotor vehicle,SkyAdventureWorld terrain){
            motor=vehicle;world=terrain;
            var wakeMat=Resources.Load<Material>("Materials/SkyWaterWake");
            if(wakeMat){
                mesh=new Mesh{name="Vehicle bow wave and foam ribbons"};mesh.MarkDynamic();gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
                display=gameObject.AddComponent<MeshRenderer>();display.sharedMaterial=wakeMat;display.shadowCastingMode=ShadowCastingMode.Off;display.receiveShadows=false;display.enabled=false;
            }
            var sprayMat=Resources.Load<Material>("Materials/SkyWaterSpray");
            if(sprayMat){
                var go=new GameObject("Wheel water droplets");go.transform.SetParent(transform,false);
                spray=go.AddComponent<ParticleSystem>();spray.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
                var main=spray.main;main.loop=true;main.playOnAwake=false;main.maxParticles=220;main.startLifetime=.65f;main.startSize=.13f;
                main.simulationSpace=ParticleSystemSimulationSpace.World;main.gravityModifier=1.05f;main.startSpeed=0;
                var em=spray.emission;em.enabled=false;var shape=spray.shape;shape.enabled=false;
                var fade=spray.colorOverLifetime;fade.enabled=true;var gradient=new Gradient();
                gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},new[]{new GradientAlphaKey(.0f,0),new GradientAlphaKey(.92f,.08f),new GradientAlphaKey(.70f,.45f),new GradientAlphaKey(0,1)});
                fade.color=new ParticleSystem.MinMaxGradient(gradient);
                var r=go.GetComponent<ParticleSystemRenderer>();r.sharedMaterial=sprayMat;r.renderMode=ParticleSystemRenderMode.Stretch;r.lengthScale=1.45f;r.velocityScale=.13f;r.shadowCastingMode=ShadowCastingMode.Off;
                spray.Play();
            }
        }
        float R(){unchecked{random=random*1664525u+1013904223u;return (random>>8)/16777216f;}}
        static float Sat(float value)=>Mathf.Clamp01(value);
        void LateUpdate(){
            if(!motor||!world)return;
            if(NativeUpdateGate.IsBlocked||motor.InputSuspended){if(display)display.enabled=false;if(spray)spray.Clear();foreach(var track in history)track.Clear();return;}
            int q=motor.EffectsQuality;float speed=Mathf.Abs(motor.Speed),dt=Mathf.Min(.08f,Time.unscaledDeltaTime),now=Time.unscaledTime;
            Vector3 right=Vector3.ProjectOnPlane(motor.transform.right,Vector3.up).normalized;
            Vector3 dir=Vector3.ProjectOnPlane(motor.transform.forward,Vector3.up).normalized*Mathf.Sign(motor.Speed);
            if(dir.sqrMagnitude<.01f)dir=Vector3.forward;if(right.sqrMagnitude<.01f)right=Vector3.right;
            Vector3 lead=Vector3.zero;float leadDepth=0,leadLevel=0;int leadCount=0;
            int count=Mathf.Min(4,motor.WaterWheelCount);
            for(int i=0;i<4;i++){
                wet[i]=false;var track=history[i];while(track.Count>0&&(now-track[0].Time>2.65f||Vector3.Distance(track[0].P,motor.transform.position)>24))track.RemoveAt(0);
                if(i>=count||!motor.GetWaterWheel(i,out Vector3 center,out float radius,out bool isFront))continue;
                if(!world.TryWater(center.x,center.z,out float level,out float depth)||level<center.y-radius-.045f||depth<.018f){budget[i]=0;continue;}
                wet[i]=true;front[i]=isFront;wheel[i]=new Vector3(center.x,level+.034f,center.z);waterY[i]=level;waterDepth[i]=depth;
                if(speed>.40f){
                    float strength=Sat(speed/5.5f)*Sat(depth/.22f);
                    if(track.Count==0||now-track[track.Count-1].Time>.10f||(wheel[i]-track[track.Count-1].P).sqrMagnitude>.16f){
                        track.Add(new TrailPoint{P=wheel[i],Side=right,Time=now,Depth=depth,Strength=strength});if(track.Count>22)track.RemoveAt(0);
                    }
                    if(isFront==(motor.Speed>=0)){lead+=wheel[i];leadDepth+=depth;leadLevel+=level;leadCount++;}
                    if(spray)Emit(i,center,dir,right,speed,depth,level,q,dt);
                }
            }
            if(spray){var main=spray.main;int maximum=q==0?52:q==1?124:220;if(main.maxParticles!=maximum)main.maxParticles=maximum;}
            if(mesh&&Time.unscaledTime>=nextBake){
                nextBake=Time.unscaledTime+(q==0?.10f:.055f);pos.Clear();uv.Clear();col.Clear();tris.Clear();
                for(int i=0;i<4;i++)DrawTrail(history[i],now,q);
                if(leadCount>0&&speed>.65f)DrawBow(lead/leadCount,leadDepth/leadCount,leadLevel/leadCount,dir,right,speed,q);
                mesh.Clear(false);mesh.SetVertices(pos);mesh.SetUVs(0,uv);mesh.SetColors(col);mesh.SetTriangles(tris,0,false);mesh.RecalculateBounds();
                display.enabled=tris.Count>0;
            }
        }
        void Emit(int index,Vector3 center,Vector3 dir,Vector3 right,float speed,float depth,float level,int quality,float dt){
            float force=Sat(speed/6.2f)*Sat(depth/.24f);
            float rate=(quality==0?12:quality==1?24:42)*force;
            budget[index]+=dt*rate;int count=Mathf.Min(5,Mathf.FloorToInt(budget[index]));if(count<=0)return;budget[index]-=count;
            float side=Vector3.Dot(center-motor.transform.position,right)<0?-1:1;
            for(int k=0;k<count;k++){
                float jitter=(R()-.5f)*.38f;
                Vector3 p=new Vector3(center.x,level+.025f,center.z)+right*(side*.10f+jitter)+dir*((R()-.4f)*.45f);
                if(!world.TryWater(p.x,p.z,out _,out _))continue;
                float outward=(.9f+3.4f*force)*(.64f+.72f*R());
                Vector3 velocity=right*(side*outward)+Vector3.up*((.85f+2.6f*force)*(.65f+.65f*R()))-dir*(.35f+speed*.28f)*R();
                Color tint=Color.Lerp(new Color(.65f,.82f,.83f,.72f),new Color(.94f,.99f,.98f,.95f),R());
                var emit=new ParticleSystem.EmitParams{position=p,velocity=velocity,startColor=tint,startLifetime=.32f+.55f*R(),startSize=.035f+(.065f+.08f*force)*R(),rotation=R()*360};
                spray.Emit(emit,1);
            }
        }
        int V(Vector3 p,float u,float v,float alpha,float ridge){
            if(world.TryWater(p.x,p.z,out float level,out _))p.y=level+.038f+ridge;else alpha=0;
            pos.Add(transform.InverseTransformPoint(p));uv.Add(new Vector2(u,v));col.Add(new Color(.90f,.98f,1,Sat(alpha)));return pos.Count-1;
        }
        void Quad(int a,int b,int c,int d){tris.Add(a);tris.Add(b);tris.Add(c);tris.Add(c);tris.Add(b);tris.Add(d);}
        void DrawTrail(List<TrailPoint> track,float now,int q){
            for(int i=1;i<track.Count;i++){
                TrailPoint a=track[i-1],b=track[i];if(b.Time-a.Time>.55f||(b.P-a.P).sqrMagnitude>16)continue;
                float ageA=now-a.Time,ageB=now-b.Time;
                float wA=.22f+ageA*.29f+a.Depth*.65f,wB=.22f+ageB*.29f+b.Depth*.65f;
                float alphaA=(1-Sat(ageA/2.65f))*a.Strength*.61f,alphaB=(1-Sat(ageB/2.65f))*b.Strength*.61f;
                if(alphaA<.01f&&alphaB<.01f)continue;
                int k=pos.Count;
                V(a.P-a.Side*wA,0,a.Time*.8f,alphaA,0);V(a.P+a.Side*wA,1,a.Time*.8f,alphaA,0);
                V(b.P-b.Side*wB,0,b.Time*.8f,alphaB,0);V(b.P+b.Side*wB,1,b.Time*.8f,alphaB,0);
                Quad(k,k+1,k+2,k+3);
            }
        }
        void DrawBow(Vector3 leading,float depth,float level,Vector3 dir,Vector3 side,float speed,int q){
            float force=Sat(speed/6.0f)*Sat(depth/.23f);int segments=q==0?8:q==1?12:16;
            // Crescent ahead of the leading axle, diverging to the sides.
            // Crest height responds to speed/depth and is zero at outer edge.
            for(int j=0;j<=segments;j++){
                float u=j/(float)segments,theta=Mathf.Lerp(-1.39f,1.39f,u);
                Vector3 axis=dir*Mathf.Cos(theta)+side*Mathf.Sin(theta);
                Vector3 center=leading+dir*.46f+axis*(.78f+force*.67f);
                float edge=Mathf.Sin(u*Mathf.PI);float spread=.20f+force*.35f;
                V(center-axis*spread,0,u*4,force*.37f*edge,0);
                V(center,.48f,u*4,force*.95f*edge,.025f+.23f*force*edge);
                V(center+axis*spread,1,u*4,force*.40f*edge,0);
            }
            int baseIndex=pos.Count-(segments+1)*3;
            for(int j=0;j<segments;j++)for(int k=0;k<2;k++){
                int a=baseIndex+j*3+k,b=a+3;Quad(a,a+1,b,b+1);
            }
        }
        void OnDestroy(){if(mesh)Destroy(mesh);}
    }
}
