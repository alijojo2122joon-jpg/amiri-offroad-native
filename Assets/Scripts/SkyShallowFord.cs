using UnityEngine;
namespace AmiriOffroad.Native {
    // Broad, shallow crossings across the real route. Small vertical changes
    // are sampled by the car's native suspension, not layered as colliders.
    public static class SkyShallowFord {
        static readonly float[] X={2.88f,62.21f,-5.36f,0,5.48f,0},Z={-45,5,45,0,-44,0},Y={180.79f,201.37f,229.94f,233,254.15f,280};
        static bool Enabled(int i)=>i==0||i==2||i==4||SkyStageLayout.HasFord(i);
        static float S(float a,float b,float x){float t=Mathf.Clamp01((x-a)/(b-a));return t*t*(3-2*t);}
        public static float Level(int i)=>SkyStageLayout.Added(i)?(SkyStageLayout.HasFord(i)?SkyStageLayout.RoadY(i,SkyStageLayout.FordZ(i))+.16f:-10000f):Y[i];
        static Vector2 Local(int i,float x,float z){float centerZ=SkyStageLayout.Added(i)?SkyStageLayout.FordZ(i):Z[i];float centerX=SkyStageLayout.Added(i)?SkyStageLayout.RoadX(i,centerZ):X[i];float u=x-centerX;return new Vector2(u,(z-i*300f-centerZ-.70f*Mathf.Sin(u*.18f))*.42f);}
        public static float Radius(int i,float x,float z){if(!Enabled(i))return 999;Vector2 q=Local(i,x,z);return Mathf.Max(Mathf.Abs(q.x)/13,Mathf.Abs(q.y)/3.7f);}
        public static float Sculpt(int i,float x,float z,float original){
            if(!Enabled(i))return original;
            Vector2 q=Local(i,x,z);float a=Mathf.Abs(q.x),b=Mathf.Abs(q.y);if(a>=16||b>=5.6f)return original;
            float target=Level(i)-.26f*(1-S(.62f,2.65f,b))+.35f*S(2.15f,3.8f,b)+.66f*S(10,13,a);
            float mask=(1-S(3.75f,5.60f,b))*(1-S(13,16,a));
            return Mathf.Lerp(original,target,mask);
        }
    }
}
