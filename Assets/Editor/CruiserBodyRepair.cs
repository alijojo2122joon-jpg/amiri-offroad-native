using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
namespace AmiriOffroad.Native.Editor {
    // The original FBX has proper side panel triangles but erroneous imported
    // normals (on broad flat door faces many are ~40 degrees off the face).
    // Correct only the exterior painted shell, leaving bevels, gaps, handles,
    // glazing, badges, original UVs and topology untouched.
    internal sealed class CruiserBodyRepair : AssetPostprocessor {
        public override uint GetVersion()=>1;
        struct Frame {
            public Transform Root;
            public float Wheelbase,Ground,CenterX;
            public Vector3 Mid,Forward;
            public Vector3 Point(Transform t,Vector3 v)=>Root.InverseTransformPoint(t.TransformPoint(v));
            public Vector3 Direction(Transform t,Vector3 v)=>Root.InverseTransformDirection(t.TransformDirection(v));
            public Vector3 LocalDirection(Transform t,Vector3 v)=>t.InverseTransformDirection(Root.TransformDirection(v));
            public Vector3 LocalOffset(Transform t,Vector3 v)=>t.InverseTransformVector(Root.TransformVector(v));
        }
        void OnPostprocessModel(GameObject root){
            if(assetPath!="Assets/Resources/CarModels/CruiserMid.fbx"&&assetPath!="Assets/Resources/CarModels/CruiserLow.fbx")return;
            var filters=root.GetComponentsInChildren<MeshFilter>(true);
            Bounds fr=new Bounds(),rr=new Bounds();bool foundF=false,foundR=false;
            foreach(var f in filters){
                string n=f.name.ToLowerInvariant();
                if(!f.sharedMesh)continue;
                if(n.Contains("wheel_fr")){fr=BoundsInRoot(root.transform,f);foundF=true;}
                if(n.Contains("wheel_rr")){rr=BoundsInRoot(root.transform,f);foundR=true;}
            }
            if(!foundF||!foundR){Debug.LogWarning("Cruiser body repair: axle anchors missing");return;}
            float wb=Mathf.Abs(fr.center.z-rr.center.z);
            if(wb<2||wb>4){Debug.LogWarning("Cruiser body repair: unexpected wheelbase "+wb);return;}
            var frame=new Frame{Root=root.transform,Wheelbase=wb,Ground=Mathf.Min(fr.min.y,rr.min.y),Mid=(fr.center+rr.center)*.5f,Forward=Vector3.forward*Mathf.Sign(fr.center.z-rr.center.z)};
            // The two right wheels are used above to establish longitudinal
            // direction; actual lateral center comes from the painted shell.
            foreach(var f in filters)if(f.name.ToLowerInvariant().Contains("material")&&f.name.Contains("32")){frame.CenterX=BoundsInRoot(root.transform,f).center.x;break;}
            int repair=0,seated=0,split=0;
            foreach(var f in filters){
                string n=f.name.ToLowerInvariant();
                if(n.Contains("flakka")&&n.Contains("material")&&n.Contains("32"))repair+=RepairDoorNormals(f,frame);
                bool housing=n.Contains("flakka")&&n.Contains("17")&&n.Contains("ligh_");
                bool lens=n.Contains("flakka")&&n.Contains("18")&&n.Contains("glass_tail_light");
                int sections=0;
                if(housing||lens)seated+=SeatCenterBrake(f,frame,out sections);
                else continue;
                split+=sections;
            }
            Debug.Log("Cruiser body repair "+assetPath+": corrected door normals="+repair+", seated high brake vertices="+seated+", isolated high brake slots="+split);
        }
        static Bounds BoundsInRoot(Transform root,MeshFilter f){
            var b=f.sharedMesh.bounds;var first=root.InverseTransformPoint(f.transform.TransformPoint(b.min));var result=new Bounds(first,Vector3.zero);
            for(int i=0;i<8;i++){var p=new Vector3((i&1)==0?b.min.x:b.max.x,(i&2)==0?b.min.y:b.max.y,(i&4)==0?b.min.z:b.max.z);result.Encapsulate(root.InverseTransformPoint(f.transform.TransformPoint(p)));}
            return result;
        }
        static bool DoorFace(Vector3 p,Vector3 n,Frame f){
            float side=Mathf.Abs(p.x-f.CenterX)/f.Wheelbase;
            float along=Vector3.Dot(p-f.Mid,f.Forward)/f.Wheelbase;
            float height=(p.y-f.Ground)/f.Wheelbase;
            return side>.32f&&side<.38f&&along>-.37f&&along<.245f&&height>.275f&&height<.425f
                &&n.x*Mathf.Sign(p.x-f.CenterX)>.78f;
        }
        static int RepairDoorNormals(MeshFilter f,Frame frame){
            Mesh m=f.sharedMesh;if(!m)return 0;
            var v=m.vertices;var old=m.normals;if(old.Length!=v.Length)return 0;
            var p=new Vector3[v.Length];var sum=new Vector3[v.Length];var selected=new float[v.Length];var total=new float[v.Length];
            for(int i=0;i<v.Length;i++)p[i]=frame.Point(f.transform,v[i]);
            for(int slot=0;slot<m.subMeshCount;slot++){
                if(m.GetTopology(slot)!=MeshTopology.Triangles)continue;
                var idx=m.GetTriangles(slot);
                for(int j=0;j+2<idx.Length;j+=3){
                    int a=idx[j],b=idx[j+1],c=idx[j+2];
                    Vector3 weighted=Vector3.Cross(p[b]-p[a],p[c]-p[a]);float area=weighted.magnitude;
                    if(area<1e-9f)continue;
                    total[a]+=area;total[b]+=area;total[c]+=area;
                    var n=weighted/area;
                    // Be independent of FBX handedness/winding. The known outer
                    // door normal points away from the longitudinal centerline.
                    var center=(p[a]+p[b]+p[c])/3;
                    if(n.x*Mathf.Sign(center.x-frame.CenterX)<0)n=-n;
                    if(area<.0003f||!DoorFace(center,n,frame))continue;
                    foreach(int k in new[]{a,b,c}){sum[k]+=n*area;selected[k]+=area;}
                }
            }
            int corrected=0;
            for(int i=0;i<old.Length;i++){
                // A narrow bevel or handle must retain its original shading.
                if(selected[i]<.0003f||selected[i]<total[i]*.66f)continue;
                var current=frame.Direction(f.transform,old[i]).normalized;var real=sum[i].normalized;
                if(Vector3.Dot(current,real)<.35f)continue;
                // Keep a little original curvature, removing the dominant
                // spurious longitudinal bend while retaining the actual panel.
                var result=Vector3.Slerp(current,real,.92f).normalized;
                old[i]=frame.LocalDirection(f.transform,result).normalized;corrected++;
            }
            if(corrected>0)m.normals=old;
            return corrected;
        }
        static bool HighBrakeVertex(Vector3 p,Frame frame){
            return Mathf.Abs(p.x-frame.CenterX)<.135f*frame.Wheelbase
                &&Vector3.Dot(p-frame.Mid,frame.Forward)<-.66f*frame.Wheelbase
                &&p.y-frame.Ground>.64f*frame.Wheelbase;
        }
        static int SeatCenterBrake(MeshFilter f,Frame frame,out int splits){
            splits=0;var m=f.sharedMesh;var renderer=f.GetComponent<MeshRenderer>();if(!m||!renderer)return 0;
            var vertices=m.vertices;var high=new bool[vertices.Length];int count=0;
            // Both housing and red lens are in the original FBX at ~1.94m
            // longitudinal raw coordinate, above and behind the hatch contour
            // (~1.76m). Move this component forward 20cm and down 6.5cm on both LODs.
            // No low/side/reverse lights or adjacent body/glass are moved.
            Vector3 displacement=frame.LocalOffset(f.transform,frame.Forward*(.071f*frame.Wheelbase)-Vector3.up*(.023f*frame.Wheelbase));
            for(int i=0;i<vertices.Length;i++)if(HighBrakeVertex(frame.Point(f.transform,vertices[i]),frame)){
                high[i]=true;vertices[i]+=displacement;count++;
            }
            if(count==0)return 0;
            m.vertices=vertices;m.RecalculateBounds();
            // Original bulb/lens each share one material with other lamp parts.
            // Isolate the high component into a last material slot so only
            // its brake state illuminates. Preserve the original triangles/UV
            // and material mapping. No separate floating overlay is generated.
            var mats=renderer.sharedMaterials;
            if(m.subMeshCount==1&&mats.Length==1&&m.GetTopology(0)==MeshTopology.Triangles){
                var regular=new List<int>();var top=new List<int>();var indices=m.GetTriangles(0);
                for(int i=0;i+2<indices.Length;i+=3){
                    int a=indices[i],b=indices[i+1],c=indices[i+2];
                    var dst=high[a]&&high[b]&&high[c]?top:regular;dst.Add(a);dst.Add(b);dst.Add(c);
                }
                if(top.Count>0&&regular.Count>0){
                    m.subMeshCount=2;m.SetTriangles(regular,0,false);m.SetTriangles(top,1,false);
                    m.name=m.name+"_HighBrakeSplit";renderer.sharedMaterials=new[]{mats[0],mats[0]};splits=1;
                }
            }
            return count;
        }
    }
}
