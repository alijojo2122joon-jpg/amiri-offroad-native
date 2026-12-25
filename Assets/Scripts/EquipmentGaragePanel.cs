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
        GUIStyle label,title,small,button,selected;
        static readonly string[] Tabs={"Equipment","Flag","Tuning"},UpgradeNames={"ENGINE","SUSPENSION","TYRES","BRAKES"},LevelNames={"0 / 3 +","1 / 3 +","2 / 3 +","MAX"};
        Color[] paints,rims;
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
            previewCamera=cameraObj.AddComponent<Camera>();previewCamera.rect=view;previewCamera.depth=100;previewCamera.cullingMask=1<<PreviewLayer;previewCamera.clearFlags=CameraClearFlags.SolidColor;previewCamera.backgroundColor=new Color(.18f,.24f,.23f);previewCamera.nearClipPlane=.05f;previewCamera.farClipPlane=50;previewCamera.fieldOfView=44;
            var light=new GameObject("Garage studio light");light.transform.SetParent(root.transform,false);light.transform.localRotation=Quaternion.Euler(50,130,0);var l=light.AddComponent<Light>();l.type=LightType.Directional;l.intensity=1.4f;l.cullingMask=1<<PreviewLayer;l.shadows=LightShadows.None;
        }
        void SetLayer(){foreach(var t in root.GetComponentsInChildren<Transform>(true))t.gameObject.layer=PreviewLayer;foreach(var l in root.GetComponentsInChildren<Light>(true))l.cullingMask=1<<PreviewLayer;}
        void ApplyPaint(){
            if(!model)return;ColorUtility.TryParseHtmlString(CarTuning.Paints[tuning.Paint],out var paint);ColorUtility.TryParseHtmlString(CarTuning.Rims[tuning.Rim],out var rim);var block=new MaterialPropertyBlock();
            foreach(var renderer in model.GetComponentsInChildren<Renderer>(true)){var mats=renderer.sharedMaterials;for(int i=0;i<mats.Length;i++){var mat=mats[i];if(!mat||!mat.HasProperty("_BaseColor"))continue;string n=mat.name.ToLowerInvariant();bool p=n=="material_32"||n.Contains("smallspecmap__paint")||n.Contains("roof_paint"),r=n.Contains("rimmidle")||n=="material_21"||n=="1245";if(!p&&!r)continue;renderer.GetPropertyBlock(block,i);block.SetColor("_BaseColor",p?paint:rim);renderer.SetPropertyBlock(block,i);block.Clear();}}
        }
        void ChangedEquipment(){if(equipment){equipment.Reload();SetLayer();}if(live)live.RefreshEquipment();}
        void ChangedTuning(){ApplyPaint();if(live)live.ApplyTuning();}
        static Color[] ParseColors(string[] values){
            Color[] colors=new Color[values.Length];for(int i=0;i<values.Length;i++)ColorUtility.TryParseHtmlString(values[i],out colors[i]);return colors;
        }
        bool Option(Rect r,string caption,string status,bool on){
            bool pressed=GUI.Button(r,GUIContent.none,on?selected:button);
            Rect l=new Rect(r.x+r.width*.055f,r.y,r.width*.61f,r.height);
            HudSkin.TextLabel(l,caption,label,r.height*.31f,8);
            HudSkin.Chip(new Rect(r.x+r.width*.69f,r.y+r.height*.18f,r.width*.26f,r.height*.64f),status,on);
            return pressed;
        }
        bool Swatch(Rect r,Color c,bool chosen){
            // Full cell is the tap target; the colored inner ceramic tile is the affordance.
            bool hit=GUI.Button(r,GUIContent.none,chosen?selected:button);
            float pad=Mathf.Max(2,r.width*.14f);
            Rect sample=new Rect(r.x+pad,r.y+pad,r.width-2*pad,r.height-2*pad);
            HudSkin.Fill(sample,c);
            if(chosen){
                float edge=Mathf.Max(2,sample.width*.08f);Color line=c.grayscale>.45f?HudSkin.Pine:HudSkin.Mint;
                HudSkin.Fill(new Rect(sample.x,sample.y,sample.width,edge),line);HudSkin.Fill(new Rect(sample.x,sample.yMax-edge,sample.width,edge),line);
                HudSkin.Fill(new Rect(sample.x,sample.y,edge,sample.height),line);HudSkin.Fill(new Rect(sample.xMax-edge,sample.y,edge,sample.height),line);
            }return hit;
        }
        public bool Draw(){
            if(!root)return true;
            float orbit=Time.unscaledTime*.32f;Vector3 aim=root.transform.position+Vector3.up*1.12f;previewCamera.transform.position=aim+new Vector3(Mathf.Sin(orbit)*6.4f,2.6f,Mathf.Cos(orbit)*6.4f);previewCamera.transform.LookAt(aim);
            var safe=DrivingUI.SafeRect();float h=safe.height,w=safe.width;
            if(label==null){
                label=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleLeft,normal={textColor=HudSkin.Text},clipping=TextClipping.Clip};
                title=new GUIStyle(label){fontStyle=FontStyle.Bold};
                small=new GUIStyle(label){normal={textColor=HudSkin.Muted}};
                button=new GUIStyle(HudSkin.Button()){alignment=TextAnchor.MiddleCenter,fontStyle=FontStyle.Bold};
                selected=new GUIStyle(HudSkin.Button(true)){alignment=TextAnchor.MiddleCenter,fontStyle=FontStyle.Bold};
                paints=ParseColors(CarTuning.Paints);rims=ParseColors(CarTuning.Rims);
            }
            float gap=h*.018f,pw=w*.45f,x=safe.x+gap,y=safe.y+gap,inner=pw-gap*2;
            HudSkin.DrawCard(new Rect(x,y,pw,h-2*gap));
            HudSkin.TextLabel(new Rect(x+gap,y+h*.011f,inner*.59f,h*.069f),"GARAGE",title,h*.047f,9);
            HudSkin.Chip(new Rect(x+gap+inner*.60f,y+h*.014f,inner*.39f,h*.061f),bmw?"BMW":"CRUISER",true);
            HudSkin.SectionLine(new Rect(x+gap,y+h*.086f,inner,1));
            float tw=inner/3;
            for(int i=0;i<Tabs.Length;i++)if(HudSkin.TextButton(new Rect(x+gap+i*tw,y+h*.097f,tw-2,h*.077f),Tabs[i],tab==i,h*.027f)){tab=i;scroll=Vector2.zero;}
            Rect viewport=new Rect(x+gap,y+h*.186f,inner,h*.675f);
            float row=Mathf.Max(32,h*.093f),rw=Mathf.Max(1,viewport.width-Mathf.Max(17,h*.027f)),sp=Mathf.Max(3,h*.008f);
            int cols=Mathf.Clamp(Mathf.FloorToInt((rw+sp)/Mathf.Max(32,h*.070f)),3,6);
            float cell=(rw-(cols-1)*sp)/cols,gridStep=cell+sp;
            int paintRows=Mathf.CeilToInt((float)paints.Length/cols),rimRows=Mathf.CeilToInt((float)rims.Length/cols);
            float paintStart=row*5.52f,rimHeading=paintStart+paintRows*gridStep+row*.13f,rimStart=rimHeading+row*.52f;
            float contentHeight=tab==0?row*GarageEquipmentConfig.Items.Length:tab==1?row*GarageEquipmentConfig.Countries.Length:rimStart+rimRows*gridStep;
            scroll=GUI.BeginScrollView(viewport,scroll,new Rect(0,0,rw,Mathf.Max(viewport.height,contentHeight+4)));
            if(tab==0){
                for(int i=0;i<GarageEquipmentConfig.Items.Length;i++){
                    bool on=config.Has(i);
                    if(Option(new Rect(0,i*row,rw,row-sp),GarageEquipmentConfig.Items[i],on?"ON":"OFF",on)){config.Toggle(i);ChangedEquipment();}
                }
            }else if(tab==1){
                for(int i=0;i<GarageEquipmentConfig.Countries.Length;i++){
                    bool chosenFlag=config.Flag==i;
                    if(Option(new Rect(0,i*row,rw,row-sp),GarageEquipmentConfig.Countries[i],chosenFlag?"FITTED":"FIT",chosenFlag)){config.SetFlag(i);ChangedEquipment();}
                }
            }else{
                for(int i=0;i<4;i++){
                    int level=tuning.Level(i);
                    if(Option(new Rect(0,row*i,rw,row-sp),UpgradeNames[i],LevelNames[level],level==3)&&tuning.Upgrade(i))ChangedTuning();
                }
                HudSkin.TextLabel(new Rect(4,row*4,rw-8,row*.46f),"TYRE PRESSURE "+Mathf.RoundToInt(tuning.Pressure*100)+"%",label,row*.30f,8);
                float pressure=HudSkin.Slider(new Rect(10,row*4.48f,rw-20,row*.43f),tuning.Pressure,.55f,1);
                if(Mathf.Abs(pressure-tuning.Pressure)>=.025f){tuning.SetPressure(pressure);ChangedTuning();}
                HudSkin.TextLabel(new Rect(4,row*5,rw-8,row*.46f),"BODY PAINT",title,row*.29f,8);
                for(int i=0;i<paints.Length;i++)if(Swatch(new Rect((i%cols)*gridStep,paintStart+(i/cols)*gridStep,cell,cell),paints[i],i==tuning.Paint)){tuning.SetPaint(i);ChangedTuning();}
                HudSkin.TextLabel(new Rect(4,rimHeading,rw-8,row*.46f),"WHEEL RIMS",title,row*.29f,8);
                for(int i=0;i<rims.Length;i++)if(Swatch(new Rect((i%cols)*gridStep,rimStart+(i/cols)*gridStep,cell,cell),rims[i],i==tuning.Rim)){tuning.SetRim(i);ChangedTuning();}
            }
            GUI.EndScrollView();
            Rect badge=new Rect(safe.xMax-w*.235f,safe.y+h*.032f,w*.205f,h*.060f);
            HudSkin.Chip(badge,"LIVE PREVIEW");
            return HudSkin.TextButton(new Rect(x+gap,y+h*.875f,inner,h*.086f),"SAVE  /  BACK",true,h*.032f);
        }
        public void Dispose(){if(root){if(previewCamera)previewCamera.enabled=false;root.SetActive(false);UnityEngine.Object.Destroy(root);}}
    }
}
