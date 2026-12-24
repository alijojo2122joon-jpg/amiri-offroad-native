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
        void V(Vector3 p,Vector3 n,Vector2 uv,float tint){Vertices.Add(p);Normals.Add(n.normalized);UV.Add(uv);Colors.Add(new Color(tint,tint,tint*.95f,1));}
        void Quad(Vector3[] points,Vector3 n,Vector3 p,float scale,float yaw,int k,float tint){
            int j=Vertices.Count;for(int i=0;i<4;i++)V(p+Rotate(points[i],yaw)*scale,Rotate(n,yaw),Tex(k,i==0||i==3?.14f:.98f,i<2?.02f:.98f),tint);
            Indices.AddRange(new[]{j,j+1,j+2,j,j+2,j+3});
        }
        void Tube(Vector3 start,Vector3 end,float r0,float r1,Vector3 p,float scale,float yaw,int k,float shade){
            const int n=6;int j=Vertices.Count;Vector3 axis=(end-start).normalized;
            Vector3 side=Vector3.Cross(axis,Mathf.Abs(axis.y)>.9f?Vector3.right:Vector3.up).normalized,other=Vector3.Cross(axis,side);
            for(int h=0;h<2;h++)for(int i=0;i<=n;i++){
                float a=i*6.283185f/n;Vector3 norm=side*Mathf.Cos(a)+other*Mathf.Sin(a);Vector3 v=(h==0?start:end)+norm*(h==0?r0:r1);
                V(p+Rotate(v,yaw)*scale,Rotate(norm,yaw),Tex(k,.01f+.10f*i/n,h==0?.02f:.98f),shade*(h==0?.8f:1));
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
                foreach(var c in Leaf)Crown(c,new Vector3(0,4.3f,0),new Vector3(2.5f,1.9f,2.5f),7,1.55f,ref r,p,scale,yaw,k,shade);
            }
        }
    }
}
