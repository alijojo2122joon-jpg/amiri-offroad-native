using UnityEngine;
namespace AmiriOffroad.Native {
    // Same upgrade axes, three levels and pre-release TEST_FREE convention as original HTML game.
    public sealed class CarTuning {
        public const bool TestFree=true;
        static readonly string[] Keys={"e","s","t","b"};
        static readonly int[] Bases={1200,1000,900,700};
        static readonly float[] Factors={1,2,3.5f};
        public static readonly string[] Paints={"#1d5fc4","#e8a33a","#c9483c","#3f7fbf","#4f9a6b","#f0c419","#e5e1d6","#1f2328","#8e3fbf","#cdb68a","#2f6d5a","#e07a3a","#7fa6b8","#b8b2a6","#5d7fa3","#f4efe6","#6b4a3a"};
        public static readonly string[] Rims={"#c9c2b5","#262626","#d9a441","#c9483c","#f4efe6","#3f7fbf"};
        readonly int[] levels=new int[4];public float Pressure{get;private set;}=1;public int Paint{get;private set;}public int Rim{get;private set;}
        const string Prefix="amiri.native.cruiser.";
        public CarTuning(){for(int i=0;i<4;i++)levels[i]=Mathf.Clamp(PlayerPrefs.GetInt(Prefix+Keys[i],0),0,3);Pressure=Mathf.Clamp(PlayerPrefs.GetFloat(Prefix+"pressure",1),.55f,1);Paint=Mathf.Clamp(PlayerPrefs.GetInt(Prefix+"paint",0),0,Paints.Length-1);Rim=Mathf.Clamp(PlayerPrefs.GetInt(Prefix+"rim",0),0,Rims.Length-1);}
        public int Level(int index)=>index>=0&&index<4?levels[index]:0;
        public int Cost(int i)=>TestFree||Level(i)>=3?0:Mathf.RoundToInt(Bases[i]*Factors[levels[i]]/50)*50;
        public bool Upgrade(int i){if(i<0||i>=4||levels[i]>=3||!TestFree)return false;levels[i]++;Save();return true;}
        public void SetPressure(float p){Pressure=Mathf.Clamp(Mathf.Round(p*20)/20,.55f,1);Save();}
        public void SetPaint(int i){Paint=Mathf.Clamp(i,0,Paints.Length-1);Save();}
        public void SetRim(int i){Rim=Mathf.Clamp(i,0,Rims.Length-1);Save();}
        public float Engine=>1+.1f*levels[0];public float MaxSpeed=>IslandTerrainPhysics.TopSpeed*(1+.06f*levels[0])*(1-(1-Pressure)*.25f);
        public float Travel=>.27f+.05f*levels[1];public float SpringFactor=>1-.06f*levels[1];public float Grip=>1.15f*(1+.06f*levels[2]);public float Brake=>13f*(1+.15f*levels[3]);
        public void Save(){for(int i=0;i<4;i++)PlayerPrefs.SetInt(Prefix+Keys[i],levels[i]);PlayerPrefs.SetFloat(Prefix+"pressure",Pressure);PlayerPrefs.SetInt(Prefix+"paint",Paint);PlayerPrefs.SetInt(Prefix+"rim",Rim);PlayerPrefs.Save();}
    }
}

