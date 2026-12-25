using System;
using UnityEngine;

namespace AmiriOffroad.Native {
    // Deterministic map specifications for the 44 added islands. All values
    // describe actual triangulated terrain (not decorative obstacles).
    internal static class SkyStageLayout {
        internal const int OriginalCount=6, Count=50;
        internal enum Kind { Switchback, Shelf, Broken, Ford, Mud, Alpine, Causeway, Ridge }
        static readonly string[] Names={"CLOUD SERPENT","BASALT LEDGE","SPLINTER RIDGE","SUNKEN FORD","MUDWALL ASCENT","FROST KNIFE","SKY TEMPLE","BROKEN CROWN","TWIN NEEDLES","THUNDER SADDLE","RAVEN'S EDGE","GHOST WATER","CLAY SWITCHBACK","WHITE ABYSS","DRAGON'S SPINE","STONE LABYRINTH","IRON CREST","MIST LADDER","ECHO CLIFF","FALLEN LAGOON","BLACK MUD RAMP","ICE GATE","VANISHING ARCH","CLOUD SHARDS","VULTURE PASS","EMBER RIDGE","NARROW KINGDOM","RIVER OF MIST","RUTTED ASCENT","GLACIER LIP","HOLLOW MONUMENT","STORM NEEDLES","RIPPLE RIDGE","CRESCENT WALL","EAGLE SHELF","BLUE FORD","SINKING TRACK","SNOW CROWN","ABYSS CAUSEWAY","SPLIT PINNACLE","FINAL SWITCHBACK","LAST LEDGE","SKYFALL RIDGE","SUMMIT OF CLOUDS"};
        internal static bool Added(int i)=>i>=OriginalCount&&i<Count;
        static int J(int i)=>Mathf.Clamp(i-OriginalCount,0,Count-OriginalCount-1);
        internal static Kind Type(int i)=>i==Count-1?Kind.Alpine:(Kind)(J(i)%8);
        internal static string Name(int i)=>Names[J(i)];
        internal static float[] Expand(float[] first,Func<int,float> late){
            if(first.Length!=OriginalCount)throw new ArgumentException("Six authored islands are required.");
            var result=new float[Count];Array.Copy(first,result,OriginalCount);
            for(int i=OriginalCount;i<Count;i++)result[i]=late(i);
            return result;
        }
        internal static float Elevation(int i){
            float j=J(i);return 290f+27f*Mathf.Sin(j*.31f)+8f*Mathf.Cos(j*.61f);
        }
        internal static float Rise(int i){
            switch(Type(i)){
                case Kind.Switchback:return 18f+2f*(J(i)%3);
                case Kind.Shelf:return -13f-2f*(J(i)%3);
                case Kind.Broken:return 21f+2f*(J(i)%3);
                case Kind.Ford:return 8f;
                case Kind.Mud:return 19f+2f*(J(i)%3);
                case Kind.Alpine:return 24f+2f*(J(i)%3);
                case Kind.Causeway:return -16f;
                default:return 16f+2f*(J(i)%3);
            }
        }
        internal static float RX(int i)=>94f+3f*(J(i)%7);
        internal static float RZ(int i)=>96f+2f*((J(i)*3)%6);
        internal static float HalfWidth(int i)=>2.55f-.04f*(J(i)%5);
        internal static float Bend(int i){
            float amplitude;
            switch(Type(i)){
                case Kind.Switchback:amplitude=30f;break;
                case Kind.Shelf:amplitude=42f;break;
                case Kind.Broken:amplitude=27f;break;
                case Kind.Ford:amplitude=17f;break;
                case Kind.Mud:amplitude=22f;break;
                case Kind.Alpine:amplitude=25f;break;
                case Kind.Causeway:amplitude=24f;break;
                default:amplitude=31f;break;
            }
            return amplitude*((J(i)/8)%2==0?1f:-1f);
        }
        internal static float Hump(int i)=>Type(i)==Kind.Ford?0f:2.1f+.35f*(J(i)%5);
        internal static float RoadX(int i,float zz){
            if(Mathf.Abs(zz)>=70f)return 0;
            float t=(zz+70f)/140f,w=Mathf.Sin(t*Mathf.PI);w*=w;
            float bend=Bend(i);
            switch(Type(i)){
                case Kind.Shelf:return bend*w; // a long exposed outer shelf
                case Kind.Switchback:return bend*w*Mathf.Sin(t*Mathf.PI*3f);
                case Kind.Broken:return bend*w*(.78f*Mathf.Sin(t*Mathf.PI*3f)+.22f*Mathf.Sin(t*Mathf.PI*5f));
                case Kind.Causeway:return bend*w*Mathf.Sin(t*Mathf.PI*2f);
                default:return bend*w*Mathf.Sin(t*Mathf.PI*2f+(J(i)%3-1)*.35f);
            }
        }
        static float Smooth(float a,float b,float x){float t=Mathf.Clamp01((x-a)/(b-a));return t*t*(3f-2f*t);}
        internal static float RoadY(int i,float zz){
            float t=Mathf.Clamp01((zz+70f)/140f),w=Mathf.Sin(t*Mathf.PI);
            return Elevation(i)+Rise(i)*Smooth(-46f,46f,zz)+Hump(i)*w*w*Mathf.Sin(2f*Mathf.PI*t);
        }
        // Road masks are expressed as an X interval at each z. Scale its width
        // by the tangent so diagonal switchbacks retain usable perpendicular width.
        internal static float WidthProjection(int i,float zz){
            float tangent=(RoadX(i,zz+.5f)-RoadX(i,zz-.5f));
            return Mathf.Sqrt(1+tangent*tangent);
        }
        internal static float NarrowHalf(int i)=>2.05f+.035f*(J(i)%4);
        internal static float Roughness(int i)=>1.05f+.22f*J(i)/43f+.07f*(J(i)%4);
        internal static int GateCount(int i)=>J(i)>=24?4:3;
        internal static float GateZ(int i,int gate){
            if(GateCount(i)==4)return gate<=0?-47f:gate==1?-16f:gate==2?18f:47f;
            return gate<=0?-40f:gate==1?0f:40f;
        }
        internal static bool KeepCliffShelf(int i,float x,float zz,float roadX,float projectedHalf){
            if(!Added(i)||(Type(i)!=Kind.Shelf&&Type(i)!=Kind.Causeway))return true;
            float side=Bend(i)>=0?1:-1;
            float cut=Smooth(-46,-30,zz)*(1-Smooth(30,47,zz));
            // Preserve 5.4m beyond the road edge for a complete 2.5m grid
            // triangle at every sample. The open side is real, not a collider.
            float edge=Mathf.Lerp(RX(i)*1.2f,side*roadX+projectedHalf+5.4f,cut);
            return side*x<=edge;
        }
        internal static float BridgeHalfWidth(int i){
            if(!Added(i))return 1.72f;
            switch(Type(i)){
                case Kind.Shelf:case Kind.Causeway:return 1.60f;
                case Kind.Alpine:return 1.76f;
                default:return 1.80f+.05f*(J(i)%3);
            }
        }
        internal static float BridgeCurve(int i)=>((J(i)%2==0)?1f:-1f)*(3f+.65f*(J(i)%5));
        internal static bool HasLagoon(int i)=>Added(i)&&(Type(i)==Kind.Ford||Type(i)==Kind.Ridge);
        internal static float LagoonX(int i)=>Bend(i)>0?-57f:57f;
        internal static float LagoonZ(int i)=>Type(i)==Kind.Ford?20f:8f;
        internal static float LagoonRX(int i)=>12f+J(i)%3;
        internal static float LagoonRZ(int i)=>14f+J(i)%4;
        internal static float LagoonY(int i)=>Elevation(i)+Rise(i)*.38f+2.4f;
        internal static float LagoonDepth(int i)=>3.6f+.2f*(J(i)%5);
        internal static bool HasFord(int i)=>Added(i)&&Type(i)==Kind.Ford;
        internal static float FordZ(int i)=>-44f;
        internal static bool HasMud(int i)=>Added(i)&&Type(i)==Kind.Mud;
        internal static float MudBegin(int i)=>-20f;
        internal static float MudEnd(int i)=>10f;
    }
}
