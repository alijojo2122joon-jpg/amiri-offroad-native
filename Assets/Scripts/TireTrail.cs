using UnityEngine;
namespace AmiriOffroad.Native {
    // A bounded, mobile-friendly world-space track buffer. Each segment is a
    // single quad; shader fades older marks without a CPU update each frame.
    public sealed class TireTrail:MonoBehaviour{
        const int Capacity=240;
        readonly Vector3[] vertices=new Vector3[Capacity*4];readonly Color[] colors=new Color[Capacity*4];readonly Vector2[] uv=new Vector2[Capacity*4],birth=new Vector2[Capacity*4];
        readonly int[] triangles=new int[Capacity*6];
        readonly Vector3[] previous=new Vector3[4];readonly Vector3[] previousSide=new Vector3[4];readonly bool[] usable=new bool[4];
        Mesh mesh;Material material;MeshRenderer display;int cursor;bool dirty;float uploadAt;
        public bool Available=>mesh!=null;
        public void Init(){
            var template=Resources.Load<Material>("Materials/TireTrail");if(!template)return;material=new Material(template);
            mesh=new Mesh{name="Bounded tire track strip buffer"};mesh.MarkDynamic();
            for(int i=0;i<Capacity;i++){
                int v=i*4,t=i*6;triangles[t]=v;triangles[t+1]=v+2;triangles[t+2]=v+1;triangles[t+3]=v+1;triangles[t+4]=v+2;triangles[t+5]=v+3;
                uv[v]=new Vector2(0,0);uv[v+1]=new Vector2(1,0);uv[v+2]=new Vector2(0,1);uv[v+3]=new Vector2(1,1);
            }
            mesh.vertices=vertices;mesh.colors=colors;mesh.uv=uv;mesh.uv2=birth;mesh.triangles=triangles;
            gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;display=gameObject.AddComponent<MeshRenderer>();display.sharedMaterial=material;display.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;display.receiveShadows=false;
        }
        public void SetVisible(bool on){if(display)display.enabled=on;if(!on)ResetAll();}
        public void ResetWheel(int index){if(index>=0&&index<4)usable[index]=false;}
        public void ResetAll(){for(int i=0;i<4;i++)usable[i]=false;}
        public void Mark(int index,Vector3 position,Vector3 side,Color color){
            if(!mesh||index<0||index>=4)return;
            side.y=0;if(side.sqrMagnitude<.001f)return;side.Normalize();side*=.12f;
            if(!usable[index]){previous[index]=position;previousSide[index]=side;usable[index]=true;return;}
            float distance=Vector3.Distance(previous[index],position);
            if(distance<.38f)return;
            if(distance>3.5f){previous[index]=position;previousSide[index]=side;return;}
            int v=cursor*4;cursor=(cursor+1)%Capacity;
            vertices[v]=previous[index]-previousSide[index];vertices[v+1]=previous[index]+previousSide[index];
            vertices[v+2]=position-side;vertices[v+3]=position+side;
            for(int i=0;i<4;i++){colors[v+i]=color;birth[v+i]=new Vector2(Time.time,0);}
            previous[index]=position;previousSide[index]=side;dirty=true;
        }
        void LateUpdate(){
            if(!mesh||!dirty||Time.unscaledTime<uploadAt)return;
            dirty=false;uploadAt=Time.unscaledTime+.10f;
            mesh.vertices=vertices;mesh.colors=colors;mesh.uv2=birth;
            mesh.RecalculateBounds();
        }
        void OnDestroy(){if(mesh)Destroy(mesh);if(material)Destroy(material);}
    }
}
