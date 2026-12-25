using System;
using UnityEngine;
namespace AmiriOffroad.Native {
    // Original 20-minute game clock, original palette and cinematography overrides.
    public sealed class IslandEnvironment : MonoBehaviour {
        public enum Weather { Auto, Clear, Rain, Snow, Fog, Sand }
        readonly float[] hours={-1,6.3f,10f,17.6f,19.6f,0f};
        readonly Color nightTop=Hex("#0b1630"),nightMid=Hex("#1a2a48"),nightHor=Hex("#283a55"),dayTop=Hex("#286497"),dayMid=Hex("#78b3cd"),dayHor=Hex("#c3d6d3");
        readonly Color rain=Hex("#7d8790"),snow=Hex("#d9dee3"),sand=Hex("#b8875a"),fog=Hex("#c6cbcf"),dusk=Hex("#f7b478");
        Light sun;Material sky,terrain,road,water;Transform player;Camera viewCamera;ParticleSystem precipitation,widePrecipitation;Material particleMat;
        AudioSource rainAudio,rainRoofAudio,windAudio;public bool Cabin;public float VehicleSpeed;float rainGain,roofGain,windGain;public Weather Current{get;private set;}=Weather.Clear;public float Amount{get;private set;}public float Wet{get;private set;}public float SnowCover{get;private set;}
        public int WeatherChoice {get;set;}public int HourChoice{get;set;}public int Quality{get;set;}=1;public bool SkyCampaign{get;set;}
        public float Hour{get;private set;}
        Weather skyWeather=Weather.Clear;bool redCanyon;
        int skyHourStage=-1;float skyHourFrom,skyHourTo,skyHourElapsed;
        // Called only when Sky Journey loads or verifies arrival on an island.
        // The traditional free-drive clock and HourChoice are untouched.
        public void SetSkyHour(int stage){
            stage=Mathf.Clamp(stage,0,SkyStageLayout.Count-1);
            if(stage==skyHourStage)return;
            float target=SkyIslandClock.HourForStage(stage);
            if(skyHourStage<0){Hour=skyHourFrom=skyHourTo=target;skyHourElapsed=SkyIslandClock.TransitionSeconds;}
            else{skyHourFrom=Hour;skyHourTo=target;skyHourElapsed=0;}
            skyHourStage=stage;lightTick=reflectionAt=0;
        }
        public void SetSkyCanyon(bool enabled){if(redCanyon==enabled)return;redCanyon=enabled;lightTick=tick=reflectionAt=0;}
        // Campaign weather is a map profile, not a preference. Set once on
        // each verified stage transition; no altitude/noise rule in this mode.
        public void SetSkyWeather(Weather target){
            if(skyWeather==target&&Current==target)return;
            skyWeather=target;Current=target;Amount=target==Weather.Clear?0:1;
            Wet=target==Weather.Rain?.82f:0;SnowCover=target==Weather.Snow?1:0;
            lightTick=tick=0;if(precipitation)precipitation.Clear();if(widePrecipitation)widePrecipitation.Clear();
        }
        float snowThreshold;float tick,lightTick;bool blocked;float reflectionAt;Cubemap reflection;Color[] reflectionPixels;Color lastReflectionTop,lastReflectionHorizon;
        static void GlobalRgb(string id,Color c)=>Shader.SetGlobalVector(id,new Vector4(c.r,c.g,c.b,1));
        static Color Hex(string s){ColorUtility.TryParseHtmlString(s,out var c);return c;}
        static float S(float a,float b,float x){float t=Mathf.Clamp01((x-a)/(b-a));return t*t*(3-2*t);}
        static uint Mulberry(ref uint a){unchecked{a+=0x6D2B79F5;uint t=(a^(a>>15))*(1|a);t=t+((t^(t>>7))*(61|t))^t;return t^(t>>14);}}
        static float Rand(ref uint a)=>Mulberry(ref a)/4294967296f;
        static float Hash(int i,int j){unchecked{uint h=(uint)(i*374761393+j*668265263+1337);h=(h^(h>>13))*1274126177;h^=h>>16;return h/4294967296f;}}
        static float Noise(float x,float z){int i=Mathf.FloorToInt(x),j=Mathf.FloorToInt(z);float u=S(0,1,x-i),v=S(0,1,z-j);return Mathf.Lerp(Mathf.Lerp(Hash(i,j),Hash(i+1,j),u),Mathf.Lerp(Hash(i,j+1),Hash(i+1,j+1),u),v);}
        public void Init(Light l,Material skyMat,Material t,Material r,Material w,Transform view,Camera cam){
            sun=l;RenderSettings.sun=sun;RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Trilight;sky=skyMat;terrain=t;road=r;water=w;player=view;viewCamera=cam;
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
            Vector3 reflDirection=sun?-sun.transform.forward:Vector3.up;Color reflSun=sun?sun.color:Color.white;float reflStrength=sun?Mathf.Min(.4f,sun.intensity*.36f):0;
            for(int f=0;f<6;f++){
                var face=(CubemapFace)f;
                for(int y=0;y<side;y++)for(int x=0;x<side;x++){
                    Vector3 d=CubeDirection(face,2*(x+.5f)/side-1,2*(y+.5f)/side-1);
                    Color c=d.y>=0?Color.Lerp(Color.Lerp(horizon,mid,S(0,.45f,d.y)),top,S(.35f,1,d.y)):Color.Lerp(horizon,ground,S(0,.55f,-d.y));
                    if(d.y>=0&&reflStrength>.001f){float glint=Mathf.Pow(Mathf.Max(0,Vector3.Dot(d,reflDirection)),24)*reflStrength;c+=reflSun*glint;}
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
            double clock=SkyCampaign?0:(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()/1000.0/1200+.371)*24;
            if(SkyCampaign){
                if(skyHourStage<0)SetSkyHour(0);
                if(skyHourElapsed<SkyIslandClock.TransitionSeconds){
                    skyHourElapsed=Mathf.Min(skyHourElapsed+Mathf.Max(0,dt),SkyIslandClock.TransitionSeconds);
                    Hour=SkyIslandClock.Interpolate(skyHourFrom,skyHourTo,skyHourElapsed);
                    if(skyHourElapsed>=SkyIslandClock.TransitionSeconds){Hour=skyHourTo;lightTick=reflectionAt=0;}
                }else Hour=skyHourTo;
            }else{
                int hour=Mathf.Clamp(HourChoice,0,hours.Length-1);Hour=hour==0?(float)(clock%24):hours[hour];
            }
            Weather target=SkyCampaign?skyWeather:WeatherChoice==0?AutoWeather(player.position,clock):(Weather)Mathf.Clamp(WeatherChoice,1,5);
            if(Current!=target){Amount=Mathf.MoveTowards(Amount,0,dt*.08f);if(Amount<=0)Current=target;}
            else Amount=Mathf.MoveTowards(Amount,Current==Weather.Clear?0:1,dt*.08f);
            float ra=Current==Weather.Rain?Amount:0,sn=Current==Weather.Snow?Amount:0,sa=Current==Weather.Sand?Amount:0,fg=Current==Weather.Fog?Amount:0;
            Wet=Mathf.Lerp(Wet,ra,1-Mathf.Exp(-dt*.1f));SnowCover=Mathf.Clamp01(SnowCover+(sn>.3f?(1-SnowCover)*dt*.12f*sn:-dt/50));
            if(Time.unscaledTime>=lightTick){lightTick=Time.unscaledTime+.085f;
                // Match sky and all custom world shaders to the same continuous lighting model.
                float a=(Hour/24-.25f)*Mathf.PI*2,el=Mathf.Sin(a);
                float day=S(-.16f,.16f,el),warm=(1-S(.16f,.62f,el))*S(-.05f,.075f,el);
                float wa=Mathf.Clamp01(ra+sn),vis=Mathf.Max(sa,fg);
                float overcast=Mathf.Clamp01(ra*.9f+sn*.65f+vis*.72f);
                if(SkyCampaign){
                    // Keep the established floating-island fog/canopy, but
                    // preserve more golden illumination on clear dawns/dusks.
                    overcast=Mathf.Max(.66f+vis*.16f,overcast);
                    warm*=Mathf.Lerp(.86f,.52f,Mathf.Max(wa,vis));
                }
                float twilight=SkyCampaign?(1-S(.02f,.32f,Mathf.Abs(el)))*S(-.36f,-.04f,el)*(1-day*.6f):0;
                // Readability lift only after the sun is well below the horizon.
                // The earliest authored dawn (05:35), every daytime hour and
                // the initial 06:10 forest retain the original lighting exactly.
                float nightReadability=SkyCampaign?1-S(-.30f,-.15f,el):0;
                Vector3 solar=new Vector3(Mathf.Cos(a),el,.35f).normalized;
                Vector3 moon=-solar;float sunWeight=S(-.035f,.12f,el),moonWeight=S(.035f,.22f,-el);
                Vector3 dir=el>=-.035f?solar:moon;
                Color directColor=el>=-.035f?Color.Lerp(Hex("#fff4df"),Hex("#ffb663"),warm):Hex("#acc7ff");
                float direct=el>=-.035f?sunWeight*Mathf.Lerp(1.12f,1.43f,warm)*(1-overcast*.74f):moonWeight*(SkyCampaign?.23f:.16f)*(1-overcast*.58f);
                sun.transform.rotation=Quaternion.LookRotation(-dir,Vector3.up);sun.color=directColor;sun.intensity=direct;
                Color upper=Color.Lerp(new Color(.028f,.055f,.085f),new Color(.34f,.45f,.48f),day);
                upper=Color.Lerp(upper,new Color(.135f,.255f,.305f),warm*.82f);
                Color lower=Color.Lerp(new Color(.018f,.030f,.045f),new Color(.205f,.215f,.182f),day);
                lower=Color.Lerp(lower,new Color(.085f,.14f,.155f),warm*.83f);
                upper=Color.Lerp(upper,new Color(.27f,.39f,.43f)*Mathf.Lerp(.30f,1,day),overcast*.60f);
                lower=Color.Lerp(lower,new Color(.195f,.26f,.27f)*Mathf.Lerp(.28f,1,day),overcast*.40f);
                if(SkyCampaign){
                    upper=Color.Lerp(upper,new Color(.29f,.355f,.39f)*Mathf.Lerp(.3f,1,day),.52f);
                    lower=Color.Lerp(lower,new Color(.16f,.19f,.20f)*Mathf.Lerp(.3f,1,day),.55f);
                    // A restrained moon/sky fill keeps tight road edges readable
                    // even with headlights off. Night still has much lower
                    // illumination than day; no extra lights, passes or probes.
                    float dark=1-day;
                    upper=Color.Lerp(upper,new Color(Mathf.Max(.09f,upper.r),Mathf.Max(.12f,upper.g),Mathf.Max(.17f,upper.b)),dark);
                    lower=Color.Lerp(lower,new Color(Mathf.Max(.055f,lower.r),Mathf.Max(.077f,lower.g),Mathf.Max(.105f,lower.b)),dark);
                    // Actual dark-route renders showed that the first ambient
                    // floor was too low for dark rock and reddish canyon walls.
                    // Lift indirect fill, not the sun/moon or headlamps. The
                    // warm canyon floor keeps its red stone distinct at night;
                    // the forest keeps a restrained blue-grey moonlit palette.
                    Color nightSky=redCanyon?new Color(.21f,.19f,.205f):new Color(.16f,.205f,.265f);
                    Color nightGround=redCanyon?new Color(.15f,.13f,.145f):new Color(.115f,.145f,.19f);
                    upper=Color.Lerp(upper,new Color(Mathf.Max(upper.r,nightSky.r),Mathf.Max(upper.g,nightSky.g),Mathf.Max(upper.b,nightSky.b)),nightReadability);
                    lower=Color.Lerp(lower,new Color(Mathf.Max(lower.r,nightGround.r),Mathf.Max(lower.g,nightGround.g),Mathf.Max(lower.b,nightGround.b)),nightReadability);
                    directColor=Color.Lerp(directColor,el>=-.035f?Hex("#c2d4dc"):Hex("#b4ccff"),.73f-warm*.45f);
                    sun.color=directColor;
                }
                Color fill=directColor*(direct*.84f);
                RenderSettings.ambientSkyColor=upper;RenderSettings.ambientEquatorColor=Color.Lerp(upper,lower,.45f);RenderSettings.ambientGroundColor=lower;
                GlobalRgb("_AmiriAmbientSky",upper);GlobalRgb("_AmiriAmbientGround",lower);GlobalRgb("_AmiriDirectLight",fill);
                Shader.SetGlobalVector("_AmiriLightDirection",new Vector4(dir.x,dir.y,dir.z,1));
                Vector3 azimuth=Vector3.Cross(Vector3.up,solar).normalized;
                Vector3 vertical=Vector3.Cross(solar,azimuth).normalized;
                float rayStrength=sunWeight*(1-overcast*.78f)*(Quality==0?0:Quality==1?.48f:.80f);
                // A luminous opening in the overcast canopy; no solar beams at night or in heavy rain/sand.
                if(SkyCampaign)rayStrength=sunWeight*S(.12f,.38f,solar.y)*(Quality==0?.32f:Quality==1?.64f:.91f)*(1-Mathf.Max(ra*.83f,sa*.92f))*(.88f-.23f*fg);
                Shader.SetGlobalVector("_AmiriSunDirection",new Vector4(solar.x,solar.y,solar.z,rayStrength));
                Shader.SetGlobalVector("_AmiriSunAzimuth",new Vector4(azimuth.x,azimuth.y,azimuth.z,0));
                Shader.SetGlobalVector("_AmiriSunVertical",new Vector4(vertical.x,vertical.y,vertical.z,0));
                float valleyHaze=(.065f+warm*.14f+fg*.105f)*(Quality==0?.45f:1);
                Shader.SetGlobalVector("_AmiriAtmosphere",new Vector4(valleyHaze,rayStrength*(.055f+warm*.115f),day,overcast));
                Color haze=Color.Lerp(Hex("#2a4255"),Hex("#8eafb4"),day);haze=Color.Lerp(haze,Hex("#819da8"),warm*.52f);
                GlobalRgb("_AmiriShaftColor",SkyCampaign?Color.Lerp(Hex("#e1f0e9"),Hex("#ffe1ab"),warm):Color.Lerp(Hex("#d7e6df"),Hex("#ffd29b"),warm));
                Shader.SetGlobalVector("_AmiriGrade",new Vector4(warm,day,overcast,1));
                GlobalRgb("_AmiriHazeColor",haze);
                Color top=Color.Lerp(nightTop,dayTop,day),mid=Color.Lerp(nightMid,dayMid,day),hor=Color.Lerp(Color.Lerp(nightHor,dayHor,day),dusk,warm*.82f);
                top=Color.Lerp(top,Hex("#244e69"),warm*.78f);mid=Color.Lerp(mid,Hex("#85adbb"),warm*.48f);
                Color tint=Current==Weather.Rain?rain:Current==Weather.Snow?snow:Current==Weather.Sand?sand:fog;
                tint*=.40f+.60f*day;float amount=Amount*(Current==Weather.Clear?0:1);top=Color.Lerp(top,tint,amount*.65f);mid=Color.Lerp(mid,tint,amount*.80f);hor=Color.Lerp(hor,tint,amount*.9f);
                if(SkyCampaign){
                    // Moonlit blue rather than flat gray at night; a warm band
                    // at the edge of the overcast sky differentiates daylight,
                    // golden hour, blue-hour dusk and full night.
                    float sunset=Mathf.Clamp01(warm*1.3f)*(1-wa*.55f)*(1-vis*.30f);
                    Color cloudTop=Color.Lerp(Hex("#17243a"),Hex("#697b86"),day),cloudMid=Color.Lerp(Hex("#2c4058"),Hex("#a4b0b7"),day),cloudHorizon=Color.Lerp(Hex("#43566c"),Hex("#bfc7ca"),day);
                    cloudTop=Color.Lerp(cloudTop,Hex("#7c7778"),sunset*.25f);
                    cloudMid=Color.Lerp(Color.Lerp(cloudMid,Hex("#63536b"),twilight*.48f),Hex("#d1ad88"),sunset*.46f);
                    cloudHorizon=Color.Lerp(Color.Lerp(cloudHorizon,Hex("#936a57"),twilight*.64f),Hex("#e3b88b"),sunset*.68f);
                    top=Color.Lerp(top,cloudTop,.87f);mid=Color.Lerp(mid,cloudMid,.92f);hor=Color.Lerp(hor,cloudHorizon,.94f);
                }
                if(SkyCampaign&&redCanyon){top=Color.Lerp(top,Color.Lerp(Hex("#34202b"),Hex("#557e97"),day),.62f);mid=Color.Lerp(mid,Color.Lerp(Hex("#56352d"),Hex("#d1a580"),day),.70f);hor=Color.Lerp(hor,Color.Lerp(Hex("#604037"),Hex("#e2ae81"),day),.78f);}
                UpdateReflection(top,mid,hor,day,wa);
                if(sky){sky.SetColor("_Top",top);sky.SetColor("_Mid",mid);sky.SetColor("_Horizon",hor);sky.SetVector("_SunDirection",solar);sky.SetFloat("_SunVisible",S(-.02f,.04f,el)*(1-overcast*.94f));sky.SetFloat("_MoonVisible",moonWeight*(1-overcast*.94f));sky.SetColor("_SunTint",Color.Lerp(Hex("#fff7d9"),Hex("#ffb36b"),warm));sky.SetColor("_CloudLight",Color.Lerp(Color.Lerp(Hex("#3b4a68"),Hex("#f5f2e7"),day),Hex("#ffe0b5"),warm*.80f));sky.SetColor("_CloudShade",SkyCampaign?Color.Lerp(Hex("#263541"),Hex("#667982"),day):Color.Lerp(Hex("#162641"),Hex("#698eaa"),day));sky.SetFloat("_CloudCoverage",Mathf.Lerp(.37f,.91f,overcast));sky.SetFloat("_SkyQuality",Quality);}
                if(water){water.SetColor("_SkyHorizon",hor);water.SetColor("_SkyMid",mid);water.SetFloat("_PhotoQuality",Quality);water.SetFloat("_WaterRoughness",Mathf.Clamp01(ra*.8f+sa*.5f+sn*.25f));}RenderSettings.fogColor=Color.Lerp(haze,hor,Mathf.Lerp(.68f,.92f,overcast));float far=Quality==0?430:Quality==1?630:1180;RenderSettings.fogStartDistance=Mathf.Lerp(Mathf.Lerp(Quality==0?190:Quality==1?260:420,12,wa),2,vis);RenderSettings.fogEndDistance=Mathf.Lerp(Mathf.Lerp(far,Mathf.Lerp(190,170,sn),wa),sa>fg?95:80,vis);
                if(SkyCampaign){
                    Color mist=redCanyon?Color.Lerp(Hex("#503830"),Hex("#cb9879"),day):Color.Lerp(Hex("#405560"),Hex("#9baeb1"),day);
                    if(!redCanyon)mist=Color.Lerp(mist,Hex("#8e796e"),Mathf.Clamp01(warm*.24f+twilight*.14f));
                    // Slightly luminous night mist reveals silhouettes and
                    // road margins without changing the fog range or density.
                    mist=Color.Lerp(mist,redCanyon?Hex("#60504a"):Hex("#4e6377"),nightReadability*.7f);
                    RenderSettings.fogColor=mist;RenderSettings.fogMode=FogMode.Linear;RenderSettings.fog=true;
                    RenderSettings.fogStartDistance=12;RenderSettings.fogEndDistance=Mathf.Lerp(310,170,Mathf.Max(Mathf.Max(ra,fg),Mathf.Max(sa,sn*.65f))*.85f);
                    Shader.SetGlobalVector("_AmiriSkyMist",new Vector4(mist.r,mist.g,mist.b,1));
                }else Shader.SetGlobalVector("_AmiriSkyMist",Vector4.zero);
            }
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
            // Sky snow belongs to the island's stationary streamed weather root.
            // The near-car snowfall system remains only for the free-drive mode.
            float nearSnow=SkyCampaign?0:sn;
            UpdateEmitter(precipitation,false,cp,fw,ra,nearSnow,sa,refresh);
            UpdateEmitter(widePrecipitation,true,cp,fw,ra,nearSnow,sa,refresh);
        }
        void OnDestroy(){if(SkyCampaign)Shader.SetGlobalVector("_AmiriSkyMist",Vector4.zero);Shader.SetGlobalFloat("_AmiriCabinClip",0);if(particleMat)Destroy(particleMat);if(reflection){RenderSettings.defaultReflectionMode=UnityEngine.Rendering.DefaultReflectionMode.Skybox;Destroy(reflection);}}
    }
}
