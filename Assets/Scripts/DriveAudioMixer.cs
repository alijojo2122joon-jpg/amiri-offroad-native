using UnityEngine;
namespace AmiriOffroad.Native {
    // All sources are edited copies of the owner's original non-musical recordings.
    // Adjacent RPM layers blend, while rolling/engine/weather channels are independent.
    public sealed class DriveAudioMixer:MonoBehaviour{
        sealed class Voice {public AudioSource Source;public AudioLowPassFilter Filter;}
        readonly string[] engineNames={"mix_e_ci","mix_e_c1","mix_e_c2","mix_e_c3","mix_e_c4"};
        readonly float[] rpmAnchors={850,1890,2700,3720,4140};
        readonly string[] surfaceNames={"mix_r_gravel","mix_r_gravin","mix_road","mix_r_roadin","mix_r_snow"};
        Voice[] engine,rolling;
        public void Init(){engine=new Voice[engineNames.Length];rolling=new Voice[surfaceNames.Length];for(int i=0;i<engine.Length;i++)engine[i]=Loop(engineNames[i]);for(int i=0;i<rolling.Length;i++)rolling[i]=Loop(surfaceNames[i]);}
        Voice Loop(string name){
            var clip=Resources.Load<AudioClip>("Audio/"+name);if(!clip)return null;
            var g=new GameObject(name);g.transform.SetParent(transform,false);
            var s=g.AddComponent<AudioSource>();s.clip=clip;s.playOnAwake=false;s.loop=true;s.spatialBlend=0;s.dopplerLevel=0;s.volume=0;s.priority=80;
            var f=g.AddComponent<AudioLowPassFilter>();f.cutoffFrequency=10000;f.lowpassResonanceQ=1;s.Play();
            return new Voice{Source=s,Filter=f};
        }
        static void Mix(Voice v,float volume,float pitch,float cutoff,float dt,bool blocked){
            if(v==null||!v.Source)return;v.Source.mute=blocked;
            float t=1-Mathf.Exp(-dt*10);v.Source.volume=Mathf.Lerp(v.Source.volume,Mathf.Clamp01(volume),t);
            v.Source.pitch=Mathf.Lerp(v.Source.pitch,Mathf.Clamp(pitch,.65f,1.6f),t);
            if(v.Filter)v.Filter.cutoffFrequency=Mathf.Lerp(v.Filter.cutoffFrequency,cutoff,t);
        }
        public void Tick(float rpm,float speed,float gas,bool on,bool cabin,IslandTerrainPhysics.Surface surface,bool duck,bool blocked,float dt){
            if(engine==null)return;float rev=Mathf.Clamp(rpm,rpmAnchors[0],rpmAnchors[rpmAnchors.Length-1]);int lo=0;
            while(lo<rpmAnchors.Length-2&&rev>rpmAnchors[lo+1])lo++;
            float between=Mathf.InverseLerp(rpmAnchors[lo],rpmAnchors[lo+1],rev);
            // Adjacent clips share a constant amplitude budget, no five-engine pileup.
            float engineVolume=on?(.44f+Mathf.Clamp01(gas)*.22f)*(cabin?.63f:1)*(duck?.48f:1):0;
            float cutoff=cabin?1900:8500;
            for(int i=0;i<engine.Length;i++){
                float gain=i==lo?1-between:i==lo+1?between:0;
                Mix(engine[i],gain*engineVolume,Mathf.Clamp(rpm/rpmAnchors[i],.73f,1.35f),cutoff,dt,blocked);
            }
            float kph=Mathf.Abs(speed)*3.6f,move=Mathf.SmoothStep(0,1,Mathf.InverseLerp(2,48,kph));
            float lv=move*(cabin?.33f:.53f);int selected=surface==IslandTerrainPhysics.Surface.Snow?4:surface==IslandTerrainPhysics.Surface.Gravel||surface==IslandTerrainPhysics.Surface.Sand||surface==IslandTerrainPhysics.Surface.Rock?(cabin?1:0):(cabin?3:2);
            if(surface==IslandTerrainPhysics.Surface.Grass)lv*=.35f;
            if(surface==IslandTerrainPhysics.Surface.Ice||surface==IslandTerrainPhysics.Surface.Water)lv*=.2f;
            for(int i=0;i<rolling.Length;i++)Mix(rolling[i],i==selected?lv:0,.82f+move*.25f,cabin?2200:8500,dt,blocked);
        }
    }
}
