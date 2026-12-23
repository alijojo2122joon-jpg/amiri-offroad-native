using UnityEngine;
namespace AmiriOffroad.Native {
    // Original game's material coefficients and Cruiser engine curve.
    // The native Rigidbody integrates force and torque; four terrain probes replace
    // the browser's per-wheel JS loop. This branch is untested in Unity on device.
    public static class IslandTerrainPhysics {
        public enum Surface { Gravel, Grass, Rock, Sand, Snow, Ice, Water }
        public static Surface Classify(MapData map, float x, float z, float waterLevel) {
            float h=map.Ground(x,z);
            if(h<waterLevel-.08f) return waterLevel>100 && z>850?Surface.Ice:Surface.Water;
            if(z>850&&h>250) return Surface.Snow;
            if(map.NearRoad(x,z,out _,out float d)&&d<4) return Surface.Gravel;
            if(h<8) return Surface.Sand;
            if(map.GroundNormal(x,z).y<.74f) return Surface.Rock;
            return Surface.Grass;
        }
        public static float Grip(Surface s)=>s switch {Surface.Gravel=>.85f,Surface.Grass=>.74f,Surface.Rock=>.95f,Surface.Sand=>.58f,Surface.Snow=>.46f,Surface.Ice=>.20f,_=>.60f};
        public static float Loose(Surface s)=>s switch {Surface.Grass=>.15f,Surface.Sand=>.6f,Surface.Snow=>.55f,Surface.Water=>.8f,_=>0};
        public const float TopSpeed=172f/3.6f;
        public static float DriveAcceleration(float speed,float throttle,float grade,int gear){
            if(gear==0||gear==2) return 0;
            if(gear<0) return -8.2f*.7f*throttle*Mathf.Clamp01(1-Mathf.Max(0,-speed)/7f);
            float v=Mathf.Max(0,speed);
            float a=v<5.5f?3.8f-.8f*v/5.5f:v<13.9f?3f-.6f*(v-5.5f)/8.4f:v<27.8f?2.4f-1.1f*(v-13.9f)/13.9f:1.15f*Mathf.Clamp01(1-(v-27.8f)/(TopSpeed-27.8f));
            float climb=Mathf.Max(0,grade)*9.81f*.95f*Mathf.Clamp01(1-v/9f);
            return throttle*(a+climb+(v<TopSpeed?.0032f*v*v:0));
        }
        public static Vector2 FrictionCircle(float longitudinal,float lateral,float maxForce){
            Vector2 f=new(longitudinal,lateral);float norm=f.magnitude;
            return norm>maxForce&&norm>0?f*(maxForce/norm):f;
        }
    }
}
