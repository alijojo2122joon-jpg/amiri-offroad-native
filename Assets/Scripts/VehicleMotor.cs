using System;
using System.Collections.Generic;
using UnityEngine;
namespace AmiriOffroad.Native {
    // Four-wheel native forces using the original Cruiser's normalized spring and inertial constants.
    public sealed class VehicleMotor : MonoBehaviour {
        public MapData Map; public TerrainStream Stream;public VolumeSnow Snow;public SkyAdventureWorld Sky;
        public float Throttle,Steering,Brake,Speed;public bool WheelInput,InputSuspended;
        public int Gear=1;public bool Ready;
        bool autoReverse;float reverseHold;
        public string GearLabel=>Gear==1?"D":Gear==-1?"R":Gear==0?"N":"P";
        public void SelectGear(int next){if(Mathf.Abs(Speed)>.4f)return;Gear=next;autoReverse=false;reverseHold=0;}
        public float EngineRpm{get;private set;}=780;public int DriveRatio{get;private set;}=1;
        public float MaxSpeed=IslandTerrainPhysics.TopSpeed;public CarTuning Tuning{get;private set;}
        public bool IsBMW{get;private set;}
        MaterialPropertyBlock tintBlock;
        public Func<float,float,float> WaterLevel;
        public int GroundedWheels { get; private set; }
        public int WaterWheelCount=>wheels.Count;
        // Actual horizontal movement, including vehicle sideways slip; no input or steering changes.
        public Vector3 WaterMotion=>body?Vector3.ProjectOnPlane(body.linearVelocity,Vector3.up):Vector3.zero;
        public Vector3 WaterMotionAt(Vector3 worldPoint)=>body?Vector3.ProjectOnPlane(body.GetPointVelocity(worldPoint),Vector3.up):Vector3.zero;
        public bool GetWaterWheel(int index,out Vector3 center,out float radius,out bool front){center=default;radius=0;front=false;if(index<0||index>=wheels.Count)return false;var wheel=wheels[index];center=transform.TransformPoint(wheel.at+Vector3.up*wheel.compression);radius=wheel.radius;front=wheel.key.Contains("_f");return true;}
        float submergedTime;
        public string SurfaceName { get; private set; }="Gravel";
        readonly List<Wheel> wheels=new();readonly List<VisualWheel> visuals=new();
        sealed class Wheel {public string key;public Vector3 at,contact,contactNormal=Vector3.up;public float radius,compression,spin,sprayBudget,dustBudget,dustCooldown,dustEnvelope,load;public bool supported,dustHeavyLast;}
        sealed class VisualWheel {public Wheel wheel; public Transform steer,roll;public Vector3 neutralAt;public Quaternion neutral;public bool front;}
        public Vector3 DriverCamera{get;private set;}=new Vector3(-.40f,1.52f,.05f);public Vector3 HoodCamera{get;private set;}=new Vector3(0,1.38f,1.10f);
        public float WeatherGrip=1;public float BodyWetness;int effectsQuality=1;public int EffectsQuality{get=>effectsQuality;set{effectsQuality=value;if(tracks)tracks.SetVisible(value>=2);if(tireSpray&&value==0)tireSpray.Clear();}}public bool EngineOn{get;private set;}=true;public bool LightsOn{get;private set;}
        VehicleEquipment equipment;public void RefreshEquipment(){if(equipment){equipment.Reload();equipment.SetLights(LightsOn);}}
        Light[] headlights;AudioSource effects;Transform cabinSteering;ParticleSystem tireSpray;TireTrail tracks;uint sprayRandom=7319;
        readonly List<LampSurface> lamps=new();readonly List<LampSurface> rearLens=new();readonly List<LampSurface> paintedSurfaces=new();MaterialPropertyBlock lampBlock;int lampState=-1,wetnessStep=-1;
        sealed class LampSurface{public Renderer Renderer;public int Slot,Kind;}
        static readonly int BeamLeft=Shader.PropertyToID("_AmiriHeadlampLeft"),BeamRight=Shader.PropertyToID("_AmiriHeadlampRight"),BeamDir=Shader.PropertyToID("_AmiriHeadlampDirection");
        static readonly int Emission=Shader.PropertyToID("_EmissionColor");
        Rigidbody body;LODGroup detailGroup;DriveAudioMixer audioMixer;public bool CabinAudio;float steer,steeringDemand;float wheelbase=2.82f;float shiftAt;int forcedLOD=-2;
        static readonly string[] Keys={"wheel_fr","wheel_fl","wheel_rr","wheel_rl"};
        static readonly Vector3[] BmwHull=BMWVehiclePack.ChassisHull();
        static readonly Vector3[] Hull={new(-.92f,.25f,-2.2f),new(.92f,.25f,-2.2f),new(-.92f,.25f,2.2f),new(.92f,.25f,2.2f),new(-.94f,1.35f,-1.2f),new(.94f,1.35f,-1.2f),new(-.94f,1.5f,1.2f),new(.94f,1.5f,1.2f)};
        float Level(float x,float z)=>WaterLevel!=null?WaterLevel(x,z):0;
        float Ground(float x,float z){if(Sky){if(!Sky.Sample(x,z,out float skyHeight,out _))return -1000f;if(Sky.TryMud(x,z,out _,out float support,out _))skyHeight=Mathf.Max(skyHeight,support);return skyHeight;}float h=Stream!=null?Stream.PhysicalHeight(x,z):Map.Ground(x,z),wl=Level(x,z);return wl>100&&z>850&&h<wl?wl:h+(Snow?Snow.CompressedDepth(x,z):0);}
        Vector3 Normal(float x,float z){if(Sky)return Sky.Sample(x,z,out _,out Vector3 n)?n:Vector3.up;const float d=1.2f;return new Vector3(Ground(x-d,z)-Ground(x+d,z),2*d,Ground(x,z-d)-Ground(x,z+d)).normalized;}
        IslandTerrainPhysics.Surface SurfaceAt(float x,float z)=>Sky?Sky.DrivingSurface(x,z):IslandTerrainPhysics.Classify(Map,x,z,Level(x,z));
        public void Init(MapData map,TerrainStream stream,Vector3 spawn,GameObject model,GameObject low,SkyAdventureWorld sky=null){
            Map=map;Stream=stream;Sky=sky;transform.position=spawn;Tuning=new CarTuning();IsBMW=BMWVehiclePack.IsBMW(model);
            body=gameObject.AddComponent<Rigidbody>();body.mass=IsBMW?BMWVehiclePack.Mass:2200;body.centerOfMass=IsBMW?BMWVehiclePack.CenterOfMass:new Vector3(0,.55f,0);body.automaticInertiaTensor=false;body.inertiaTensorRotation=Quaternion.identity;
            // A colliderless Rigidbody otherwise uses (1,1,1) kg*m². Match original vehicle's normalized inertia, scaled by mass.
            body.inertiaTensor=IsBMW?BMWVehiclePack.Inertia:new Vector3(4780,4525,1760);body.isKinematic=true;body.useGravity=false;body.interpolation=RigidbodyInterpolation.Interpolate;body.linearDamping=IslandTerrainPhysics.LinearDamping;body.angularDamping=.12f;body.maxAngularVelocity=3.5f;
            if(Sky)SkyScenicCollision.AttachVehicle(transform,body,IsBMW);
            var visual=Instantiate(model,transform);if(IsBMW)visual.SetActive(true);visual.name=IsBMW?"BMW imported model":"Cruiser original model";OrientAndWheels(visual,true);MeasureCamera(visual);var renderers=visual.GetComponentsInChildren<Renderer>();BuildCabinSteering(visual);
            if(IsBMW){DriverCamera=(cabinSteering?cabinSteering.localPosition:new Vector3(.434f,.802f,.366f))+new Vector3(0,.265f,-.33f);HoodCamera=new Vector3(0,.84f,1.33f);}
            foreach(string k in Keys)if(!wheels.Exists(w=>w.key==k))wheels.Add(new Wheel{key=k,at=IsBMW?new Vector3(k.EndsWith("r")?.81855f:-.81855f,.31749f,k.Contains("_f")?1.48634f:-1.30759f):new Vector3(k.EndsWith("r")?-.88f:.88f,.43f,k.Contains("_f")?1.45f:-1.35f),radius=IsBMW?BMWVehiclePack.WheelRadius:.43f});
            float frontZ=0,rearZ=0;int frontCount=0,rearCount=0;
            foreach(var w in wheels){if(w.key.Contains("_f")){frontZ+=w.at.z;frontCount++;}else{rearZ+=w.at.z;rearCount++;}}
            if(frontCount>0&&rearCount>0)wheelbase=Mathf.Clamp(Mathf.Abs(frontZ/frontCount-rearZ/rearCount),1.7f,4.4f);
            if(low){var detail=Instantiate(low,transform);detail.name="Cruiser low detail";OrientAndWheels(detail,false);detailGroup=gameObject.AddComponent<LODGroup>();detailGroup.SetLODs(new[]{new LOD(.035f,renderers),new LOD(.001f,detail.GetComponentsInChildren<Renderer>())});detailGroup.RecalculateBounds();}
            audioMixer=gameObject.AddComponent<DriveAudioMixer>();audioMixer.Init();
            effects=gameObject.AddComponent<AudioSource>();effects.spatialBlend=0;effects.playOnAwake=false;CreateTireSpray();var trackObject=new GameObject("Cruiser tire tracks");tracks=trackObject.AddComponent<TireTrail>();tracks.Init();
            headlights=new Light[2];for(int i=0;i<2;i++){var go=new GameObject("Cruiser headlight");go.transform.SetParent(transform,false);go.transform.localPosition=IsBMW?BMWVehiclePack.Headlight(i):new Vector3(i==0?-.78f:.78f,.88f,2.35f);go.transform.localRotation=Quaternion.Euler(4,0,0);var light=go.AddComponent<Light>();light.type=LightType.Spot;light.range=38;light.spotAngle=52;light.intensity=2.5f;light.color=new Color(1,.92f,.77f);light.shadows=LightShadows.None;light.enabled=false;headlights[i]=light;}
            equipment=VehicleEquipment.Attach(transform,visual.transform,IsBMW);CacheLamps(visual);CachePaint();UpdateLamps();

            Settle(spawn,Sky&&Sky.Forward.sqrMagnitude>.01f?Quaternion.LookRotation(Sky.Forward).eulerAngles.y:0);ApplyTuning();
        }
        public void ApplyTuning(){
            if(Tuning==null)return;MaxSpeed=IsBMW?Mathf.Min(Tuning.MaxSpeed,BMWVehiclePack.SpeedLimit):Tuning.MaxSpeed;if(tintBlock==null)tintBlock=new MaterialPropertyBlock();
            ColorUtility.TryParseHtmlString(CarTuning.Paints[Tuning.Paint],out var paint);ColorUtility.TryParseHtmlString(CarTuning.Rims[Tuning.Rim],out var rim);
            foreach(var renderer in GetComponentsInChildren<Renderer>(true)){var mats=renderer.sharedMaterials;for(int i=0;i<mats.Length;i++){var mat=mats[i];if(!mat||!mat.HasProperty("_BaseColor"))continue;string n=mat.name.ToLowerInvariant();
                bool isPaint=n=="material_32"||n.Contains("smallspecmap__paint")||n.Contains("roof_paint");bool isRim=n.Contains("rimmidle")||n=="material_21"||n=="1245";
                if(!isPaint&&!isRim)continue;renderer.GetPropertyBlock(tintBlock,i);tintBlock.SetColor("_BaseColor",isPaint?paint:rim);renderer.SetPropertyBlock(tintBlock,i);tintBlock.Clear();}}
        }
        void MeasureCamera(GameObject visual){
            // Same steering-wheel-centre method used by the original GLB game.
            Bounds wheelBounds=default,carBounds=default;bool hasWheel=false,hasCar=false;
            foreach(var r in visual.GetComponentsInChildren<Renderer>()){
                if(!hasCar){carBounds=r.bounds;hasCar=true;}else carBounds.Encapsulate(r.bounds);
                if(r.name.IndexOf("steering",StringComparison.OrdinalIgnoreCase)<0)continue;
                if(!hasWheel){wheelBounds=r.bounds;hasWheel=true;}else wheelBounds.Encapsulate(r.bounds);
            }
            if(hasWheel)DriverCamera=transform.InverseTransformPoint(wheelBounds.center)+new Vector3(0,.30f,-.45f);
            if(hasCar){float roof=transform.InverseTransformPoint(carBounds.max).y,front=transform.InverseTransformPoint(carBounds.center+Vector3.forward*carBounds.extents.z).z;HoodCamera=new Vector3(0,roof*.72f,Mathf.Abs(front)*.45f);}
        }
        void BuildCabinSteering(GameObject visual){
            // The original GLB has three independent steering-wheel meshes, with
            // baked origins at the model origin, not the wheel centre.
            var parts=new List<Transform>();Bounds wheelBounds=default;bool first=true;
            foreach(var renderer in visual.GetComponentsInChildren<Renderer>(true)){
                if(renderer.name.IndexOf("steeringwheel",StringComparison.OrdinalIgnoreCase)<0)continue;
                parts.Add(renderer.transform);if(first){wheelBounds=renderer.bounds;first=false;}else wheelBounds.Encapsulate(renderer.bounds);
            }
            if(parts.Count==0)return;
            cabinSteering=new GameObject("Cabin steering pivot").transform;
            cabinSteering.SetParent(transform,false);cabinSteering.localPosition=transform.InverseTransformPoint(IsBMW&&parts.Count==1?parts[0].position:wheelBounds.center);
            foreach(var part in parts)part.SetParent(cabinSteering,true);
        }
        void OrientAndWheels(GameObject visual,bool primary){
            Renderer fr=null,rr=null;foreach(var r in visual.GetComponentsInChildren<Renderer>()){string n=r.name.ToLowerInvariant();if(n.Contains("wheel_fr"))fr=r;if(n.Contains("wheel_rr"))rr=r;}
            if(fr&&rr&&transform.InverseTransformPoint(fr.bounds.center).z<transform.InverseTransformPoint(rr.bounds.center).z)visual.transform.localRotation=Quaternion.Euler(0,180,0);
            foreach(var r in visual.GetComponentsInChildren<Renderer>()){
                string n=r.name.ToLowerInvariant(),key=Array.Find(Keys,k=>n.Contains(k));if(key==null)continue;
                var pivot=new GameObject("Wheel steer "+key).transform;pivot.SetParent(visual.transform,false);pivot.position=r.bounds.center;pivot.rotation=transform.rotation;
                var wheel=wheels.Find(w=>w.key==key);if(wheel==null&&primary){wheel=new Wheel{key=key,at=transform.InverseTransformPoint(pivot.position),radius=Mathf.Clamp(r.bounds.extents.y,.3f,.55f)};wheels.Add(wheel);}if(wheel==null)continue;
                var roll=new GameObject("Wheel roll").transform;roll.SetParent(pivot,false);r.transform.SetParent(roll,true);
                visuals.Add(new VisualWheel{wheel=wheel,steer=pivot,roll=roll,neutralAt=pivot.localPosition,neutral=pivot.localRotation,front=key.Contains("_f")});
            }
        }
        public void SetLowDetail(bool low){int lod=low?1:-1;if(detailGroup&&forcedLOD!=lod){detailGroup.ForceLOD(lod);forcedLOD=lod;}}
        public void ResetAt(Vector3 p,float yaw=0){Settle(p,yaw);Speed=0;steer=0;steeringDemand=0;reverseHold=0;autoReverse=false;Gear=1;foreach(var w in wheels){w.compression=0;w.spin=0;w.supported=false;w.contactNormal=Vector3.up;w.load=0;w.sprayBudget=w.dustBudget=w.dustEnvelope=w.dustCooldown=0;w.dustHeavyLast=false;}if(tireSpray)tireSpray.Clear();if(tracks)tracks.ResetAll();if(Snow)Snow.ResetTracks();if(Sky)for(int i=0;i<4;i++)Sky.ReleaseMudWheel(i);}
        void Settle(Vector3 p,float yaw){
            submergedTime=0;
            body.isKinematic=true;body.useGravity=false;Vector3 n=Normal(p.x,p.z);Vector3 f=Quaternion.Euler(0,yaw,0)*Vector3.forward;
            f=Vector3.ProjectOnPlane(f,n).normalized;if(f.sqrMagnitude<.01f)f=Vector3.forward;
            Quaternion rotation=Quaternion.LookRotation(f,n);float y=0;
            foreach(var w in wheels){Vector3 pt=rotation*w.at;y+=Ground(p.x+pt.x,p.z+pt.z)+w.radius-pt.y;}
            p.y=y/Mathf.Max(1,wheels.Count)+.035f;body.position=p;body.rotation=rotation;
        }
        public void ToggleEngine(){EngineOn=!EngineOn;autoReverse=false;reverseHold=0;if(EngineOn)PlayEffect("r_start",.45f);UpdateLamps();}
        public void Horn(){PlayEffect("horn",.42f);}
        void PlayEffect(string name,float volume){if(!effects||NativeUpdateGate.IsBlocked)return;var clip=Resources.Load<AudioClip>("Audio/"+name);if(clip)effects.PlayOneShot(clip,volume);}
        void CreateTireSpray(){
            var mat=Resources.Load<Material>("Materials/WeatherParticle");if(!mat)return;
            var go=new GameObject("Cruiser tire dust and powder");go.transform.SetParent(transform,false);
            tireSpray=go.AddComponent<ParticleSystem>();tireSpray.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var m=tireSpray.main;m.loop=true;m.playOnAwake=false;m.maxParticles=150;m.startLifetime=.8f;m.startSpeed=0;m.startSize=.24f;m.simulationSpace=ParticleSystemSimulationSpace.World;m.gravityModifier=-.11f;
            var e=tireSpray.emission;e.enabled=false;var sh=tireSpray.shape;sh.enabled=false;
            var color=tireSpray.colorOverLifetime;color.enabled=true;var gradient=new Gradient();
            gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},new[]{new GradientAlphaKey(.8f,0),new GradientAlphaKey(.55f,.35f),new GradientAlphaKey(0,1)});
            color.color=new ParticleSystem.MinMaxGradient(gradient);
            var size=tireSpray.sizeOverLifetime;size.enabled=true;size.size=new ParticleSystem.MinMaxCurve(1,AnimationCurve.Linear(0,.6f,1,1.5f));
            var renderer=go.GetComponent<ParticleSystemRenderer>();renderer.sharedMaterial=mat;renderer.renderMode=ParticleSystemRenderMode.Billboard;renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            tireSpray.Play();
        }
        void MarkTrail(int wi,Vector3 contact,Vector3 right,IslandTerrainPhysics.Surface surface,float speed,float lateral){
            if(!tracks||!tracks.Available)return;
            if(EffectsQuality<2||InputSuspended||Mathf.Abs(speed)<1.2f||surface==IslandTerrainPhysics.Surface.Water||surface==IslandTerrainPhysics.Surface.Ice||surface==IslandTerrainPhysics.Surface.Mud||(Snow&&Snow.UncompressedDepth(contact.x,contact.z)>.055f)){tracks.ResetWheel(wi);return;}
            bool loose=surface==IslandTerrainPhysics.Surface.Sand||surface==IslandTerrainPhysics.Surface.Snow||surface==IslandTerrainPhysics.Surface.Gravel||surface==IslandTerrainPhysics.Surface.Grass;
            if(!loose&&Mathf.Abs(lateral)<1.5f&&Brake<.65f){tracks.ResetWheel(wi);return;}
            contact.y=Ground(contact.x,contact.z)+.035f;
            Color c=surface==IslandTerrainPhysics.Surface.Snow?new Color(.48f,.57f,.63f,.32f):surface==IslandTerrainPhysics.Surface.Sand?new Color(.39f,.31f,.22f,.31f):new Color(.12f,.105f,.078f,Mathf.Clamp(.15f+Mathf.Abs(lateral)*.035f+Brake*.1f,.15f,.42f));
            tracks.Mark(wi,contact,right,c);
        }
        float SprayRand(){unchecked{sprayRandom=1664525u*sprayRandom+1013904223u;return (sprayRandom>>8)/16777216f;}}
        // One shared world-space billboard system, hard-limited to 150
        // particles by Unity. Practical budgets are lower for each tier.
        bool SprayRoom()=>tireSpray&&tireSpray.particleCount<(EffectsQuality>=2?132:80);
        void EmitDryDust(Wheel w,Vector3 contact,Vector3 forward,Vector3 side,float speed,float lateral,IslandTerrainPhysics.Surface surface,float gas,float torque,float slip,float dry,float dt){
            bool rear=w.key.Contains("_r"),high=EffectsQuality>=2;
            float absSpeed=Mathf.Abs(speed),density=surface==IslandTerrainPhysics.Surface.Sand?1f:surface==IslandTerrainPhysics.Surface.Gravel?.82f:surface==IslandTerrainPhysics.Surface.Grass?.28f:.12f;
            density*=dry;
            // Use the existing drive force relative to tyre grip and the
            // unsatisfied traction demand; these are visual inputs only.
            float spin=Mathf.Clamp01(slip),driveLoad=Mathf.Clamp01(torque);
            bool driving=gas>.12f&&driveLoad>.06f;
            float moving=Mathf.Clamp01(absSpeed/11f),scrub=Mathf.Clamp01(Mathf.Abs(lateral)/3.2f);
            float push=driving?gas*Mathf.Clamp01(driveLoad*.85f+spin*.9f):0;
            bool hard=rear&&gas>.72f&&(driveLoad>.20f||spin>.08f)&&absSpeed<7f&&density>.20f;
            if(hard&&!w.dustHeavyLast&&w.dustCooldown<=0){
                w.dustCooldown=.85f;w.dustEnvelope=1f;
                // A handful of broad overlapping soft puffs replaces a
                // particle storm: the launch can grow to 3–4m behind the SUV.
                int burst=high?3:2;for(int i=0;i<burst&&SprayRoom();i++)
                    EmitDustPuff(contact,forward,side,speed,surface,true,true,density,1f);
            }
            w.dustHeavyLast=hard;
            w.dustEnvelope=Mathf.Max(0,w.dustEnvelope-dt*1.25f);
            float strength=Mathf.Clamp01(moving*.43f+scrub*.30f+push*.75f+w.dustEnvelope*.50f);
            if(strength<.045f){w.dustBudget=0;return;}
            float maxRate=rear?(high?23f:14f):(high?6f:4f);
            w.dustBudget=Mathf.Min(2f,w.dustBudget+density*strength*maxRate*dt);
            int count=Mathf.Min(2,(int)w.dustBudget);w.dustBudget-=count;
            for(int i=0;i<count&&SprayRoom();i++)
                EmitDustPuff(contact,forward,side,speed,surface,rear,hard||w.dustEnvelope>.15f,density,strength);
        }
        void EmitDustPuff(Vector3 contact,Vector3 forward,Vector3 side,float speed,IslandTerrainPhysics.Surface surface,bool rear,bool launch,float density,float intensity){
            float jitter=SprayRand()-.5f,variation=SprayRand(),travelSign=Mathf.Abs(speed)>.22f?Mathf.Sign(speed):Gear<0?-1f:1f;
            Color color=surface==IslandTerrainPhysics.Surface.Sand?new Color(.74f,.61f,.43f):surface==IslandTerrainPhysics.Surface.Gravel?new Color(.59f,.49f,.37f):surface==IslandTerrainPhysics.Surface.Grass?new Color(.53f,.47f,.35f):new Color(.59f,.55f,.49f);
            float tone=Mathf.Lerp(.87f,1.07f,variation);color.r*=tone;color.g*=tone;color.b*=tone;
            color.a=(rear&&launch?.31f:rear?.23f:.14f)*Mathf.Lerp(.48f,1f,intensity)*Mathf.Lerp(.4f,1f,density);
            // The existing size-over-life curve expands the large rear puff to
            // about 3m; low upward drift raises the full cloud near 3–4m.
            float startSize=rear&&launch?Mathf.Lerp(1.55f,2.15f,variation):Mathf.Lerp(.38f,rear?1.18f:.76f,intensity)*Mathf.Lerp(.85f,1.12f,variation);
            float life=(rear&&launch?Mathf.Lerp(1.05f,1.35f,variation):Mathf.Lerp(.52f,.96f,variation))*(EffectsQuality>=2?1f:.88f);
            var emit=new ParticleSystem.EmitParams{
                position=contact+Vector3.up*(rear&&launch?.16f:.08f)-forward*travelSign*(.14f+variation*.18f)+side*jitter*.42f,
                velocity=-forward*travelSign*(.85f+intensity*1.15f+variation*.6f)+Vector3.up*(.36f+intensity*.66f+variation*.24f)+side*jitter*(rear?1.2f:.6f),
                startColor=color,startLifetime=life,startSize=startSize,rotation=SprayRand()*360f
            };
            tireSpray.Emit(emit,1);
        }
        void EmitSurface(Wheel w,Vector3 contact,Vector3 forward,Vector3 side,float speed,float lateral,IslandTerrainPhysics.Surface surface,float gas,float torque,float slip,float fordDepth,float dt){
            w.dustCooldown=Mathf.Max(0,w.dustCooldown-dt);
            bool muddy=surface==IslandTerrainPhysics.Surface.Mud;
            bool powder=surface==IslandTerrainPhysics.Surface.Snow;
            // A real ford/contact depth overrides the underlying gravel.
            // Body wetness is also used to fade out dry dust in rain.
            bool wet=surface==IslandTerrainPhysics.Surface.Water||fordDepth>.015f||BodyWetness>.63f;
            float dry=1f-Mathf.InverseLerp(.35f,.63f,BodyWetness);
            bool looseDry=surface==IslandTerrainPhysics.Surface.Gravel||surface==IslandTerrainPhysics.Surface.Sand||surface==IslandTerrainPhysics.Surface.Grass||surface==IslandTerrainPhysics.Surface.Rock;
            if(!tireSpray||EffectsQuality==0||InputSuspended){w.dustBudget=w.dustEnvelope=0;w.dustHeavyLast=false;return;}
            if(looseDry&&!wet&&dry>.02f){
                w.sprayBudget=0;EmitDryDust(w,contact,forward,side,speed,lateral,surface,gas,torque,slip,dry,dt);return;
            }
            // Preserve the existing mud/snow/water sprays instead of
            // recoloring dry dust or adding another emitter.
            w.dustBudget=w.dustEnvelope=0;w.dustHeavyLast=false;
            if(Mathf.Abs(speed)<1&&(!muddy||gas<.40f))return;
            float rate=muddy?1.4f:powder?1f:wet?.5f:0;
            if(rate<=0)return;
            float intensity=Mathf.Clamp01(Mathf.Abs(speed)/14+Mathf.Abs(lateral)*.16f+gas*.18f);
            w.sprayBudget=Mathf.Min(2f,w.sprayBudget+rate*intensity*(EffectsQuality==2?10f:7f)*dt);
            if(w.sprayBudget<1)return;w.sprayBudget-=1;if(!SprayRoom())return;
            Color c=muddy?new Color(.30f,.18f,.09f,.77f):powder?new Color(.90f,.94f,.97f,.43f):new Color(.52f,.65f,.70f,.34f);
            float jitter=(SprayRand()-.5f);
            var emit=new ParticleSystem.EmitParams{
                position=contact+Vector3.up*.07f+side*jitter*.16f,
                velocity=-forward*(Mathf.Abs(speed)>.1f?Mathf.Sign(speed):Gear<0?-1:1)*(1.1f+intensity*2.0f)+Vector3.up*(.35f+SprayRand()*.4f)+side*jitter*.9f,
                startColor=c,startLifetime=muddy?.28f+SprayRand()*.25f:.4f+SprayRand()*.48f,startSize=muddy?.045f+intensity*.09f:(powder?.15f:.20f)+intensity*.22f
            };
            tireSpray.Emit(emit,1);
        }
        void CacheLamps(GameObject primary){
            lampBlock=new MaterialPropertyBlock();
            foreach(var r in GetComponentsInChildren<Renderer>(true)){
                string rn=r.name.ToLowerInvariant();if(IsBMW&&rn.Contains("headlightglass"))continue;
                int kind=IsBMW&&rn.Contains("midbrakelight")?4:rn.Contains("headlight")?1:rn.Contains("taillight_lightback")?3:rn.Contains("taillight_left2")||rn.Contains("taillight_right2")?4:rn.Contains("taillight")?2:0;
                var mf=r.GetComponent<MeshFilter>();
                bool highSplit=!IsBMW&&mf&&mf.sharedMesh&&mf.sharedMesh.name.EndsWith("_HighBrakeSplit",StringComparison.Ordinal);
                if(kind==0&&!highSplit)continue;
                var materials=r.sharedMaterials;for(int i=0;i<materials.Length;i++){
                    int slotKind=highSplit&&i==mf.sharedMesh.subMeshCount-1?4:kind;
                    var m=materials[i];if(slotKind==0||!m||!m.HasProperty(Emission))continue;
                    m.EnableKeyword("_EMISSION");lamps.Add(new LampSurface{Renderer=r,Slot=i,Kind=slotKind});
                }
            }
            // The inexpensive unlit lens shares the original bulb geometry
            // and exact transform. Use render-depth bias rather than moving a
            // lamp into the air; running, reverse and brake still differ.
            var lensMaterial=Resources.Load<Material>("Materials/RearLampLens");
            if(lensMaterial&&primary){
                foreach(var r in primary.GetComponentsInChildren<MeshRenderer>(true)){
                    string name=r.name.ToLowerInvariant();int kind=name.Contains("taillight_lightback")?3:name.Contains("taillight_rear")?2:name.Contains("taillight_left2")||name.Contains("taillight_right2")?4:0;
                    var mf=r.GetComponent<MeshFilter>();if(kind==0||!mf||!mf.sharedMesh)continue;
                    var lens=new GameObject("Rear lens overlay");lens.transform.SetParent(r.transform,false);
                    lens.transform.localPosition=Vector3.zero;
                    lens.AddComponent<MeshFilter>().sharedMesh=mf.sharedMesh;var lr=lens.AddComponent<MeshRenderer>();lr.sharedMaterial=lensMaterial;
                    lr.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;lr.receiveShadows=false;lr.enabled=false;
                    rearLens.Add(new LampSurface{Renderer=lr,Slot=0,Kind=kind});
                }
            }
            Debug.Log("Original Cruiser lamp slots: "+lamps.Count+", rear lenses: "+rearLens.Count);
        }
        void CachePaint(){
            foreach(var r in GetComponentsInChildren<Renderer>(true)){
                var materials=r.sharedMaterials;for(int i=0;i<materials.Length;i++){
                    var mat=materials[i];if(!mat||!mat.HasProperty("_Smoothness"))continue;
                    string n=mat.name.ToLowerInvariant();bool paint=n=="material_32"||n.Contains("smallspecmap__paint")||n.Contains("roof_paint")||IsBMW&&(n.StartsWith("bmw_m3_gtr_e46")||n=="bodyblack");
                    if(paint)paintedSurfaces.Add(new LampSurface{Renderer=r,Slot=i});
                }
            }
        }
        void UpdatePaintWetness(){
            int step=Mathf.RoundToInt(Mathf.Clamp01(BodyWetness)*10);
            if(step==wetnessStep||tintBlock==null)return;wetnessStep=step;
            foreach(var p in paintedSurfaces){if(!p.Renderer)continue;p.Renderer.GetPropertyBlock(tintBlock,p.Slot);
                // A wet body becomes modestly glossier, not a warped mirror.
                tintBlock.SetFloat("_Smoothness",IsBMW?Mathf.Lerp(.44f,.58f,step/10f):Mathf.Lerp(.39f,.54f,step/10f));
                tintBlock.SetFloat("_BumpScale",0);tintBlock.SetFloat("_Parallax",0);tintBlock.SetFloat("_DetailNormalMapScale",0);
                p.Renderer.SetPropertyBlock(tintBlock,p.Slot);tintBlock.Clear();}
        }
        public void ToggleLights(){LightsOn=!LightsOn;UpdateLamps();}
        void UpdateLamps(){
            // Rear visibility is independent of the headlight switch and weather.
            // Auto-reverse swaps the two pedal inputs in FixedUpdate; display the
            // applied brake, not the pedal that has become reverse acceleration.
            bool running=EngineOn;
            float brakeInput=Gear==-1&&autoReverse?Throttle:Brake;
            bool braking=running&&brakeInput>.12f&&Gear!=2&&!InputSuspended;
            bool reverse=running&&Gear==-1;
            int next=(LightsOn?1:0)|(braking?2:0)|(reverse?4:0)|(running?8:0);
            if(lampState!=next){
                lampState=next;if(headlights!=null)foreach(var l in headlights)if(l)l.enabled=LightsOn;
                foreach(var lamp in lamps){
                    if(!lamp.Renderer)continue;
                    Color c=Color.black;
                    if(lamp.Kind==1&&LightsOn)c=new Color(2.7f,2.35f,1.7f);
                    else if(lamp.Kind==2)c=braking?new Color(3.1f,.055f,.025f):running?new Color(.84f,.035f,.018f):Color.black;
                    else if(lamp.Kind==3)c=reverse?new Color(2.25f,2.12f,1.9f):Color.black;else if(lamp.Kind==4)c=braking?new Color(3.1f,.055f,.025f):Color.black;
                    lamp.Renderer.GetPropertyBlock(lampBlock,lamp.Slot);lampBlock.SetColor(Emission,c);lamp.Renderer.SetPropertyBlock(lampBlock,lamp.Slot);lampBlock.Clear();
                }
                foreach(var lens in rearLens){
                    if(!lens.Renderer)continue;bool active=lens.Kind==3?reverse:lens.Kind==4?braking:running;
                    lens.Renderer.enabled=active;if(!active)continue;
                    Color c=lens.Kind==3?new Color(.97f,.92f,.77f):braking?new Color(1,.055f,.025f):new Color(.34f,.012f,.006f);
                    lens.Renderer.GetPropertyBlock(lampBlock);lampBlock.SetColor("_Color",c);lens.Renderer.SetPropertyBlock(lampBlock);lampBlock.Clear();
                }
            }
            // Terrain and road use a lightweight custom URP shader (not the
            // additional-light Lit pass). Send the physical beams explicitly.
            if(headlights!=null&&headlights.Length==2&&headlights[0]&&headlights[1]){
                Vector3 l=headlights[0].transform.position,r=headlights[1].transform.position,d=headlights[0].transform.forward;
                Shader.SetGlobalVector(BeamLeft,new Vector4(l.x,l.y,l.z,LightsOn?1:0));
                Shader.SetGlobalVector(BeamRight,new Vector4(r.x,r.y,r.z,0));
                Shader.SetGlobalVector(BeamDir,new Vector4(d.x,d.y,d.z,0));
            }
        }
        void LateUpdate(){UpdateLamps();if(equipment)equipment.SetLights(LightsOn);UpdatePaintWetness();}
        void OnDestroy(){Shader.SetGlobalVector(BeamLeft,Vector4.zero);if(tracks)Destroy(tracks.gameObject);}
        float WheelSteer(Wheel w){float angle=steeringDemand;if(Mathf.Abs(angle)<.001f)return angle;float wb=wheelbase;float radius=wb/Mathf.Tan(Mathf.Abs(angle));float actual=Mathf.Atan(wb/Mathf.Max(1.2f,radius-Mathf.Sign(angle)*w.at.x))*Mathf.Sign(angle);return Mathf.Clamp(actual,-.71f,.71f);}
        void Update(){bool blocked=NativeUpdateGate.IsBlocked;if(effects)effects.mute=blocked;if(audioMixer&&(!Ready||blocked))audioMixer.Tick(780,0,0,EngineOn,CabinAudio,IslandTerrainPhysics.Surface.Grass,false,blocked,Time.unscaledDeltaTime);}
        public void RescueSky(bool resetStage=true){if(!Sky)return;if(resetStage)Sky.ResetStage(Sky.CurrentStage);Vector3 d=Sky.Forward;ResetAt(Sky.Spawn,d.sqrMagnitude>.01f?Quaternion.LookRotation(d).eulerAngles.y:0);}
        void FixedUpdate(){
            if((Map==null&&!Sky)||body==null)return;float dt=Time.fixedDeltaTime;Vector3 p=body.position;
            if(!Sky&&!Map.Contains(p.x,p.z)){ResetAt(new Vector3(0,Ground(0,-1900)+.18f,-1900));return;}
            Ready=Sky||Stream.ReadyAt(p);
            if(!Ready){if(!body.isKinematic){body.isKinematic=true;body.useGravity=false;}Speed=0;return;}
            if(body.isKinematic){body.isKinematic=false;body.useGravity=true;body.linearVelocity=Vector3.zero;body.angularVelocity=Vector3.zero;}
            float safeH=Ground(p.x,p.z);
            if(Sky){if(!float.IsFinite(p.x)||!float.IsFinite(p.y)||!float.IsFinite(p.z)||(safeH>-999f&&p.y<safeH-3f)||p.y<Mathf.Max(78f,Sky.Spawn.y-75f)){RescueSky();return;}}
            else if(!Map.Contains(p.x,p.z)||p.y<safeH-3||!float.IsFinite(p.y)||safeH<-.7f){ResetAt(new Vector3(0,Ground(0,-1900)+.18f,-1900));return;}
            Quaternion rot=body.rotation;Vector3 up=rot*Vector3.up,forward=rot*Vector3.forward,right=rot*Vector3.right;
            if(!Sky)body.linearVelocity=Stream.ClipObstacleMotion(p,forward,body.linearVelocity,dt);
            Speed=Vector3.Dot(body.linearVelocity,forward);
            if(Sky&&Sky.TryWater(p.x,p.z,out float deepLevel,out float deepWater)&&deepWater>(IsBMW?.68f:equipment&&equipment.Config.Has(6)?1.38f:1.0f)&&deepLevel>p.y+(IsBMW?.37f:equipment&&equipment.Config.Has(6)?.93f:.55f)){submergedTime+=dt;if(submergedTime>.85f){RescueSky();return;}}else submergedTime=0;
            float gas=EngineOn?Mathf.Clamp01(Throttle):0,brake=Mathf.Clamp01(Brake);
            // Same easy automatic reverse convention as the old game. The gear button still selects explicitly.
            if(!InputSuspended&&gas>.3f&&(Gear==0||Gear==2)){Gear=1;autoReverse=false;}
            if(EngineOn&&!InputSuspended&&Gear==1&&brake>.3f&&gas<.1f&&Mathf.Abs(Speed)<.35f){reverseHold+=dt;if(reverseHold>.45f){Gear=-1;autoReverse=true;reverseHold=0;}}else reverseHold=0;
            if(EngineOn&&!InputSuspended&&Gear==-1&&autoReverse){if(gas>.3f&&Speed>-.6f){Gear=1;autoReverse=false;}else{float g=gas;gas=brake;brake=g;}}
            // Input gesture and 390° steering wheel are unchanged. Only map
            // the driver's request to the physically possible wheel angle.
            steer=Mathf.Lerp(steer,Mathf.Clamp(Steering,-1,1),1-Mathf.Exp(-dt*(WheelInput?17f:10f)));
            float speed=Vector3.ProjectOnPlane(body.linearVelocity,Vector3.up).magnitude;
            var steeringSurface=SurfaceAt(p.x,p.z);
            float steeringGrip=IslandTerrainPhysics.Grip(steeringSurface)*WeatherGrip*(Tuning!=null?Tuning.Grip:1);
            if(Sky&&Sky.TryWater(p.x,p.z,out _,out float steeringDepth))steeringGrip*=Mathf.Lerp(1,.72f,Mathf.Clamp01(steeringDepth/.3f));
            steeringDemand=steer*IslandTerrainPhysics.SteeringLimit(wheelbase,speed,steeringGrip);
            float count=Mathf.Max(1,wheels.Count),staticLoad=body.mass*9.81f/count;
            float travel=Tuning!=null?Tuning.Travel:.27f;if(IsBMW)travel=Mathf.Min(.20f,travel*.58f);
            float spring=22f*.93f*body.mass*(Tuning!=null?Tuning.SpringFactor:1)*(IsBMW?1.25f:1),preload=staticLoad/spring,damper=2*Mathf.Sqrt(spring*body.mass/count)*(IsBMW?.78f:.72f);
            float drive=IslandTerrainPhysics.DriveAcceleration(Speed,gas,forward.y,Gear)*(Tuning!=null?Tuning.Engine:1)*(IsBMW?1.13f:1);
            if(gas<.05f&&brake<.05f){if(Gear==1&&Speed>1.5f)drive-=1.4f*Mathf.Clamp(Speed/12,.3f,1);else if(Gear==-1&&Speed< -1.5f)drive+=1.4f*Mathf.Clamp(-Speed/12,.3f,1);}
            if(Gear==1&&Speed>MaxSpeed-2f&&gas>.05f)drive=Mathf.Lerp(drive,0,Mathf.InverseLerp(MaxSpeed-2f,MaxSpeed+1f,Speed));
            if(Speed>MaxSpeed&&Gear==1)drive-=Mathf.Min(2.2f,(Speed-MaxSpeed)*.48f);
            GroundedWheels=0;var centerSurface=SurfaceAt(p.x,p.z);if(Snow&&Snow.UncompressedDepth(p.x,p.z)>.055f)centerSurface=IslandTerrainPhysics.Surface.Snow;SurfaceName=centerSurface.ToString();
            for(int wi=0;wi<wheels.Count;wi++){var w=wheels[wi];w.supported=false;w.load=0;
                Vector3 wc=p+rot*w.at;float ground=Ground(wc.x,wc.z);
                if(Sky&&wc.y<ground-1.5f){if(tracks)tracks.ResetWheel(wi);Sky.ReleaseMudWheel(wi);continue;}
                float compression=ground+w.radius-wc.y+preload;w.compression=Mathf.Lerp(w.compression,Mathf.Clamp(compression-preload,-travel,travel),Mathf.Min(1,dt*15));
                if(compression<=0||up.y<.3f){if(tracks)tracks.ResetWheel(wi);if(Snow)Snow.ReleaseWheel(wi);if(Sky)Sky.ReleaseMudWheel(wi);continue;}
                // Exact central ground contact prevents bridging a cliff edge.
                // Blend only its local tangent plane, not its physical height.
                Vector3 measured=Normal(wc.x,wc.z);
                if(measured.y<.18f){if(Sky)Sky.ReleaseMudWheel(wi);continue;}
                w.contactNormal=Vector3.Slerp(w.contactNormal,measured,1-Mathf.Exp(-dt*26f)).normalized;
                Vector3 normal=w.contactNormal;Vector3 contact=new(wc.x,ground,wc.z);
                Vector3 velocity=body.GetPointVelocity(contact);float vn=Vector3.Dot(velocity,normal);
                float maxCompression=preload+travel;
                float over=Mathf.Max(0,compression-maxCompression);
                // Progressive bump stop and critically damped travel, capped
                // to avoid a hard launch off tiny terrain discontinuities.
                float load=Mathf.Clamp(spring*Mathf.Min(compression,maxCompression)-damper*vn+spring*(2.2f*over+7f*over*over),0,staticLoad*3.1f);
                if(load<staticLoad*.025f){if(tracks)tracks.ResetWheel(wi);if(Sky)Sky.ReleaseMudWheel(wi);continue;}
                w.supported=true;w.load=load;w.contact=contact;GroundedWheels++;
                body.AddForceAtPosition(normal*load,contact,ForceMode.Force);
                float angle=w.key.Contains("_f")?WheelSteer(w)*Mathf.Rad2Deg:0;Vector3 fw=Quaternion.AngleAxis(angle,up)*forward;fw=Vector3.ProjectOnPlane(fw,normal).normalized;Vector3 rt=Vector3.Cross(normal,fw).normalized;
                float fwd=Vector3.Dot(velocity,fw),side=Vector3.Dot(velocity,rt);var surface=SurfaceAt(wc.x,wc.z);float snowDepth=Snow?Snow.UncompressedDepth(wc.x,wc.z):0;if(snowDepth>.055f){surface=IslandTerrainPhysics.Surface.Snow;Snow.Press(wi,wc.x,wc.z);SurfaceName="Snow";}else if(Snow)Snow.ReleaseWheel(wi);float loose=IslandTerrainPhysics.Loose(surface);
                float mudDepth=0,stoneMix=0;
                if(Sky){
                    if(Sky.TryMud(wc.x,wc.z,out mudDepth,out _,out stoneMix)&&mudDepth>.035f){
                        surface=IslandTerrainPhysics.Surface.Mud;SurfaceName="Mud";
                        Sky.PressMud(wi,wc.x,wc.z,load/staticLoad,dt,w.at.x>=0?1:2);
                    }else Sky.ReleaseMudWheel(wi);
                }
                float pressure=Tuning!=null?Tuning.Pressure:1;
                float fordDepth=0;
                if(Sky&&Sky.TryWater(wc.x,wc.z,out float waterY,out float waterDepth)&&waterY>wc.y+w.compression-w.radius-.055f){fordDepth=Mathf.Min(.65f,waterDepth);if(fordDepth>.035f)SurfaceName="Water";}
                float wheelDrive=IsBMW?(w.key.Contains("_r")?drive/2f:0):drive/count;
                // Forces in newtons. Rolling resistance is proportional to
                // the actual normal load, not vehicle speed times full mass.
                float crr=IslandTerrainPhysics.RollingResistance(surface)*(1+(1-pressure)*.5f);
                float rolling=crr*load*fwd/Mathf.Sqrt(.28f+fwd*fwd);
                float fx=body.mass*wheelDrive-rolling;
                if(mudDepth>.035f){
                    // Cohesive depth resists the rotating tire, even at walking
                    // speeds; small rocks produce actual suspension bumps.
                    float drag=Mathf.Min(.16f,mudDepth*(.18f+.037f*Mathf.Abs(fwd)));
                    fx-=load*drag*fwd/Mathf.Sqrt(.19f+fwd*fwd);
                }
                if(snowDepth>.055f)fx-=Mathf.Sign(fwd)*Mathf.Min(load*.23f,Mathf.Abs(fwd)*snowDepth*body.mass*.22f/count);
                if(fordDepth>.015f){
                    // Shallow water resistance depends on actual immersion and
                    // relative velocity; hold realistic traction when crossing.
                    fx-=Mathf.Sign(fwd)*Mathf.Min(load*.40f,body.mass/count*fordDepth*(.24f*Mathf.Abs(fwd)+.040f*fwd*fwd));
                }
                float brakeInput=Mathf.Max(brake,Gear==2?1:0);
                if(brakeInput>.01f){
                    float braking=body.mass*(Tuning!=null?Tuning.Brake:9.6f)/count*brakeInput;
                    fx-=Mathf.Sign(fwd)*Mathf.Min(braking,Mathf.Abs(fwd)*body.mass/(count*Mathf.Max(.02f,dt)));
                    if(Mathf.Abs(fwd)<.45f)fx+=Vector3.Dot(Vector3.up,fw)*body.mass*9.81f/count*brakeInput;
                }
                float contactGrip=Mathf.Lerp(IslandTerrainPhysics.Grip(surface),.83f,stoneMix);
                float gripBudget=load*contactGrip*Mathf.Lerp(1,.72f,Mathf.Clamp01(fordDepth/.35f))*Mathf.Clamp(WeatherGrip,.28f,1.15f)*(Tuning!=null?Tuning.Grip:1f)*(loose>0?1+(1-pressure)*.13f:1-(1-pressure)*.08f);
                float stiffness=surface==IslandTerrainPhysics.Surface.Ice?3.2f:surface==IslandTerrainPhysics.Surface.Snow?4.2f:surface==IslandTerrainPhysics.Surface.Mud?4.4f:loose>.3f?5.0f:6.8f;
                float fy=IslandTerrainPhysics.TireLateral(fwd,side,gripBudget,stiffness*(w.key.Contains("_f")?.92f:1.23f));
                // Wheel torque shares the combined-slip traction budget with
                // lateral direction changes. No fake body rotation or yaw boost.
                if(brakeInput<.08f&&Mathf.Abs(steeringDemand)>.015f&&w.key.Contains("_f")){
                    float lateralReserve=Mathf.Min(Mathf.Abs(fy),gripBudget*.93f);
                    float remaining=Mathf.Sqrt(Mathf.Max(0,gripBudget*gripBudget-lateralReserve*lateralReserve));
                    fx=Mathf.Clamp(fx,-remaining,remaining);
                }
                var f=IslandTerrainPhysics.FrictionCircle(fx,fy,gripBudget);
                body.AddForceAtPosition(f.x*fw+f.y*rt,contact,ForceMode.Force);
                float treadSpeed=fwd;
                if(surface==IslandTerrainPhysics.Surface.Mud&&gas>.15f&&Mathf.Abs(wheelDrive)>.05f){
                    float slip=Mathf.Clamp01((Mathf.Abs(body.mass*wheelDrive)-Mathf.Abs(f.x))/Mathf.Max(1,gripBudget));
                    treadSpeed+=Mathf.Sign(wheelDrive)*gas*(.36f+slip*2.7f)*Mathf.Clamp01(mudDepth/.24f);
                }
                w.spin=(w.spin+treadSpeed*dt/Mathf.Max(.3f,w.radius)*Mathf.Rad2Deg)%360;
                float driveDemand=Mathf.Abs(body.mass*wheelDrive)/Mathf.Max(1,gripBudget);
                float driveSlip=Mathf.Clamp01((Mathf.Abs(body.mass*wheelDrive)-Mathf.Abs(f.x))/Mathf.Max(1,gripBudget));
                EmitSurface(w,contact,fw,rt,fwd,side,surface,gas,driveDemand,driveSlip,fordDepth,dt);MarkTrail(wi,contact,rt,surface,fwd,side);
            }
            foreach(var w in wheels)if(!w.supported){w.dustBudget=w.dustEnvelope=0;w.dustHeavyLast=false;w.dustCooldown=Mathf.Max(0,w.dustCooldown-dt);w.sprayBudget=0;}
            // Sample body corners to prevent nose/roof tunnelling without building a vast collider world.
            foreach(Vector3 q in (IsBMW?BmwHull:Hull)){
                Vector3 h=p+rot*q;float dep=Ground(h.x,h.z)-h.y;if(dep<=0||(Sky&&dep>2f))continue;
                Vector3 normal=Normal(h.x,h.z),vel=body.GetPointVelocity(h);float v=Vector3.Dot(vel,normal);float f=Mathf.Clamp(body.mass*(70*Mathf.Min(.2f,dep)-9*v),0,body.mass*5);
                body.AddForceAtPosition(normal*f-Vector3.ProjectOnPlane(vel,normal)*body.mass*.6f,h,ForceMode.Force);
            }
            Vector3 planar=Vector3.ProjectOnPlane(body.linearVelocity,Vector3.up);body.AddForce(-planar*body.mass*IslandTerrainPhysics.AirDrag*planar.magnitude,ForceMode.Force);
            if(!Sky)body.AddForce(Stream.ObstacleForce(p,forward,body.linearVelocity,body.mass),ForceMode.Force);
            // Paired axle anti-roll bars: equal and opposite suspension
            // forces, only if both actual tires have ground contact. No anti-
            // roll assistance in the air, no direct steering/yaw torque.
            for(int axle=0;axle<2;axle++){
                Wheel left=null,rightWheel=null;
                foreach(var w in wheels)if(w.key.Contains(axle==0?"_f":"_r")){
                    if(w.at.x<0)left=w;else rightWheel=w;
                }
                if(left==null||rightWheel==null||!left.supported||!rightWheel.supported)continue;
                float bar=Mathf.Clamp((left.compression-rightWheel.compression)*spring*.18f,-staticLoad*.24f,staticLoad*.24f);
                body.AddForceAtPosition(left.contactNormal*bar,left.contact,ForceMode.Force);
                body.AddForceAtPosition(-rightWheel.contactNormal*bar,rightWheel.contact,ForceMode.Force);
            }
            if(GroundedWheels>0){
                // Mild roll/pitch damping assists suspension without fighting
                // the vehicle's natural yaw response.
                Vector3 spin=body.angularVelocity;body.AddTorque(-right*Vector3.Dot(spin,right)*body.inertiaTensor.x*.34f-forward*Vector3.Dot(spin,forward)*body.inertiaTensor.z*.42f,ForceMode.Force);
            }
            if(cabinSteering)cabinSteering.localRotation=Quaternion.AngleAxis(-steer*390f,(IsBMW?new Vector3(0,-.12735f,.99186f):new Vector3(0,-.408f,.913f)).normalized);
            foreach(var w in visuals){w.steer.localPosition=w.neutralAt+Vector3.up*w.wheel.compression;if(w.front)w.steer.localRotation=w.neutral*Quaternion.Euler(0,WheelSteer(w.wheel)*Mathf.Rad2Deg,0);w.roll.localRotation=Quaternion.Euler(w.wheel.spin,0,0);}
            UpdateEngineAudio(gas,dt,centerSurface);
        }
        void UpdateEngineAudio(float gas,float dt,IslandTerrainPhysics.Surface surface){
            // Audio/tachometer model only: leave the proven wheel-force physics
            // unchanged. Use vehicle speed, wheel radius and transmission ratios.
            float kph=Mathf.Abs(Speed)*3.6f;
            if(Gear==1){
                float up=DriveRatio==1?20:DriveRatio==2?42:DriveRatio==3?68:DriveRatio==4?100:999;
                float down=DriveRatio==2?17:DriveRatio==3?39:DriveRatio==4?64:DriveRatio==5?96:-1;
                if(kph>up&&Time.time>=shiftAt){DriveRatio++;shiftAt=Time.time+.40f;}
                else if(kph<down&&Time.time>=shiftAt){DriveRatio--;shiftAt=Time.time+.40f;}
            }else DriveRatio=1;
            float ratio=DriveRatio==1?2.8f:DriveRatio==2?1.55f:DriveRatio==3?1f:DriveRatio==4?.74f:.56f;
            float wheelRpm=Mathf.Abs(Speed)*60f/(2*Mathf.PI*(IsBMW?BMWVehiclePack.WheelRadius:.43f));
            float target=Gear==0||Gear==2?780+gas*3100:Mathf.Clamp(wheelRpm*ratio*4.1f+gas*850,780,4700);
            if(!EngineOn)target=0;
            EngineRpm=Mathf.Lerp(EngineRpm,target,1-Mathf.Exp(-dt*(target>EngineRpm?6:8)));
            if(audioMixer)audioMixer.Tick(EngineRpm,Speed,gas,EngineOn,CabinAudio,surface,effects&&effects.isPlaying,NativeUpdateGate.IsBlocked,dt);
        }
    }
}



