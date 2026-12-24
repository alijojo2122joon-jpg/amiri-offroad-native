using System;
using UnityEngine;
namespace AmiriOffroad.Native {
    // Original 20-minute game clock, original palette and cinematography overrides.
    public sealed class IslandEnvironment : MonoBehaviour {
        public enum Weather { Auto, Clear, Rain, Snow, Fog, Sand }
        readonly float[] hours={-1,6.3f,10f,17.6f,19.6f,0f};
        readonly Color nightTop=Hex("#0b1630"),nightMid=Hex("#1a2a48"),nightHor=Hex("#283a55"),dayTop=Hex("#4a8fd0"),dayMid=Hex("#9cc6e4"),dayHor=Hex("#e6e3d2");
        readonly Color rain=Hex("#7d8790"),snow=Hex("#d9dee3"),sand=Hex("#b8875a"),fog=Hex("#c6cbcf"),dusk=Hex("#f4a96e");
        Light sun;Material sky,terrain,road,water;Transform player;Camera camera;ParticleSystem precipitation;Material particleMat;
        AudioSource rainAudio,windAudio;public Weather Current{get;private set;}=Weather.Clear;public float Amount{get;private set;}public float Wet{get;private set;}public float SnowCover{get;private set;}
        public int WeatherChoice {get;set;}public int HourChoice{get;set;}public int Quality{get;set;}=1;
        public float Hour{get;private set;}
        float snowThreshold;float tick;bool blocked;
        static Color Hex(string s){ColorUtility.TryParseHtmlString(s,out var c);return c;}
        static float S(float a,float b,float x){float t=Mathf.Clamp01((x-a)/(b-a));return t*t*(3-2*t);}
        static uint Mulberry(ref uint a){unchecked{a+=0x6D2B79F5;uint t=(a^(a>>15))*(1|a);t=t+((t^(t>>7))*(61|t))^t;return t^(t>>14);}}
        static float Rand(ref uint a)=>Mulberry(ref a)/4294967296f;
        static float Hash(int i,int j){unchecked{uint h=(uint)(i*374761393+j*668265263+1337);h=(h^(h>>13))*1274126177;h^=h>>16;return h/4294967296f;}}
        static float Noise(float x,float z){int i=Mathf.FloorToInt(x),j=Mathf.FloorToInt(z);float u=S(0,1,x-i),v=S(0,1,z-j);return Mathf.Lerp(Mathf.Lerp(Hash(i,j),Hash(i+1,j),u),Mathf.Lerp(Hash(i,j+1),Hash(i+1,j+1),u),v);}
        public void Init(Light l,Material skyMat,Material t,Material r,Material w,Transform view,Camera cam){
            sun=l;sky=skyMat;terrain=t;road=r;water=w;player=view;camera=cam;
            uint seed=901;float[] a=new float[500];for(int i=0;i<a.Length;i++){float angle=Rand(ref seed)*6.283f,rad=Mathf.Sqrt(Rand(ref seed))*2600;a[i]=Noise((40000+Mathf.Cos(angle)*rad)*.0007f,(-20000+Mathf.Sin(angle)*rad)*.0007f);}Array.Sort(a);snowThreshold=a[150];
            rainAudio=Loop("rain");windAudio=Loop("r_windin");
            var go=new GameObject("Local weather particles");go.transform.SetParent(transform,false);precipitation=go.AddComponent<ParticleSystem>();precipitation.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=precipitation.main;main.loop=true;main.playOnAwake=false;main.maxParticles=1000;main.simulationSpace=ParticleSystemSimulationSpace.World;main.startLifetime=1.7f;main.startSpeed=12;main.startSize=.035f;
            var shape=precipitation.shape;shape.shapeType=ParticleSystemShapeType.Box;shape.scale=new Vector3(24,2,24);shape.rotation=new Vector3(90,0,0);
            var pr=go.GetComponent<ParticleSystemRenderer>();var template=Resources.Load<Material>("Materials/WeatherParticle");if(template){particleMat=new Material(template);pr.sharedMaterial=particleMat;}pr.renderMode=ParticleSystemRenderMode.Stretch;pr.lengthScale=2.4f;pr.velocityScale=.4f;pr.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            precipitation.Play();Apply(0);
        }
        AudioSource Loop(string id){var a=gameObject.AddComponent<AudioSource>();a.clip=Resources.Load<AudioClip>("Audio/"+id);a.loop=true;a.spatialBlend=0;a.volume=0;if(a.clip)a.Play();return a;}
        Weather AutoWeather(Vector3 p,double clock){
            if(p.y>230)return Weather.Snow;float x=p.x+40000,z=p.z-20000;
            if(Noise(x*.0007f,z*.0007f)>snowThreshold){uint seed=(uint)(7717+Math.Floor(clock/24));float ds=7+Rand(ref seed)*9,ns=19+Rand(ref seed)*9;return Mathf.Repeat(Hour-ds,24)<2||Mathf.Repeat(Hour-ns,24)<2?Weather.Snow:Weather.Clear;}
            if(p.y>70&&Noise(x*.0011f+3.1f,z*.0011f+1.7f)>.6f)return Weather.Sand;return Weather.Rain;
        }
        void Update(){if(!player||!sun)return;float dt=Time.unscaledDeltaTime;blocked=NativeUpdateGate.IsBlocked;Apply(dt);}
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
            if(sky){sky.SetColor("_Top",top);sky.SetColor("_Mid",mid);sky.SetColor("_Horizon",hor);sky.SetVector("_SunDirection",dir);sky.SetFloat("_SunVisible",day*(1-wa*.9f)*(1-vis*.85f));}
            if(water){water.SetColor("_SkyHorizon",hor);water.SetColor("_SkyMid",mid);water.SetFloat("_PhotoQuality",Quality);}RenderSettings.fogColor=hor;float far=Quality==0?430:630;RenderSettings.fogStartDistance=Mathf.Lerp(Mathf.Lerp(190,12,wa),2,vis);RenderSettings.fogEndDistance=Mathf.Lerp(Mathf.Lerp(far,Mathf.Lerp(190,170,sn),wa),sa>fg?95:80,vis);
            terrain.SetFloat("_Wet",Wet);terrain.SetFloat("_SnowAmount",SnowCover);terrain.SetFloat("_PhotoQuality",Quality);road.SetFloat("_Wet",Wet);road.SetFloat("_SnowAmount",SnowCover);
            if(rainAudio){rainAudio.mute=blocked;rainAudio.volume=.24f*ra;}if(windAudio){windAudio.mute=blocked;windAudio.volume=.16f*Mathf.Max(sa,sn);}
            // A small player-local emitter limits particles on low-end hardware.
            if(precipitation){precipitation.transform.position=player.position+Vector3.up*12;var e=precipitation.emission;e.rateOverTime=blocked?0:(Quality==0?100:230)*Mathf.Max(ra,Mathf.Max(sn,sa));
                if(Time.unscaledTime>=tick){tick=Time.unscaledTime+.25f;var main=precipitation.main;main.startColor=ra>0?new Color(.70f,.83f,.93f,.48f):sn>0?new Color(.93f,.97f,1,.85f):new Color(.76f,.58f,.38f,.35f);main.startSpeed=ra>0?13:sn>0?2:6;main.startSize=ra>0?.025f:sn>0?.08f:.12f;main.startLifetime=ra>0?1.5f:sn>0?4:2;var pr=precipitation.GetComponent<ParticleSystemRenderer>();pr.renderMode=ra>0?ParticleSystemRenderMode.Stretch:ParticleSystemRenderMode.Billboard;}
            }
        }
        void OnDestroy(){if(particleMat)Destroy(particleMat);}
    }
}
