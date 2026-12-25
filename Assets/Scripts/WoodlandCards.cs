using System.Collections.Generic;
using UnityEngine;
namespace AmiriOffroad.Native {
    // Original treeAtlas/crown/conifer algorithms, with indexed mobile cards.
    // Separate mesh from terrain, one atlas/material for all native species.
    public sealed class WoodlandCards {
        public readonly List<Vector3> Vertices=new(),Normals=new();
        public readonly List<Vector2> UV=new();
        public readonly List<int> Indices=new();
        public readonly List<Color> Colors=new();
        static readonly Vector4[] Leaf={new(0,4.3f,0,1.9f),new(1.3f,3.8f,.55f,1.4f),new(-1.15f,3.9f,-.45f,1.4f),new(.2f,5.3f,-.35f,1.3f),new(-.4f,3.6f,1,1.2f),new(.8f,4.7f,-.95f,1.1f)};
        static readonly Vector4[] Birch={new(0,4.8f,0,1),new(.45f,5.5f,.2f,.85f),new(-.4f,4.3f,-.25f,.9f),new(.1f,6.1f,-.1f,.7f),new(-.2f,5.2f,.45f,.75f)};
        static float Rand(ref uint a){unchecked{a+=0x6D2B79F5;uint t=(a^(a>>15))*(1|a);t=(t+((t^(t>>7))*(61|t)))^t;return (t^(t>>14))/4294967296f;}}
        static Vector2 Tex(int kind,float u,float v){return new Vector2((kind==4?.5f:0)+u*.5f,(kind==2?0:.5f)+v*.5f);}
        static Vector3 Rotate(Vector3 v,float yaw){float c=Mathf.Cos(yaw),s=Mathf.Sin(yaw);return new Vector3(c*v.x+s*v.z,v.y,-s*v.x+c*v.z);}
        void V(Vector3 p,Vector3 n,Vector2 uv,float tint,bool foliage){Vertices.Add(p);Normals.Add(n.normalized);UV.Add(uv);Colors.Add(new Color(tint,foliage?tint*1.04f:tint,foliage?tint*.91f:tint*.95f,foliage?1:0));}
        void Quad(Vector3[] points,Vector3 n,Vector3 p,float scale,float yaw,int k,float tint){
            int j=Vertices.Count;for(int i=0;i<4;i++)V(p+Rotate(points[i],yaw)*scale,Rotate(n,yaw),Tex(k,i==0||i==3?.14f:.98f,i<2?.02f:.98f),tint,true);
            Indices.AddRange(new[]{j,j+1,j+2,j,j+2,j+3});
        }
        void Tube(Vector3 start,Vector3 end,float r0,float r1,Vector3 p,float scale,float yaw,int k,float shade){
            const int n=6;int j=Vertices.Count;Vector3 axis=(end-start).normalized;
            Vector3 side=Vector3.Cross(axis,Mathf.Abs(axis.y)>.9f?Vector3.right:Vector3.up).normalized,other=Vector3.Cross(axis,side);
            for(int h=0;h<2;h++)for(int i=0;i<=n;i++){
                float a=i*6.283185f/n;Vector3 norm=side*Mathf.Cos(a)+other*Mathf.Sin(a);Vector3 v=(h==0?start:end)+norm*(h==0?r0:r1);
                V(p+Rotate(v,yaw)*scale,Rotate(norm,yaw),Tex(k,.01f+.10f*i/n,h==0?.02f:.98f),shade*(h==0?.8f:1),false);
            }
            for(int i=0;i<n;i++){int a=j+i,b=a+n+1;Indices.AddRange(new[]{a,b,a+1,a+1,b,b+1});}
        }
        void Crown(Vector4 c,Vector3 center,Vector3 radii,int count,float size,ref uint r,Vector3 p,float scale,float yaw,int k,float tint){
            for(int i=0;i<count;i++){
                float a=Rand(ref r)*6.283185f,b=Mathf.Acos(2*Rand(ref r)-1),rr=Mathf.Pow(Rand(ref r),1f/3)*c.w*.85f;
                Vector3 o=new(c.x+Mathf.Sin(b)*Mathf.Cos(a)*rr,c.y+Mathf.Cos(b)*rr*.8f,c.z+Mathf.Sin(b)*Mathf.Sin(a)*rr);
                Vector3 n=(o-center+new Vector3((Rand(ref r)-.5f)*1.2f,(Rand(ref r)-.5f)*1.2f+.4f,(Rand(ref r)-.5f)*1.2f)).normalized;
                if(n.sqrMagnitude<.1f)n=Vector3.up;
                Vector3 t1=Vector3.Cross(n,Mathf.Abs(n.y)>.9f?Vector3.right:Vector3.up).normalized,t2=Vector3.Cross(n,t1);
                float spin=Rand(ref r)*6.283185f,s=size*(.7f+Rand(ref r)*.6f)*.5f;
                Vector3 A=(t1*Mathf.Cos(spin)+t2*Mathf.Sin(spin))*s,B=(-t1*Mathf.Sin(spin)+t2*Mathf.Cos(spin))*s;
                Vector3 norm=new((o.x-center.x)/radii.x,(o.y-center.y)/radii.y,(o.z-center.z)/radii.z);
                float shade=Mathf.Clamp(.62f+.5f*norm.magnitude,.62f,1.1f)*(.88f+.18f*Mathf.Clamp(norm.y,-1,1))*tint;
                norm=norm.normalized;norm.y=norm.y*.8f+.2f;
                Quad(new[]{o-A-B,o+A-B,o+A+B,o-A+B},norm,p,scale,yaw,k,shade);
            }
        }
        public void Add(Vector3 p,int k,float scale,float yaw,float tint){
            float shade=.85f+tint*.25f;
            if(k==8){DeadTree(p,scale,yaw,shade);return;}
            if(k==6){Hero(p,scale,yaw,tint,shade);return;}
            if(k==7){OldGrowth(p,scale,yaw,tint,shade);return;}
            if(k==5){Palm(p,scale,yaw,tint,shade);return;}
            if(k==2){
                Tube(Vector3.zero,new Vector3(0,8.8f,0),.34f,.05f,p,scale,yaw,k,shade);uint r=51;
                const int tiers=8;
                for(int j=0;j<tiers;j++){float f=j/(float)(tiers-1),y=Mathf.Lerp(2.2f,8.4f,f),len=2.7f*(1-f*.82f)+.25f;int count=Mathf.Max(4,Mathf.RoundToInt(7*(1-f*.5f)));
                    for(int i=0;i<count;i++){
                        float a=i*6.283185f/count+Rand(ref r)*.5f+j,ca=Mathf.Cos(a),sa=Mathf.Sin(a),droop=.25f+.25f*Rand(ref r)+.15f*(1-f),w=len*.42f;
                        Vector3 b=new(ca*.15f,y,sa*.15f),tip=new(ca*len,y-len*droop,sa*len),side=new(-sa*w,0,ca*w),tilt=Vector3.up*.2f;
                        Quad(new[]{b-side+tilt,tip-side+tilt,tip+side-tilt,b+side-tilt},new Vector3(ca*.6f,.75f,sa*.6f),p,scale,yaw,k,shade*(.75f+.2f*f));
                    }
                }
            }else if(k==0){
                Tube(Vector3.zero,new Vector3(0,8.4f,0),.26f,.08f,p,scale,yaw,k,shade);uint r=37;
                for(float y=2.8f;y<=9.21f;y+=.8f)Crown(new Vector4(0,y,0,.55f+.75f*Mathf.Sin(Mathf.PI*Mathf.Clamp01((y-2.2f)/7.4f))),new Vector3(0,6,0),new Vector3(1.3f,3.6f,1.3f),4,1.15f,ref r,p,scale,yaw,k,shade);
            }else if(k==4){
                Tube(Vector3.zero,new Vector3(0,5.8f,0),.18f,.08f,p,scale,yaw,k,shade);uint r=23;
                Tube(new Vector3(0,3.9f,0),new Vector3(.8f,4.8f,.1f),.06f,.02f,p,scale,yaw,k,shade);
                foreach(var c in Birch)Crown(c,new Vector3(0,5.1f,0),new Vector3(1.3f,1.6f,1.3f),6,1.05f,ref r,p,scale,yaw,k,shade);
            }else{
                Tube(Vector3.zero,new Vector3(0,3.6f,0),.34f,.18f,p,scale,yaw,k,shade);uint r=11;
                Tube(new Vector3(0,2.7f,0),new Vector3(1.5f,4,.2f),.13f,.05f,p,scale,yaw,k,shade);
                Tube(new Vector3(0,2.8f,0),new Vector3(-1.4f,4,-.3f),.12f,.05f,p,scale,yaw,k,shade);
                // Same alpha-cutout atlas, stronger spreading crown, still cheaper than before.
                foreach(var c in Leaf)Crown(c,new Vector3(0,4.3f,0),new Vector3(2.5f,1.9f,2.5f),6,1.65f,ref r,p,scale,yaw,k,shade);
            }
        }
        // Weather-beaten Red Canyon tree: continuous trunk and genuinely
        // rooted forked limbs, not disconnected silhouette poles.
        void DeadTree(Vector3 p,float scale,float yaw,float shade){
            int first=Vertices.Count;
            uint seed=unchecked((uint)(1937+Mathf.RoundToInt(shade*7381f)));
            float phase=Rand(ref seed)*Mathf.PI*2f;
            Vector3 wind=new Vector3(Mathf.Cos(phase),0,Mathf.Sin(phase));
            Vector3 cross=new Vector3(-wind.z,0,wind.x);
            // Keep the old trunk location/radius and physical height. Small
            // upper bends preserve the conservative centred collision capsule.
            Vector3 a=Vector3.zero,b=Vector3.up*1.72f;
            Vector3 c=Vector3.up*3.02f+wind*.075f;
            Vector3 d=Vector3.up*4.4f+wind*.15f+cross*.043f;
            Tube(a,b,.30f,.255f,p,scale,yaw,1,shade*.94f);
            Tube(Vector3.Lerp(b,a,.035f),c,.255f,.18f,p,scale,yaw,1,shade*.92f);
            Tube(Vector3.Lerp(c,b,.045f),d,.18f,.052f,p,scale,yaw,1,shade*.86f);
            for(int j=0;j<3;j++){
                // Alternating off-axis limbs sprout from exact points on the
                // trunk centreline. Overlap each seam to hide open tube ends.
                Vector3 root=j==0?Vector3.Lerp(b,c,.34f+.10f*Rand(ref seed)):j==1?Vector3.Lerp(b,c,.72f+.14f*Rand(ref seed)):Vector3.Lerp(c,d,.12f+.10f*Rand(ref seed));
                float angle=phase+j*2.27f+(Rand(ref seed)-.5f)*.42f;
                Vector3 dir=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
                float span=(j==0?1.18f:j==1?1.02f:.73f)*Mathf.Lerp(.87f,1.04f,Rand(ref seed));
                float rise=(j==0?.99f:j==1?.87f:.77f)+Rand(ref seed)*.19f;
                Vector3 elbow=root+dir*(span*.51f)+Vector3.up*(.30f+.14f*Rand(ref seed));
                Vector3 tip=root+dir*span+Vector3.up*rise;
                Tube(root,elbow,j==0?.13f:.105f,.066f,p,scale,yaw,1,shade*.88f);
                Vector3 bend=Vector3.Lerp(elbow,root,.09f);
                Tube(bend,tip,.070f,.023f,p,scale,yaw,1,shade*.84f);
                if(j<2){
                    float forkAngle=angle+(j==0?.88f:-.98f)+(Rand(ref seed)-.5f)*.24f;
                    Vector3 branch=new Vector3(Mathf.Cos(forkAngle),0,Mathf.Sin(forkAngle));
                    Vector3 fork=elbow+branch*(span*.39f)+Vector3.up*(.43f+.12f*Rand(ref seed));
                    Tube(Vector3.Lerp(elbow,root,.06f),fork,.055f,.014f,p,scale,yaw,1,shade*.80f);
                }
            }
            // Muted warm bark with a faint weathered grain, preserving the
            // existing bark atlas and non-foliage alpha (no extra draw).
            for(int i=first;i<Colors.Count;i++){
                Color bark=Colors[i];float grain=.93f+.07f*Mathf.Sin(((i-first)%7)%6*2.13f+phase);
                Colors[i]=new Color(bark.r*grain*1.03f,bark.g*grain*.94f,bark.b*grain*.84f,0);
            }
        }
        // Curving coastal palm, 170 vertices / 100 triangles including crown.
        // Original needle-branch atlas has a central rachis and feathered leaves;
        // unwrap it once along each bowed frond, rather than repeating leaf blobs.
        void Palm(Vector3 p,float scale,float yaw,float tint,float shade){
            uint seed=unchecked((uint)(257+Mathf.RoundToInt(tint*3571)));
            Vector3 a0=Vector3.zero,a1=new(.20f,2.15f,0),a2=new(.67f,4.25f,0),a3=new(1.10f,6.25f,0);
            Tube(a0,a1,.25f,.21f,p,scale,yaw,5,shade*.88f);
            Tube(a1,a2,.21f,.17f,p,scale,yaw,5,shade*.95f);
            Tube(a2,a3,.17f,.13f,p,scale,yaw,5,shade);
            // Feathered leaf silhouettes share a mesh and the existing atlas.
            for(int j=0;j<8;j++){
                float angle=j*6.283185f/8+Rand(ref seed)*.36f,len=Mathf.Lerp(2.6f,3.35f,Rand(ref seed));
                Vector3 d=new(Mathf.Cos(angle),0,Mathf.Sin(angle)),side=new(-d.z,0,d.x);
                float rise=.55f+Rand(ref seed)*.60f,drop=.45f+Rand(ref seed)*.65f;
                if(j==7){len*=.75f;rise+=.55f;drop*=.35f;}
                Vector3 previous=a3;float oldWidth=.06f;
                for(int i=1;i<=4;i++){
                    float t=i*.25f,prior=(i-1)*.25f;
                    Vector3 center=a3+d*(len*t)+Vector3.up*(Mathf.Sin(t*Mathf.PI)*rise-t*t*drop);
                    float width=i==4?.018f:Mathf.Min(.62f,.72f*Mathf.Sin(Mathf.PI*t));
                    Vector3 norm=new(d.x*.18f,1,d.z*.18f);
                    int k=Vertices.Count;
                    Vector3[] q={previous-side*oldWidth,center-side*width,center+side*width,previous+side*oldWidth};
                    float u0=.17f+prior*.82f,u1=.17f+t*.82f,leafShade=shade*(.9f+.10f*(1-t));
                    Vector2[] uv={Tex(2,u0,.29f),Tex(2,u1,.29f),Tex(2,u1,.71f),Tex(2,u0,.71f)};
                    for(int n=0;n<4;n++)V(p+Rotate(q[n],yaw)*scale,Rotate(norm,yaw),uv[n],leafShade,true);
                    Indices.AddRange(new[]{k,k+1,k+2,k,k+2,k+3});
                    previous=center;oldWidth=width;
                }
            }
        }
        // Trail-side old growth. The local +X bough reaches above the driving
        // lane; multiple tapering forked woody branches support the leaf canopy.
        // 218 vertices / 144 triangles per tree, one existing atlas/draw batch.
        void OldGrowth(Vector3 p,float scale,float yaw,float tint,float shade){
            uint seed=unchecked((uint)(911+Mathf.RoundToInt(tint*3937)));
            Vector3 knee=new Vector3(.20f,3.8f,-.15f),top=new Vector3(.65f,7.7f,.28f);
            Vector3 elbow=new Vector3(2.15f,5.75f,.15f),tip=new Vector3(5.1f,7.3f,.68f);
            Vector3 fork=new Vector3(3.65f,8.0f,-1.7f),back=new Vector3(-2.8f,6.65f,1.3f),side=new Vector3(-1.6f,7.1f,-2.8f);
            Tube(Vector3.zero,knee,.76f,.42f,p,scale,yaw,7,shade*.76f);
            Tube(knee,top,.42f,.14f,p,scale,yaw,7,shade*.86f);
            Tube(knee,elbow,.31f,.23f,p,scale,yaw,7,shade*.82f);
            Tube(elbow,tip,.23f,.075f,p,scale,yaw,7,shade*.9f);
            Tube(elbow,fork,.15f,.045f,p,scale,yaw,7,shade*.87f);
            Tube(new Vector3(.25f,4.35f,-.1f),back,.22f,.055f,p,scale,yaw,7,shade*.82f);
            Tube(new Vector3(.35f,4.9f,.06f),side,.19f,.048f,p,scale,yaw,7,shade*.86f);
            // Deep layered canopy: the densest, widest leaf clouds spread from
            // the crossing bough and fork, with a second layer over the trunk.
            Vector3 center=new Vector3(1.1f,7.5f,0),radii=new Vector3(5.1f,2.4f,3.9f);
            Crown(new Vector4(4.65f,7.65f,.7f,2.45f),center,radii,9,3.15f,ref seed,p,scale,yaw,7,shade);
            Crown(new Vector4(3.55f,8.25f,-1.75f,1.88f),center,radii,6,2.55f,ref seed,p,scale,yaw,7,shade*.96f);
            Crown(new Vector4(.65f,8f,.3f,2.3f),center,radii,7,2.95f,ref seed,p,scale,yaw,7,shade);
            Crown(new Vector4(-2.6f,6.95f,1.3f,1.85f),center,radii,4,2.75f,ref seed,p,scale,yaw,7,shade*.89f);
            Crown(new Vector4(-1.6f,7.4f,-2.65f,1.9f),center,radii,4,2.65f,ref seed,p,scale,yaw,7,shade*.92f);
        }
        // Tall forked heritage broadleaf: every lobe has its own branch and
        // differently shaped leaf cards. 196 vertices / 128 triangles total.
        void Hero(Vector3 p,float scale,float yaw,float tint,float shade){
            uint r=unchecked((uint)(141+Mathf.RoundToInt(tint*3079)));
            Vector3 top=new(.18f,6.45f,-.2f);
            Tube(Vector3.zero,new Vector3(-.12f,3.8f,.14f),.51f,.31f,p,scale,yaw,6,shade*.82f);
            Tube(new Vector3(-.12f,3.8f,.14f),top,.32f,.11f,p,scale,yaw,6,shade*.90f);
            for(int j=0;j<4;j++){
                float a=j*Mathf.PI/2+Rand(ref r)*.55f,len=2.3f+Rand(ref r)*1.1f;
                Vector3 start=new(-.12f,3.3f+Rand(ref r)*1.25f,.14f),tip=new(Mathf.Cos(a)*len,6.4f+Rand(ref r)*.9f,Mathf.Sin(a)*len);
                Tube(start,tip,.20f,.045f,p,scale,yaw,6,shade*.86f);
                Crown(new Vector4(tip.x,tip.y+.30f,tip.z,1.75f),new Vector3(0,6.85f,0),new Vector3(3.8f,2.25f,3.8f),5,2.45f,ref r,p,scale,yaw,6,shade*.95f);
            }
            Crown(new Vector4(top.x,7.15f,top.z,2.1f),new Vector3(0,6.85f,0),new Vector3(3.8f,2.25f,3.8f),8,2.65f,ref r,p,scale,yaw,6,shade);
        }
        public void AddUnderstory(Vector3 p,float yaw,float tint,float scale=1){
            for(int j=0;j<3;j++){
                float a=j*2.39996f,cs=Mathf.Cos(a),sn=Mathf.Sin(a);
                Vector3 d=new(cs,0,sn),w=new Vector3(-sn,0,cs)*.58f,end=d*(1.15f+j*.14f)+Vector3.up*(.86f+j*.15f);
                Quad(new[]{-w*.14f,w*.14f,end+w,end-w},new Vector3(cs*.3f,.93f,sn*.3f),p,.9f*scale,yaw,6,.68f+tint*.16f);
            }
        }
    }
}
