using System;
using System.Collections.Generic;
using UnityEngine;

namespace AmiriOffroad.Native {
    // Restores the original HTML tyreDirt rule on the imported Cruiser tyres:
    // dust accumulates on dry ground, real wheel contact accumulates mud, rain
    // and water wash it away. Visual state only; no grip, force or rules change.
    public sealed class VehicleTireDirt : MonoBehaviour {
        static readonly int BaseColor=Shader.PropertyToID("_BaseColor");
        static readonly string[] WheelKeys={"wheel_fr","wheel_fl","wheel_rr","wheel_rl"};
        const int Levels=24;
        internal struct Dirt {
            public float Dust,Mud;
            public static Dirt Step(Dirt value,IslandTerrainPhysics.Surface surface,float speed,bool wet,float dt){
                dt=Mathf.Clamp(dt,0,.25f);
                float sp=Mathf.Min(1.5f,Mathf.Abs(speed)/10f);
                if(surface==IslandTerrainPhysics.Surface.Mud)value.Mud=Mathf.Min(1,value.Mud+dt*.25f*sp+dt*.02f);
                else if(surface==IslandTerrainPhysics.Surface.Gravel||surface==IslandTerrainPhysics.Surface.Sand||
                    surface==IslandTerrainPhysics.Surface.Rock||surface==IslandTerrainPhysics.Surface.Grass)
                    value.Dust=Mathf.Min(1,value.Dust+dt*.04f*sp);
                float off=wet||surface==IslandTerrainPhysics.Surface.Water?.15f:.002f;
                value.Dust=Mathf.Max(0,value.Dust-dt*off);value.Mud=Mathf.Max(0,value.Mud-dt*off*.7f);
                return value;
            }
        }
        sealed class Slot {
            public Renderer Renderer;public int Index;public Color Clean;public bool Textured;
        }
        readonly List<Slot>[] slots={new List<Slot>(),new List<Slot>(),new List<Slot>(),new List<Slot>()};
        readonly Dirt[] dirt=new Dirt[4];
        readonly int[] displayedDust=new int[4],displayedMud=new int[4];
        MaterialPropertyBlock block;
        float applyAt;bool initialized;

        // Exact audited CruiserMid/Low material profile names. Unknown models
        // or combined rim materials intentionally receive no color override.
        internal static bool TireMaterial(string name,out bool textured){
            textured=false;if(string.IsNullOrEmpty(name))return false;
            string n=name.Trim().ToLowerInvariant();
            if(n.EndsWith(" (instance)",StringComparison.Ordinal))n=n.Substring(0,n.Length-11);
            if(n=="winter_tire_lc100"){textured=true;return true;}
            return n=="tire69"||n=="vehicle_generic_tyrewallblack.001"||n=="vehicle_generic_tyrewallblack_001";
        }
        static int WheelIndex(string name){
            if(string.IsNullOrEmpty(name))return -1;
            for(int i=0;i<WheelKeys.Length;i++)if(name.IndexOf(WheelKeys[i],StringComparison.OrdinalIgnoreCase)>=0)return i;
            return -1;
        }
        public void Init(){
            if(initialized)return;initialized=true;
            block=new MaterialPropertyBlock();
            int count=0;
            foreach(var renderer in GetComponentsInChildren<Renderer>(true)){
                int wheel=WheelIndex(renderer.name);if(wheel<0)continue;
                var mats=renderer.sharedMaterials;
                for(int i=0;i<mats.Length;i++){
                    var mat=mats[i];
                    if(!mat||!mat.HasProperty(BaseColor)||!TireMaterial(mat.name,out bool textured))continue;
                    slots[wheel].Add(new Slot{Renderer=renderer,Index=i,Clean=mat.GetColor(BaseColor),Textured=textured});count++;
                }
            }
            // The current native BMW binary is not the audited Cruiser GLB;
            // unsupported material IDs are safely ignored instead of tinting rims.
            if(count==0)enabled=false;
        }
        public void Contact(string wheelKey,IslandTerrainPhysics.Surface surface,float speed,bool wet,float dt){
            if(!initialized||!enabled)return;int i=WheelIndex(wheelKey);if(i<0||slots[i].Count==0)return;
            dirt[i]=Dirt.Step(dirt[i],surface,speed,wet,dt);
        }
        static readonly Color DustTint=new Color32(200,176,140,255),MudTint=new Color32(138,106,72,255);
        static readonly Color DustSolid=new Color32(122,99,72,255),MudSolid=new Color32(96,67,43,255);
        internal static Color Tint(Color clean,bool textured,float dust,float mud){
            Color c;
            if(textured){
                // Preserve the original detailed winter tyre map.
                c=clean*Color.Lerp(Color.white,DustTint,dust*.55f)*Color.Lerp(Color.white,MudTint,mud*.70f);
            }else{
                // Solid black sidewalls need a subtle soil-colored film, not a
                // multiplication that simply turns already-dark rubber blacker.
                c=Color.Lerp(Color.Lerp(clean,DustSolid,dust*.28f),MudSolid,mud*.40f);
            }
            c.a=clean.a;return c;
        }
        void LateUpdate(){
            if(!initialized||Time.unscaledTime<applyAt)return;applyAt=Time.unscaledTime+.12f;
            for(int wheel=0;wheel<slots.Length;wheel++){
                int ds=Mathf.Clamp(Mathf.RoundToInt(dirt[wheel].Dust*Levels),0,Levels);
                int ms=Mathf.Clamp(Mathf.RoundToInt(dirt[wheel].Mud*Levels),0,Levels);
                if(ds==displayedDust[wheel]&&ms==displayedMud[wheel])continue;
                displayedDust[wheel]=ds;displayedMud[wheel]=ms;
                foreach(var slot in slots[wheel]){
                    if(!slot.Renderer)continue;
                    // Preserve all pre-existing per-material properties. Never
                    // instantiate or mutate the shared material asset.
                    slot.Renderer.GetPropertyBlock(block,slot.Index);
                    block.SetColor(BaseColor,Tint(slot.Clean,slot.Textured,ds/(float)Levels,ms/(float)Levels));
                    slot.Renderer.SetPropertyBlock(block,slot.Index);block.Clear();
                }
            }
        }
        void OnDisable(){
            if(!initialized||block==null)return;
            for(int wheel=0;wheel<slots.Length;wheel++){
                if(displayedDust[wheel]==0&&displayedMud[wheel]==0)continue;
                displayedDust[wheel]=displayedMud[wheel]=0;
                foreach(var slot in slots[wheel]){
                    if(!slot.Renderer)continue;
                    slot.Renderer.GetPropertyBlock(block,slot.Index);block.SetColor(BaseColor,slot.Clean);
                    slot.Renderer.SetPropertyBlock(block,slot.Index);block.Clear();
                }
            }
        }
    }
}
