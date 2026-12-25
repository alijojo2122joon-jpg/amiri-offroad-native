using UnityEngine;

namespace AmiriOffroad.Native {
    // The Android MediaPlayer streams bundled private-build and user-imported audio
    // without holding an entire podcast in Unity's memory. No audio files are tracked in source.
    public static class PodcastGameRadio {
        static bool playing;static float nextStatus;
        public static bool Playing{
            get{
#if UNITY_ANDROID && !UNITY_EDITOR
                if(Time.unscaledTime>=nextStatus){nextStatus=Time.unscaledTime+.75f;try{using var radio=new AndroidJavaClass("com.amiri.offroadupdate.PodcastRadioBridge");playing=radio.CallStatic<bool>("isRequestedPlaying");}catch(System.Exception){playing=false;}}
#endif
                return playing;
            }
        }
        public static void Open(){
#if UNITY_ANDROID && !UNITY_EDITOR
            try{
                using var unity=new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var activity=unity.GetStatic<AndroidJavaObject>("currentActivity");
                using var radio=new AndroidJavaClass("com.amiri.offroadupdate.PodcastRadioBridge");
                radio.CallStatic("show",activity);
            }catch(System.Exception e){Debug.LogWarning("Podcast radio: "+e.Message);}
#endif
        }
        public static void SetVolume(float volume){
#if UNITY_ANDROID && !UNITY_EDITOR
            try{using var radio=new AndroidJavaClass("com.amiri.offroadupdate.PodcastRadioBridge");radio.CallStatic("setGameVolume",Mathf.Clamp01(volume));}
            catch(System.Exception e){Debug.LogWarning("Podcast volume: "+e.Message);}
#endif
        }
        public static void Suspend(){
            playing=false;nextStatus=0;
#if UNITY_ANDROID && !UNITY_EDITOR
            try{using var radio=new AndroidJavaClass("com.amiri.offroadupdate.PodcastRadioBridge");radio.CallStatic("suspend");}
            catch(System.Exception e){Debug.LogWarning("Podcast suspend: "+e.Message);}
#endif
        }
    }
}
