using System;
using UnityEngine;
namespace AmiriOffroad.Native {
    // Native, English-only garage with a rotating live vehicle/accessory preview.
    public sealed class EquipmentGaragePanel : IDisposable {
        readonly VehicleMotor live;
        readonly GameObject root,model;
        readonly Camera previewCamera;
        readonly VehicleEquipment equipment;
        readonly GarageEquipmentConfig config;
        readonly CarTuning tuning;
        readonly bool bmw;
        Vector2 scroll;
        int tab;
        GUIStyle label,title,button,selected;
        readonly Rect view=new Rect(.47f,0,.53f,1);
        const int PreviewLayer=31;
        public EquipmentGaragePanel(VehicleMotor motor=null){
            live=motor;BMWVehiclePack.PickVehicle(out GameObject chosen,out _);
            if(live&&(!live.IsBMW))chosen=Resources.Load<GameObject>("CarModels/CruiserMid");
            bmw=live?live.IsBMW:BMWVehiclePack.IsBMW(chosen);config=new GarageEquipmentConfig(bmw);tuning=live?live.Tuning:new CarTuning();
            root=new GameObject("Garage rotating preview");root.transform.position=new Vector3(10000,100,10000);
            if(chosen){
                model=UnityEngine.Object.Instantiate(chosen,root.transform);model.SetActive(true);
                Renderer fr=null,rr=null;
                foreach(var r in model.GetComponentsInChildren<Renderer>(true)){string n=r.name.ToLowerInvariant();if(n.Contains("wheel_fr"))fr=r;if(n.Contains("wheel_rr"))rr=r;}
                if(fr&&rr&&root.transform.InverseTransformPoint(fr.bounds.center).z<root.transform.InverseTransformPoint(rr.bounds.center).z)model.transform.localRotation=Quaternion.Euler(0,180,0);
                foreach(var c in model.GetComponentsInChildren<Collider>(true))c.enabled=false;
                equipment=VehicleEquipment.Attach(root.transform,model.transform,bmw);
                ApplyPaint();SetLayer();
            }
            var cameraObj=new GameObject("Garage camera");cameraObj.transform.SetParent(root.transform,false);
            previewCamera=cameraObj.AddComponent<Camera>();previewCamera.rect=view;previewCamera.depth=100;previewCamera.cullingMask=1<<PreviewLayer;previewCamera.clearFlags=CameraClearFlags.SolidColor;previewCamera.backgroundColor=new Color(.15f,.20f,.20f);previewCamera.nearClipPlane=.05f;previewCamera.farClipPlane=50;previewCamera.fieldOfView=44;
            var light=new GameObject("Garage studio light");light.transform.SetParent(root.transform,false);light.transform.localRotation=Quaternion.Euler(50,130,0);var l=light.AddComponent<Light>();l.type=LightType.Directional;l.intensity=1.4f;l.cullingMask=1<<PreviewLayer;l.shadows=LightShadows.None;
        }
        void SetLayer(){foreach(var t in root.GetComponentsInChildren<Transform>(true))t.gameObject.layer=PreviewLayer;foreach(var l in root.GetComponentsInChildren<Light>(true))l.cullingMask=1<<PreviewLayer;}
        void ApplyPaint(){
            if(!model)return;ColorUtility.TryParseHtmlString(CarTuning.Paints[tuning.Paint],out var paint);ColorUtility.TryParseHtmlString(CarTuning.Rims[tuning.Rim],out var rim);var block=new MaterialPropertyBlock();
            foreach(var renderer in model.GetComponentsInChildren<Renderer>(true)){var mats=renderer.sharedMaterials;for(int i=0;i<mats.Length;i++){var mat=mats[i];if(!mat||!mat.HasProperty("_BaseColor"))continue;string n=mat.name.ToLowerInvariant();bool p=n=="material_32"||n.Contains("smallspecmap__paint")||n.Contains("roof_paint"),r=n.Contains("rimmidle")||n=="material_21"||n=="1245";if(!p&&!r)continue;renderer.GetPropertyBlock(block,i);block.SetColor("_BaseColor",p?paint:rim);renderer.SetPropertyBlock(block,i);block.Clear();}}
        }
        void ChangedEquipment(){if(equipment){equipment.Reload();SetLayer();}if(live)live.RefreshEquipment();}
        void ChangedTuning(){ApplyPaint();if(live)live.ApplyTuning();}
        public bool Draw(){
            if(!root)return true;
            float orbit=Time.unscaledTime*.32f;Vector3 aim=root.transform.position+Vector3.up*1.12f;previewCamera.transform.position=aim+new Vector3(Mathf.Sin(orbit)*6.4f,2.6f,Mathf.Cos(orbit)*6.4f);previewCamera.transform.LookAt(aim);
            var safe=DrivingUI.SafeRect();float h=safe.height,w=safe.width;
            if(label==null){label=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleLeft,normal={textColor=HudSkin.Text}};title=new GUIStyle(label){fontStyle=FontStyle.Bold};button=new GUIStyle(HudSkin.Button()){alignment=TextAnchor.MiddleCenter,fontStyle=FontStyle.Bold};selected=new GUIStyle(HudSkin.Button(true)){alignment=TextAnchor.MiddleCenter,fontStyle=FontStyle.Bold};}
            title.fontSize=Mathf.RoundToInt(Mathf.Clamp(h*.043f,18,34));label.fontSize=Mathf.RoundToInt(Mathf.Clamp(h*.030f,12,23));button.fontSize=selected.fontSize=Mathf.RoundToInt(Mathf.Clamp(h*.029f,12,22));
            float gap=h*.015f,pw=w*.45f,x=safe.x+gap,y=safe.y+gap,inner=pw-gap*2;HudSkin.DrawCard(new Rect(x,y,pw,h-2*gap));
            GUI.Label(new Rect(x+gap,y,pw-gap*2,h*.075f), "GARAGE  /  "+(bmw?"BMW":"CRUISER"),title);
            string[] tabs={"EQUIPMENT","FLAG","TUNING"};float tw=inner/3;
            for(int i=0;i<tabs.Length;i++)if(GUI.Button(new Rect(x+gap+i*tw,y+h*.085f,tw-3,h*.075f),tabs[i],tab==i?selected:button)){tab=i;scroll=Vector2.zero;}
            Rect viewport=new Rect(x+gap,y+h*.177f,inner,h*.685f);float row=Mathf.Max(32,h*.087f);
            int count=tab==0?GarageEquipmentConfig.Items.Length:tab==1?GarageEquipmentConfig.Countries.Length:9;
            scroll=GUI.BeginScrollView(viewport,scroll,new Rect(0,0,viewport.width-21,Mathf.Max(viewport.height,row*count+4)));
            float rw=viewport.width-22;
            if(tab==0){
                for(int i=0;i<GarageEquipmentConfig.Items.Length;i++){
                    bool on=config.Has(i);if(GUI.Button(new Rect(0,i*row,rw,row-3),GarageEquipmentConfig.Items[i].ToUpperInvariant()+"  "+(on?"✓ ON":"OFF"),on?selected:button)){config.Toggle(i);ChangedEquipment();}
                }
            } else if(tab==1) {
                for(int i=0;i<GarageEquipmentConfig.Countries.Length;i++)if(GUI.Button(new Rect(0,i*row,rw,row-3),GarageEquipmentConfig.Countries[i].ToUpperInvariant()+(i==config.Flag?"  ✓":""),config.Flag==i?selected:button)){config.SetFlag(i);ChangedEquipment();}
            } else {
                string[] names={"ENGINE","SUSPENSION","TYRES","BRAKES"};
                for(int i=0;i<4;i++){int level=tuning.Level(i);if(GUI.Button(new Rect(0,row*i,rw,row-3),names[i]+"  "+level+"/3"+(level<3?"   +":"   MAX"),level==3?selected:button)&&tuning.Upgrade(i))ChangedTuning();}
                GUI.Label(new Rect(0,row*4,rw,row*.48f),"TYRE PRESSURE "+Mathf.RoundToInt(tuning.Pressure*100)+"%",label);
                float pressure=GUI.HorizontalSlider(new Rect(8,row*4.53f,rw-16,row*.34f),tuning.Pressure,.55f,1);
                if(Mathf.Abs(pressure-tuning.Pressure)>=.025f){tuning.SetPressure(pressure);ChangedTuning();}
                GUI.Label(new Rect(0,row*5,rw,row*.42f),"BODY PAINT",label);
                for(int i=0;i<CarTuning.Paints.Length;i++){float sz=Mathf.Min(rw/9,row*.50f);var r=new Rect((i%9)*rw/9,row*5.43f+(i/9)*sz,sz-2,sz-2);ColorUtility.TryParseHtmlString(CarTuning.Paints[i],out Color c);HudSkin.Fill(r,c);if(GUI.Button(r,i==tuning.Paint?"✓":"",GUI.skin.label)){tuning.SetPaint(i);ChangedTuning();}}
                GUI.Label(new Rect(0,row*7,rw,row*.42f),"WHEEL RIMS",label);
                for(int i=0;i<CarTuning.Rims.Length;i++){float sz=Mathf.Min(rw/6,row*.60f);var r=new Rect(i*rw/6,row*7.47f,sz-2,sz-2);ColorUtility.TryParseHtmlString(CarTuning.Rims[i],out Color c);HudSkin.Fill(r,c);if(GUI.Button(r,i==tuning.Rim?"✓":"",GUI.skin.label)){tuning.SetRim(i);ChangedTuning();}}
            }
            GUI.EndScrollView();
            return GUI.Button(new Rect(x+gap,y+h*.891f,inner,h*.075f),"DONE  /  BACK",selected);
        }
        public void Dispose(){if(root){if(previewCamera)previewCamera.enabled=false;root.SetActive(false);UnityEngine.Object.Destroy(root);}}
    }
}
