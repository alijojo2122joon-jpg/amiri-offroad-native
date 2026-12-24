using System;
using UnityEngine;
namespace AmiriOffroad.Native {
    // Original 20-minute game clock, original palette and cinematography overrides.
    public sealed class IslandEnvironment : MonoBehaviour {
        public enum Weather { Auto, Clear, Rain, Snow, Fog, Sand }
        readonly float[] hours={-1,6.3f,10f,17.6f,19.6f,0f};
        readonly Color nightTop=Hex("#0b1630"),nightMid=Hex("#1a2a48"),nightHor=Hex("#283a55"),dayTop=Hex("#4a8fd0"),dayMid=Hex("#9cc6e4"),dayHor=Hex("#e6e3d2");
        readonly Color rain=Hex("#7d8790"),snow=Hex("#d9dee3"),sand=Hex("#b8875a"),fog=Hex("#c6cbcf"),dusk=Hex("#f4a96e");
        Light sun;Material sky,terrain,road,water;Transform player;Camera viewCamera;ParticleSystem precipitation,widePrecipitation;Material particleMat;
        AudioSource rainAudio,rainRoofAudio,windAudio;public bool Cabin;public float VehicleSpeed;float rainGain,roofGain,windGain;public Weather Current{get;private set;}=Weather.Clear;public float Amount{get;private set;}public float Wet{get;private set;}public float SnowCover{get;private set;}
        public int WeatherChoice {get;set;}public int HourChoice{get;set;}public int Quality{get;set;}=1;
        public float Hour{get;private set;}
        float snowThreshold;float tick;bool blocked;float reflectionAt;Cubemap reflection;Color[] reflectionPixels;Color lastReflectionTop,lastReflectionHorizon;
        static Color Hex(string s){ColorUtility.TryParseHtmlString(s,out var c);return c;}
        static float S(float a,float b,float x){float t=Mathf.Clamp01((x-a)/(b-a));return t*t*(3-2*t);}
        static uint Mulberry(ref uint a){unchecked{a+=0x6D2B79F5;uint t=(a^(a>>15))*(1|a);t=t+((t^(t>>7))*(61|t))^t;return t^(t>>14);}}
        static float Rand(ref uint a)=>Mulberry(ref a)/4294967296f;
        static float Hash(int i,int j){unchecked{uint h=(uint)(i*374761393+j*668265263+1337);h=(h^(h>>13))*1274126177;h^=h>>16;return h/4294967296f;}}
        static float Noise(float x,float z){int i=Mathf.FloorToInt(x),j=Mathf.FloorToInt(z);float u=S(0,1,x-i),v=S(0,1,z-j);return Mathf.Lerp(Mathf.Lerp(Hash(i,j),Hash(i+1,j),u),Mathf.Lerp(Hash(i,j+1),Hash(i+1,j+1),u),v);}
        public void Init(Light l,Material skyMat,Material t,Material r,Material w,Transform view,Camera cam){
            sun=l;sky=skyMat;terrain=t;road=r;water=w;player=view;viewCamera=cam;
            uint seed=901;float[] a=new float[500];for(int i=0;i<a.Length;i++){float angle=Rand(ref seed)*6.283f,rad=Mathf.Sqrt(Rand(ref seed))*2600;a[i]=Noise((40000+Mathf.Cos(angle)*rad)*.0007f,(-20000+Mathf.Sin(angle)*rad)*.0007f);}Array.Sort(a);snowThreshold=a[150];
            rainAudio=Loop("mix_rain");rainRoofAudio=Loop("mix_rainroof");windAudio=Loop("mix_r_windin");
            var template=Resources.Load<Material>("Materials/WeatherParticle");
            if(template)particleMat=new Material(template);
            precipitation=CreateEmitter("Near weather",40,8,800);
            widePrecipitation=CreateEmitter("Wide weather curtain",108,20,900);
            Apply(0);
        }
        ParticleSystem CreateEmitter(string name,float width,float depth,int max){
            var go=new GameObject(name);go.transform.SetParent(transform,false);
            // ParticleSystem emits along local +Z; rotate the entire horizontal
            // emission box so flakes start across a sky plane and fall downward.
            go.transform.rotation=Quaternion.Euler(90,0,0);
            var ps=go.AddComponent<ParticleSystem>();ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var m=ps.main;m.loop=true;m.playOnAwake=false;m.maxParticles=max;m.simulationSpace=ParticleSystemSimulationSpace.World;m.startLifetime=4;m.startSpeed=3;m.startSize=.07f;
            var sh=ps.shape;sh.shapeType=ParticleSystemShapeType.Box;sh.scale=new Vector3(width,width,depth);
            var e=ps.emission;e.rateOverTime=0;
            var pr=go.GetComponent<ParticleSystemRenderer>();if(particleMat)pr.sharedMaterial=particleMat;pr.renderMode=ParticleSystemRenderMode.Billboard;pr.lengthScale=2.4f;pr.velocityScale=.4f;pr.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            ps.Play();return ps;
        }
        void UpdateEmitter(ParticleSystem ps,bool wide,Vector3 cameraPosition,Vector3 flatForward,float ra,float sn,float sa,bool refresh){
            if(!ps)return;float strength=Mathf.Max(ra,Mathf.Max(sn,sa));
            Vector3 center=cameraPosition+flatForward*(wide?38f:7f);
            center.y=cameraPosition.y+(wide?24f:10f);
            ps.transform.position=center;
            var emission=ps.emission;float capacity=wide?(Quality==0?65:125):(Quality==0?100:155);
            emission.rateOverTime=blocked?0:capacity*strength;
            if(!refresh)return;
            var m=ps.main;
            bool snowy=sn>0;
            m.startColor=ra>0?new Color(.70f,.83f,.93f,wide?.28f:.48f):snowy?new Color(.93f,.97f,1,wide?.58f:.86f):new Color(.76f,.58f,.38f,.35f);
            m.startSpeed=ra>0?new ParticleSystem.MinMaxCurve(wide?16f:13f):snowy?new ParticleSystem.MinMaxCurve(wide?3.4f:1.8f,wide?5.4f:3.4f):new ParticleSystem.MinMaxCurve(6f);
            m.startSize=ra>0?new ParticleSystem.MinMaxCurve(wide?.065f:.025f):snowy?new ParticleSystem.MinMaxCurve(wide?.11f:.045f,wide?.23f:.12f):new ParticleSystem.MinMaxCurve(.12f);
            m.startLifetime=ra>0?(wide?2.5f:1.5f):snowy?(wide?6.5f:5f):2;
            var pr=ps.GetComponent<ParticleSystemRenderer>();pr.renderMode=ra>0?ParticleSystemRenderMode.Stretch:ParticleSystemRenderMode.Billboard;
        }
        // Low-resolution sky/ground reflection for the Cruiser paint and glass.
        // No real-time probe rendering or extra scene draw calls on mobile.
        static Vector3 CubeDirection(CubemapFace face,float u,float v){
            return (face switch{
                CubemapFace.PositiveX=>new Vector3(1,v,-u),
                CubemapFace.NegativeX=>new Vector3(-1,v,u),
                CubemapFace.PositiveY=>new Vector3(u,1,-v),
                CubemapFace.NegativeY=>new Vector3(u,-1,v),
                CubemapFace.PositiveZ=>new Vector3(u,v,1),
                _=>new Vector3(-u,v,-1)
            }).normalized;
        }
        void UpdateReflection(Color top,Color mid,Color horizon,float day,float storm){
            RenderSettings.reflectionIntensity=Mathf.Lerp(.32f,.83f,day)*(1-storm*.24f);
            if(Time.unscaledTime<reflectionAt)return;
            reflectionAt=Time.unscaledTime+6;
            if(reflection&&Vector4.Distance((Vector4)top,(Vector4)lastReflectionTop)<.08f&&Vector4.Distance((Vector4)horizon,(Vector4)lastReflectionHorizon)<.08f)return;
            lastReflectionTop=top;lastReflectionHorizon=horizon;
            const int side=32;
            if(!reflection){reflection=new Cubemap(side,TextureFormat.RGBA32,true){name="Amiri sky and island reflection",filterMode=FilterMode.Trilinear,wrapMode=TextureWrapMode.Clamp};reflectionPixels=new Color[side*side];}
            Color ground=Color.Lerp(new Color(.085f,.095f,.11f),new Color(.34f,.39f,.26f),day);
            for(int f=0;f<6;f++){
                var face=(CubemapFace)f;
                for(int y=0;y<side;y++)for(int x=0;x<side;x++){
                    Vector3 d=CubeDirection(face,2*(x+.5f)/side-1,2*(y+.5f)/side-1);
                    Color c=d.y>=0?Color.Lerp(Color.Lerp(horizon,mid,S(0,.45f,d.y)),top,S(.35f,1,d.y)):Color.Lerp(horizon,ground,S(0,.55f,-d.y));
                    c.a=1;reflectionPixels[y*side+x]=c;
                }
                reflection.SetPixels(reflectionPixels,face,0);
            }
            reflection.Apply(true,false);RenderSettings.defaultReflectionMode=UnityEngine.Rendering.DefaultReflectionMode.Custom;
#pragma warning disable 0618
            RenderSettings.customReflection=reflection;
#pragma warning restore 0618
        }
        AudioSource Loop(string id){var a=gameObject.AddComponent<AudioSource>();a.clip=Resources.Load<AudioClip>("Audio/"+id);a.loop=true;a.spatialBlend=0;a.volume=0;if(a.clip)a.Play();return a;}
        Weather AutoWeather(Vector3 p,double clock){
            if(p.y>230)return Weather.Snow;float x=p.x+40000,z=p.z-20000;
            if(Noise(x*.0007f,z*.0007f)>snowThreshold){uint seed=(uint)(7717+Math.Floor(clock/24));float ds=7+Rand(ref seed)*9,ns=19+Rand(ref seed)*9;return Mathf.Repeat(Hour-ds,24)<2||Mathf.Repeat(Hour-ns,24)<2?Weather.Snow:Weather.Clear;}
            if(p.y>70&&Noise(x*.0011f+3.1f,z*.0011f+1.7f)>.6f)return Weather.Sand;return Weather.Rain;
        }
        void Update(){if(!player||!sun)return;float dt=Time.unscaledDeltaTime;blocked=NativeUpdateGate.IsBlocked;Shader.SetGlobalMatrix("_AmiriCarWorldToLocal",player.worldToLocalMatrix);Shader.SetGlobalFloat("_AmiriCabinClip",1);Apply(dt);}
        void Apply(float dt){
            double clock=(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()/1000.0/1200+.371)*24;
            int hour=Mathf.Clamp(HourChoice,0,hours.Length-1);Hour=hour==0?(float)(clock%24):hours[hour];
            Weather target=WeatherChoice==0?AutoWeather(player.position,clock):(Weather)Mathf.Clamp(WeatherChoice,1,5);
            if(Current!=target){Amount=Mathf.MoveTowards(Amount,0,dt*.08f);if(Amount<=0)Current=target;}
            else Amount=Mathf.MoveTowards(Amount,Current==Weather.Clear?0:1,dt*.08f);
            float ra=Current==Weather.Rain?Amount:0,sn=Current==Weather.Snow?Amount:0,sa=Current==Weather.Sand?Amount:0,fg=Current==Weather.Fog?Amount:0;
            Wet=Mathf.Lerp(Wet,ra,1-Mathf.Exp(-dt*.1f));SnowCover=Mathf.Clamp01(SnowCover+(sn>.3f?(1-SnowCover)*dt*.12f*sn:-dt/50));
            float a=(Hour/24-.25f)*Mathf.PI*2,el=Mathf.Sin(a),day=S(-.1f,.18f,el),warm=S(.45f,.05f,el)*S(-.15f,.05f,el),wa=Mathf.Clamp01(ra+sn),vis=Mathf.Max(sa,fg);
            Vector3 dir=new Vector3(Mathf.Cos(a),el,.35f).normalized;if(el<-.06f)dir=-dir;
            sun.transform.rotation=Quaternion.LookRotation(-dir,Vector3.up);sun.color=el>-.06f?Color.Lerp(Hex("#fff3dc"),Hex("#ffae66"),warm):Hex("#9fb4e0");
            sun.intensity=el>-.06f?Mathf.Max(.06f,day*1.05f*(1-wa*.6f)*(1-vis*.65f)): .28f*.55f*(1-wa*.5f);
            RenderSettings.ambientLight=Color.Lerp(Hex("#33406a"),Hex("#cfe3ff"),day)*Mathf.Lerp(.36f,.65f,day);
            Color top=Color.Lerp(nightTop,dayTop,day),mid=Color.Lerp(nightMid,dayMid,day),hor=Color.Lerp(Color.Lerp(nightHor,dayHor,day),dusk,warm*.75f);
            Color tint=Current==Weather.Rain?rain:Current==Weather.Snow?snow:Current==Weather.Sand?sand:fog;
            tint*=.40f+.60f*day;float amount=Amount*(Current==Weather.Clear?0:1);top=Color.Lerp(top,tint,amount*.85f);mid=Color.Lerp(mid,tint,amount*.85f);hor=Color.Lerp(hor,tint,amount*.9f);
            UpdateReflection(top,mid,hor,day,wa);
            if(sky){sky.SetColor("_Top",top);sky.SetColor("_Mid",mid);sky.SetColor("_Horizon",hor);sky.SetVector("_SunDirection",dir);sky.SetFloat("_SunVisible",day*(1-wa*.9f)*(1-vis*.85f));}
            if(water){water.SetColor("_SkyHorizon",hor);water.SetColor("_SkyMid",mid);water.SetFloat("_PhotoQuality",Quality);}RenderSettings.fogColor=hor;float far=Quality==0?430:Quality==1?630:1180;RenderSettings.fogStartDistance=Mathf.Lerp(Mathf.Lerp(Quality==0?190:Quality==1?260:420,12,wa),2,vis);RenderSettings.fogEndDistance=Mathf.Lerp(Mathf.Lerp(far,Mathf.Lerp(190,170,sn),wa),sa>fg?95:80,vis);
            terrain.SetFloat("_Wet",Wet);terrain.SetFloat("_SnowAmount",SnowCover);terrain.SetFloat("_PhotoQuality",Quality);road.SetFloat("_Wet",Wet);road.SetFloat("_SnowAmount",SnowCover);
            float audioLerp=1-Mathf.Exp(-dt*4);
            rainGain=Mathf.Lerp(rainGain,ra*(Cabin?.06f:.55f),audioLerp);
            roofGain=Mathf.Lerp(roofGain,ra*(Cabin?.40f:.035f),audioLerp);
            float speedWind=Mathf.Pow(Mathf.Clamp01(Mathf.Abs(VehicleSpeed)/42),2);
            windGain=Mathf.Lerp(windGain,Mathf.Max(Mathf.Max(sa,sn)*.27f,speedWind*.46f)*(Cabin?.25f:1),audioLerp);
            if(rainAudio){rainAudio.mute=blocked;rainAudio.volume=rainGain;}if(rainRoofAudio){rainRoofAudio.mute=blocked;rainRoofAudio.volume=roofGain;}if(windAudio){windAudio.mute=blocked;windAudio.volume=windGain;}
            // Two bounded camera-relative fields give the entire view natural
            // snowfall. Already-emitted flakes stay in world space.
            Vector3 cp=viewCamera?viewCamera.transform.position:player.position;
            Vector3 fw=Vector3.ProjectOnPlane(viewCamera?viewCamera.transform.forward:player.forward,Vector3.up);
            if(fw.sqrMagnitude<.01f)fw=player.forward;fw.Normalize();
            bool refresh=Time.unscaledTime>=tick;if(refresh)tick=Time.unscaledTime+.25f;
            UpdateEmitter(precipitation,false,cp,fw,ra,sn,sa,refresh);
            UpdateEmitter(widePrecipitation,true,cp,fw,ra,sn,sa,refresh);
        }
        void OnDestroy(){Shader.SetGlobalFloat("_AmiriCabinClip",0);if(particleMat)Destroy(particleMat);if(reflection){RenderSettings.defaultReflectionMode=UnityEngine.Rendering.DefaultReflectionMode.Skybox;Destroy(reflection);}}
    }
}
