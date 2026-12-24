using UnityEngine;
namespace AmiriOffroad.Native {
    // SI units: metres, kilograms, seconds; tire friction and engine force.
    // The native Rigidbody integrates force and torque; four terrain probes replace
    // the browser's per-wheel JS loop. This branch is untested in Unity on device.
    public static class IslandTerrainPhysics {
        public enum Surface { Gravel, Grass, Rock, Sand, Snow, Ice, Water, Mud }
        public static Surface Classify(MapData map, float x, float z, float waterLevel) {
            float h=map.Ground(x,z);
            if(h<waterLevel-.08f) return waterLevel>100 && z>850?Surface.Ice:Surface.Water;
            if(z>850&&h>250) return Surface.Snow;
            if(map.NearRoad(x,z,out float roadHeight,out float d)&&d<MapData.RoadHalfWidth(roadHeight,z)*.82f) return Surface.Gravel;
            if(h<8) return Surface.Sand;
            if(map.GroundNormal(x,z).y<.74f) return Surface.Rock;
            return Surface.Grass;
        }
        public static float Grip(Surface s)=>s switch {Surface.Gravel=>.78f,Surface.Grass=>.67f,Surface.Rock=>.90f,Surface.Sand=>.52f,Surface.Snow=>.40f,Surface.Ice=>.16f,Surface.Mud=>.64f,_=>.55f};
        public static float Loose(Surface s)=>s switch {Surface.Grass=>.15f,Surface.Sand=>.6f,Surface.Snow=>.55f,Surface.Water=>.8f,Surface.Mud=>.72f,_=>0};
        public const float SpeedMultiplier=1f;public const float TopSpeed=172f/3.6f;
        public const float AirDrag=.00038f;public const float LinearDamping=.008f;
        public static float RollingResistance(Surface s)=>s switch {Surface.Gravel=>.029f,Surface.Grass=>.041f,Surface.Rock=>.021f,Surface.Sand=>.068f,Surface.Snow=>.057f,Surface.Ice=>.009f,Surface.Mud=>.067f,_=>.060f};
        // Smoothly saturating lateral tire force from a contact-patch slip
        // angle; the load-dependent friction circle imposes Coulomb's limit.
        public static float TireLateral(float longitudinal,float lateral,float grip,float stiffness){
            float alpha=Mathf.Atan2(lateral,Mathf.Max(.70f,Mathf.Abs(longitudinal)));
            float x=alpha*stiffness;return -grip*x/Mathf.Sqrt(1+x*x);
        }
        public static float SteeringLimit(float wheelbase,float speed,float grip){
            // Approximate lateral acceleration bound a = v² tan(delta)/L.
            // At parking speeds keep full authentic 34-degree wheel lock.
            float maxAcceleration=Mathf.Clamp(grip*9.81f*.75f,2.0f,6.0f);
            return Mathf.Min(.60f,Mathf.Atan(wheelbase*maxAcceleration/Mathf.Max(1,speed*speed)));
        }
        public static float DriveAcceleration(float speed,float throttle,float grade,int gear){
            if(gear==0||gear==2) return 0;
            if(gear<0) return -3.2f*throttle*Mathf.Clamp01(1-Mathf.Max(0,-speed)/8f);
            float v=Mathf.Max(0,speed);
            float a=v<6f?5.0f-1.15f*v/6f:v<14f?3.85f-1.35f*(v-6f)/8f:v<28f?2.5f-.95f*(v-14f)/14f:1.55f-.60f*Mathf.Clamp01((v-28f)/(TopSpeed-28f));
            // Engine produces tractive force; gravity and air resistance act
            // separately, never a synthetic boost to cancel hills or drag.
            return throttle*a;
        }
        public static Vector2 FrictionCircle(float longitudinal,float lateral,float maxForce){
            Vector2 f=new(longitudinal,lateral);float norm=f.magnitude;
            return norm>maxForce&&norm>0?f*(maxForce/norm):f;
        }
    }
}
