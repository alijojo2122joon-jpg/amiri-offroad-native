using System.Collections.Generic;
using UnityEngine;
namespace AmiriOffroad.Native {
    // A small exterior-only layer uses the actual supplied Cruiser body/roof mesh.
    public sealed class CarSnowOverlay:MonoBehaviour{
        sealed class Part{public Renderer Source,Overlay;}
        readonly List<Part> parts=new();Material material;IslandEnvironment env;VehicleMotor car;float cover,at;
        public void Init(VehicleMotor vehicle,IslandEnvironment weather){
            car=vehicle;env=weather;var template=Resources.Load<Material>("Materials/CarSnowOverlay");if(!template)return;material=new Material(template);
            var source=car.GetComponentsInChildren<MeshRenderer>(true);
            foreach(var r in source){
                string n=r.name.ToLowerInvariant();
                if(!n.Contains("roof_panel")&&!n.Contains("flakka.2006.12")&&!n.Contains("smallspecmap__paint_3"))continue;
                var f=r.GetComponent<MeshFilter>();if(!f||!f.sharedMesh)continue;
                var go=new GameObject("Snow on original exterior");go.transform.SetParent(r.transform,false);go.AddComponent<MeshFilter>().sharedMesh=f.sharedMesh;
                var overlay=go.AddComponent<MeshRenderer>();var mats=new Material[Mathf.Max(1,f.sharedMesh.subMeshCount)];for(int i=0;i<mats.Length;i++)mats[i]=material;overlay.sharedMaterials=mats;overlay.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;overlay.receiveShadows=false;overlay.enabled=false;
                parts.Add(new Part{Source=r,Overlay=overlay});if(parts.Count>=4)break;
            }
        }
        void LateUpdate(){
            if(!material||!env||!car)return;if(Time.unscaledTime<at)return;at=Time.unscaledTime+.15f;
            float sn=env.Current==IslandEnvironment.Weather.Snow?env.Amount:0,ra=env.Current==IslandEnvironment.Weather.Rain?env.Amount:0;
            float airflow=Mathf.InverseLerp(13,38,Mathf.Abs(car.Speed));
            cover=Mathf.Clamp01(cover+.15f*(sn*.12f*(1-cover)-ra*.20f-airflow*.045f-(1-sn)*.008f));
            material.SetFloat("_Cover",cover);material.SetFloat("_Depth",Mathf.Lerp(.005f,.105f,cover));
            foreach(var p in parts)if(p.Overlay)p.Overlay.enabled=cover>.025f&&p.Source&&p.Source.isVisible&&!NativeUpdateGate.IsBlocked;
        }
        void OnDestroy(){if(material)Destroy(material);foreach(var p in parts)if(p.Overlay)Destroy(p.Overlay.gameObject);}
    }
}
