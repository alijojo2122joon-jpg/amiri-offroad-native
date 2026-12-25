using System.Globalization;
using UnityEngine;

namespace AmiriOffroad.Native {
    // Fixed editorial lighting for each Sky Journey island, in chronological
    // stage order (zero based). Minutes allow distinct, repeatable local hours.
    public static class SkyIslandClock {
        public const float TransitionSeconds=2.6f;
        static readonly int[] Minutes={
            370,545,860,1025,615,745,       // Misty Forest through Frozen Summit
            510,1055,695,935,1115,445,835,1220,585,1070, // Red Canyon 7–16
            1290,400,910,485,635,1090,1035,385,
            770,890,650,1100,350,1390,980,1065,
            15,575,805,1255,1145,335,1005,535,
            1045,710,730,470,495,1360,955,1078,1135,415
        };
        static int MinuteForStage(int stage)=>Minutes[Mathf.Clamp(stage,0,Minutes.Length-1)];
        public static float HourForStage(int stage)=>MinuteForStage(stage)/60f;
        public static string LabelForStage(int stage){
            int m=MinuteForStage(stage);string period=m<300||m>=1200?"Night":m<420?"Dawn":m<660?"Morning":m<780?"Noon":m<1020?"Afternoon":m<1090?"Golden hour":"Dusk";
            return period+" • "+(m/60).ToString("00",CultureInfo.InvariantCulture)+":"+(m%60).ToString("00",CultureInfo.InvariantCulture);
        }
        // Interpolate around the shorter arc, so e.g. 23:50 -> 00:10 does
        // not flash through daylight. A new transition may start from the
        // current interpolated hour rather than the previous stage's target.
        public static float Interpolate(float from,float to,float elapsed){
            if(elapsed<=0)return Mathf.Repeat(from,24f);
            if(elapsed>=TransitionSeconds)return Mathf.Repeat(to,24f);
            float t=Mathf.SmoothStep(0,1,Mathf.Clamp01(elapsed/TransitionSeconds));
            float delta=Mathf.Repeat(to-from+12f,24f)-12f;
            return Mathf.Repeat(from+delta*t,24f);
        }
    }
}
