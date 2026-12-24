using UnityEngine;
namespace AmiriOffroad.Native {
    // Low-poly native recreations of the original island's lighthouse, cabins,
    // camp and discovery flags. Renderers are activated only near the player.
    public sealed class IslandLandmarks : MonoBehaviour {
        GameObject[] groups, beams, flags;
        IslandGame.Place[] places;
        Transform player; bool[] discovered; Material stone,wood,red,white,gold,green,roof;
        float next;
        public void Init(IslandGame.Place[] data,MapData map,Transform target,bool[] found,Material template){
            player=target;discovered=found;places=data;groups=new GameObject[data.Length];beams=new GameObject[data.Length];flags=new GameObject[data.Length];
            stone=ColorMat(template,"Landmark stone",new Color(.46f,.48f,.47f));wood=ColorMat(template,"Wood",new Color(.37f,.25f,.13f));red=ColorMat(template,"Lighthouse red",new Color(.76f,.14f,.15f));white=ColorMat(template,"Lighthouse white",new Color(.92f,.93f,.92f));gold=ColorMat(template,"Beacon gold",new Color(1,.75f,.21f));green=ColorMat(template,"Discovery green",new Color(.15f,.58f,.25f));roof=ColorMat(template,"Cabin roof",new Color(.20f,.20f,.23f));
            for(int i=0;i<data.Length;i++){
                var poi=data[i];var root=new GameObject("POI "+(i+1)+" "+poi.kind);root.transform.position=poi.Position;root.transform.SetParent(transform,true);groups[i]=root;
                beams[i]=Part(root.transform,PrimitiveType.Cylinder,"Unvisited marker",new Vector3(0,10,0),new Vector3(.45f,10,.45f),gold);
                var flag=new GameObject("Discovered flag");flag.transform.SetParent(root.transform,false);flag.transform.localPosition=new Vector3(6,0,6);flags[i]=flag;
                Part(flag.transform,PrimitiveType.Cylinder,"Pole",new Vector3(0,2,0),new Vector3(.09f,2,.09f),white);Part(flag.transform,PrimitiveType.Cube,"Flag",new Vector3(.7f,3.5f,0),new Vector3(1.4f,.8f,.04f),green);
                if(poi.kind=="light"){
                    var l=new GameObject("Lighthouse");l.transform.SetParent(root.transform,false);l.transform.localPosition=new Vector3(-12,map.Ground(poi.x-12,poi.z+10)-poi.y,10);
                    for(int b=0;b<6;b++){float rad=3.1f-(b*.17f);Part(l.transform,PrimitiveType.Cylinder,"Strip "+b,new Vector3(0,b*4+2,0),new Vector3(rad*2,2,rad*2),b%2==0?red:white);}
                    Part(l.transform,PrimitiveType.Cylinder,"Observation deck",new Vector3(0,24.3f,0),new Vector3(5.8f,.25f,5.8f),roof);Part(l.transform,PrimitiveType.Cylinder,"Lamp",new Vector3(0,25.7f,0),new Vector3(3.1f,1.2f,3.1f),gold);
                    Part(l.transform,PrimitiveType.Cylinder,"Roof",new Vector3(0,27.1f,0),new Vector3(4.3f,.3f,4.3f),red);
                }
                if(poi.kind=="camp"||poi.kind=="cabin"){
                    int cabins=poi.kind=="camp"?2:1;
                    for(int b=0;b<cabins;b++){float dx=17+b*9,dz=10,yy=map.Ground(poi.x+dx,poi.z+dz)-poi.y;
                        var house=new GameObject("Wooden cabin");house.transform.SetParent(root.transform,false);house.transform.localPosition=new Vector3(dx,yy,dz);Part(house.transform,PrimitiveType.Cube,"Foundation",new Vector3(0,.2f,0),new Vector3(5.2f,.4f,4.2f),stone);Part(house.transform,PrimitiveType.Cube,"Cabin walls",new Vector3(0,1.6f,0),new Vector3(4.8f,2.5f,3.8f),wood);
                        var a=Part(house.transform,PrimitiveType.Cube,"Roof slope A",new Vector3(-1.2f,3,0),new Vector3(2.9f,.18f,4.4f),roof);a.transform.localRotation=Quaternion.Euler(0,0,25);var c=Part(house.transform,PrimitiveType.Cube,"Roof slope B",new Vector3(1.2f,3,0),new Vector3(2.9f,.18f,4.4f),roof);c.transform.localRotation=Quaternion.Euler(0,0,-25);
                        Part(house.transform,PrimitiveType.Cube,"Door",new Vector3(0,1.15f,-1.94f),new Vector3(.9f,1.9f,.08f),roof);Part(house.transform,PrimitiveType.Cube,"Window",new Vector3(1.5f,1.9f,-1.95f),new Vector3(.7f,.65f,.08f),gold);}
                }
                root.SetActive(false);
            }
            RefreshVisibility();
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
        void OnDestroy(){foreach(var m in new[]{stone,wood,red,white,gold,green,roof})if(m)Destroy(m);}
    }
}

