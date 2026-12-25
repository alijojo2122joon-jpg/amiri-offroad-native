using UnityEngine;
namespace AmiriOffroad.Native {
    // The native suspension already samples the exact terrain/deck triangles.
    // Only solid visible scenic props use PhysX, in the streamed island root.
    // Ignore Raycast is a built-in layer: keep contact separate from default
    // terrain, camera rays and other scene geometry. No global layer changes.
    public static class SkyScenicCollision {
        const int ContactLayer=2,ContactMask=1<<ContactLayer;
        const string HolderName="Solid scenic contacts";
        static void Configure(Collider c) {
            c.isTrigger=false;c.excludeLayers=~ContactMask;c.includeLayers=ContactMask;c.layerOverridePriority=20;
        }
        static Transform Holder(Transform root) {
            var holder=root.Find(HolderName);
            if(holder)return holder;
            var go=new GameObject(HolderName);go.layer=ContactLayer;go.transform.SetParent(root,false);return go.transform;
        }
        public static void AttachVehicle(Transform car,Rigidbody body,bool bmw){
            var go=new GameObject("Scenic contact vehicle hull");go.layer=ContactLayer;go.transform.SetParent(car,false);
            var hull=go.AddComponent<BoxCollider>();
            // Cruiser body envelope excludes the wheels/mirrors. The separate
            // custom underbody/wheel suspension remains the ground authority.
            hull.center=bmw?new Vector3(0,.68f,0):new Vector3(0,.94f,0);
            hull.size=bmw?new Vector3(1.75f,.99f,4.26f):new Vector3(1.88f,1.28f,4.40f);
            Configure(hull);
            // Manual tensor and COM must be kept after adding the collider.
            body.automaticCenterOfMass=false;body.automaticInertiaTensor=false;
            body.centerOfMass=bmw?BMWVehiclePack.CenterOfMass:new Vector3(0,.55f,0);
            body.inertiaTensor=bmw?BMWVehiclePack.Inertia:new Vector3(4780,4525,1760);
            body.inertiaTensorRotation=Quaternion.identity;
            body.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;
        }
        // All positions are from the same exact source as the rendered mesh.
        public static void Box(Transform root,Vector3 worldCenter,Vector3 size) {
            if(!root||size.x<=0||size.y<=0||size.z<=0)return;
            var holder=Holder(root);var c=holder.gameObject.AddComponent<BoxCollider>();
            c.center=holder.InverseTransformPoint(worldCenter);c.size=size;Configure(c);
        }
        static void Capsule(Transform root,Vector3 worldBase,float radius,float height){
            if(!root||radius<=0||height<radius*2)return;
            var holder=Holder(root);var c=holder.gameObject.AddComponent<CapsuleCollider>();
            c.direction=1;c.radius=radius;c.height=height;
            c.center=holder.InverseTransformPoint(worldBase+Vector3.up*(height*.5f));Configure(c);
        }
        public static void Tree(Transform root,Vector3 p,int species,float scale) {
            // WoodlandCards.Add makes these lower trunks from explicit tube
            // radii; use an INSCRIBED radius of their hexagonal section,
            // tapered conservatively to avoid invisible overhang collisions.
            // Branches/crowns/grass intentionally do not collide.
            float radius=species==7?.56f:species==6?.36f:species==8?.23f:species==2?.255f:.25f;
            float height=species==7?3.8f:species==6?3.8f:species==8?4.4f:species==2?4.8f:3.6f;
            Capsule(root,p,radius*scale,height*scale);
        }
        public static void RimRock(Transform root,Vector3 p,float r,float h){
            // Mesh has a fat tier at 0.40h and tapers toward the peak.
            // A conservative centred capsule blocks the solid core; small
            // rock tips and outer jagged margins can still be traversed.
            float radius=Mathf.Min(.48f*r,.42f*h);
            Capsule(root,p-Vector3.up*(h*.10f),radius,h*.95f);
        }
    }
}
