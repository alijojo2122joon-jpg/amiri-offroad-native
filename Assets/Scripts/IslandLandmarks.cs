using UnityEngine;
namespace AmiriOffroad.Native {
    // Low-poly native recreations of the original island's lighthouse, cabins,
    // camp and discovery flags. Renderers are activated only near the player.
    public sealed class IslandLandmarks : MonoBehaviour {
        GameObject[] groups, beams, flags;
        IslandGame.Place[] places;
        Transform player; bool[] discovered; Material stone,wood,red,white,gold,green,roof,beamMat,trim; Mesh sharedBeaconMesh;
        float next;
        public void Init(IslandGame.Place[] data,MapData map,Transform target,bool[] found,Material template){
            player=target;discovered=found;places=data;groups=new GameObject[data.Length];beams=new GameObject[data.Length];flags=new GameObject[data.Length];
            stone=ColorMat(template,"Landmark stone",new Color(.46f,.48f,.47f));wood=ColorMat(template,"Wood",new Color(.37f,.25f,.13f));red=ColorMat(template,"Lighthouse red",new Color(.76f,.14f,.15f));white=ColorMat(template,"Lighthouse white",new Color(.92f,.93f,.92f));gold=ColorMat(template,"Beacon gold",new Color(1,.75f,.21f));green=ColorMat(template,"Discovery green",new Color(.15f,.58f,.25f));roof=ColorMat(template,"Cabin roof",new Color(.20f,.20f,.23f));
            trim=ColorMat(template,"Cabin timber trim",new Color(.22f,.14f,.08f));beamMat=Resources.Load<Material>("Materials/IslandBeacon");sharedBeaconMesh=BeaconMesh();
            for(int i=0;i<data.Length;i++){
                var poi=data[i];var root=new GameObject("POI "+(i+1)+" "+poi.kind);root.transform.position=poi.Position;root.transform.SetParent(transform,true);groups[i]=root;
                var beacon=new GameObject("Original 110m discovery beacon",typeof(MeshFilter),typeof(MeshRenderer));beacon.transform.SetParent(root.transform,false);
                beacon.GetComponent<MeshFilter>().sharedMesh=sharedBeaconMesh;beacon.GetComponent<MeshRenderer>().sharedMaterial=beamMat?beamMat:gold;beacon.GetComponent<MeshRenderer>().shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;beams[i]=beacon;
                var flag=new GameObject("Discovered flag");flag.transform.SetParent(root.transform,false);flag.transform.localPosition=new Vector3(6,0,6);flags[i]=flag;
                Part(flag.transform,PrimitiveType.Cylinder,"Pole",new Vector3(0,2,0),new Vector3(.09f,2,.09f),white);Part(flag.transform,PrimitiveType.Cube,"Flag",new Vector3(.7f,3.5f,0),new Vector3(1.4f,.8f,.04f),green);
                if(poi.kind=="light"){
                    var l=new GameObject("Lighthouse");l.transform.SetParent(root.transform,false);l.transform.localPosition=new Vector3(-12,map.Ground(poi.x-12,poi.z+10)-poi.y,10);
                    for(int b=0;b<6;b++){float rad=3.1f-(b*.17f);Part(l.transform,PrimitiveType.Cylinder,"Strip "+b,new Vector3(0,b*4+2,0),new Vector3(rad*2,2,rad*2),b%2==0?red:white);}
                    Part(l.transform,PrimitiveType.Cylinder,"Observation deck",new Vector3(0,24.3f,0),new Vector3(5.8f,.25f,5.8f),roof);Part(l.transform,PrimitiveType.Cylinder,"Lamp",new Vector3(0,25.7f,0),new Vector3(3.1f,1.2f,3.1f),gold);
                    Part(l.transform,PrimitiveType.Cylinder,"Roof",new Vector3(0,27.1f,0),new Vector3(4.3f,.3f,4.3f),red);
                }
                if(poi.kind=="camp"||poi.kind=="cabin"){
                    // Match the original island's one cabin per camp/cabin POI and
                    // deterministic twelve-position search 17 metres from its clearing.
                    for(int k=0;k<12;k++){
                        float an=k*6.283185f/12,dx=Mathf.Sin(an)*17,dz=Mathf.Cos(an)*17,x=poi.x+dx,z=poi.z+dz;
                        if(map.NearRoad(x,z,out _,out float dist)&&dist<10)continue;
                        float yy=TerrainStream.VisualHeight(map,x,z)-poi.y-.15f;
                        int kind=poi.kind=="camp"?0:k%2==0?1:2;
                        float len=kind==0?10:kind==1?8:11;
                        var house=new GameObject("Island timber cabin");house.transform.SetParent(root.transform,false);house.transform.localPosition=new Vector3(dx,yy,dz);house.transform.localRotation=Quaternion.Euler(0,(an+Mathf.PI)*Mathf.Rad2Deg,0);
                        Cabin(house.transform,len);break;
                    }
                }
                root.SetActive(false);
            }
            RefreshVisibility();
        }
        Mesh BeaconMesh(){
            const int n=12;var v=new Vector3[(n+1)*2];var uv=new Vector2[v.Length];var t=new int[n*6];
            for(int i=0;i<=n;i++){float a=i*6.283185f/n;for(int h=0;h<2;h++){int j=i*2+h;v[j]=new Vector3(Mathf.Cos(a)*1.6f,h*110,Mathf.Sin(a)*1.6f);uv[j]=new Vector2(i/(float)n,h);}}
            for(int i=0;i<n;i++){int j=i*2,k=i*6;t[k]=j;t[k+1]=j+1;t[k+2]=j+2;t[k+3]=j+2;t[k+4]=j+1;t[k+5]=j+3;}
            var mesh=new Mesh{name="Island open discovery column"};mesh.vertices=v;mesh.uv=uv;mesh.triangles=t;mesh.RecalculateBounds();return mesh;
        }
        void Cabin(Transform house,float len){
            float w=len*.65f,d=len,h=2.8f,rise=1.45f;
            Part(house,PrimitiveType.Cube,"Stone foundation",new Vector3(0,.1f,0),new Vector3(w+.4f,.65f,d+.4f),stone);
            Part(house,PrimitiveType.Cube,"Timber wall body",new Vector3(0,h*.5f+.3f,0),new Vector3(w,h,d),wood);
            // A-frame roof with closed triangular ends (not floating roof slabs).
            var g=new GameObject("Closed gable roof",typeof(MeshFilter),typeof(MeshRenderer));g.transform.SetParent(house,false);float z=d*.5f+.3f,x=w*.5f+.3f,y=h+.3f;
            var v=new[]{new Vector3(-x,y,-z),new Vector3(0,y+rise,-z),new Vector3(x,y,-z),new Vector3(-x,y,z),new Vector3(0,y+rise,z),new Vector3(x,y,z)};
            var m=new Mesh{name="Gable roof prism"};m.vertices=v;m.triangles=new[]{0,1,2,3,5,4,0,3,1,1,3,4,1,4,2,2,4,5,0,2,3,2,5,3};m.RecalculateNormals();m.RecalculateBounds();g.GetComponent<MeshFilter>().sharedMesh=m;g.GetComponent<MeshRenderer>().sharedMaterial=roof;
            Part(house,PrimitiveType.Cube,"Door frame",new Vector3(0,1.4f,-d*.5f-.025f),new Vector3(1.22f,2.08f,.07f),trim);
            Part(house,PrimitiveType.Cube,"Door",new Vector3(0,1.4f,-d*.5f-.07f),new Vector3(.94f,1.88f,.09f),wood);
            foreach(float a in new[]{-.31f,.31f}){Part(house,PrimitiveType.Cube,"Window frame",new Vector3(w*a,1.93f,-d*.5f-.05f),new Vector3(1.3f,1,.11f),trim);Part(house,PrimitiveType.Cube,"Window",new Vector3(w*a,1.93f,-d*.5f-.12f),new Vector3(1.08f,.78f,.06f),gold);Part(house,PrimitiveType.Cube,"Window mullion",new Vector3(w*a,1.93f,-d*.5f-.15f),new Vector3(.055f,.78f,.05f),trim);}
            foreach(float a in new[]{-.5f,.5f})for(int j=0;j<5;j++){
                Part(house,PrimitiveType.Cube,"Timber seam",new Vector3(w*a,.65f+j*.52f,0),new Vector3(.045f,.045f,d+.05f),trim);
            }
            Part(house,PrimitiveType.Cube,"Porch step",new Vector3(0,.15f,-d*.5f-.45f),new Vector3(1.9f,.25f,.85f),stone);
            Part(house,PrimitiveType.Cube,"Chimney",new Vector3(w*.25f,y+rise*.7f,z*.55f),new Vector3(.62f,1.8f,.62f),stone);
        }
        static GameObject Part(Transform root,PrimitiveType type,string name,Vector3 pos,Vector3 scale,Material mat){
            var g=GameObject.CreatePrimitive(type);g.name=name;g.transform.SetParent(root,false);g.transform.localPosition=pos;g.transform.localScale=scale;var r=g.GetComponent<Renderer>();r.sharedMaterial=mat;r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;Destroy(g.GetComponent<Collider>());return g;
        }
        static Material ColorMat(Material source,string name,Color c){var m=new Material(source){name=name};m.SetColor("_Tint",c);if(m.HasProperty("_RoadDetail"))m.SetFloat("_RoadDetail",0);return m;}
        void Update(){if(Time.unscaledTime<next)return;next=Time.unscaledTime+.35f;RefreshVisibility();}
        public void RefreshVisibility(){
            if(!player||groups==null)return;
            for(int i=0;i<groups.Length;i++){bool show=(places[i].Position-player.position).sqrMagnitude<620*620;if(groups[i].activeSelf!=show)groups[i].SetActive(show);if(!show)continue;
                beams[i].SetActive(!discovered[i]);flags[i].SetActive(discovered[i]);}
        }
        void OnDestroy(){foreach(var m in new[]{stone,wood,red,white,gold,green,roof,trim})if(m)Destroy(m);if(sharedBeaconMesh)Destroy(sharedBeaconMesh);}
    }
}

