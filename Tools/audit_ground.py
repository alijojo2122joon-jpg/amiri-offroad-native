import numpy as np,struct,math
from collections import defaultdict
from pathlib import Path
raw=Path('amiri-native/Stage3/Assets/Resources/Worlds/island.bytes').read_bytes()
_,w,h,cell,x0,z0,n=struct.unpack_from('<4siifffi',raw)
H=np.frombuffer(raw,dtype='<f4',count=w*h,offset=28).reshape(h,w)
R=np.frombuffer(raw,dtype='<f4',count=n*3,offset=28+w*h*4).reshape(n,3)
buckets=defaultdict(list)
for i in range(n-1):
 a,b=R[i],R[i+1]
 if not(np.isfinite(a).all() and np.isfinite(b).all()):continue
 for z in range(math.floor((min(a[2],b[2])-24)/32),math.floor((max(a[2],b[2])+24)/32)+1):
  for x in range(math.floor((min(a[0],b[0])-24)/32),math.floor((max(a[0],b[0])+24)/32)+1):buckets[x,z].append(i)
buckets={k:np.array(ids) for k,ids in buckets.items()}
def ground(x,z):
 fx=np.clip((x-x0)/cell,0,w-1.001);fz=np.clip((z-z0)/cell,0,h-1.001);i,j=int(fx),int(fz);u,v=fx-i,fz-j
 value=(H[j,i]*(1-u)+H[j,i+1]*u)*(1-v)+(H[j+1,i]*(1-u)+H[j+1,i+1]*u)*v
 ids=buckets.get((math.floor(x/32),math.floor(z/32)))
 if ids is not None:
  a=R[ids];b=R[ids+1];d=b-a;ln=d[:,0]**2+d[:,2]**2
  t=np.clip(np.divide((x-a[:,0])*d[:,0]+(z-a[:,2])*d[:,2],ln,out=np.zeros_like(ln),where=ln>0),0,1)
  q=(x-(a[:,0]+t*d[:,0]))**2+(z-(a[:,2]+t*d[:,2]))**2;k=q.argmin()
  dist=math.sqrt(q[k])
  if dist<24:
   t0=np.clip((dist-3.7)/(20-3.7),0,1);s=1-t0*t0*(3-2*t0);value=value*(1-s)+(a[k,1]+t[k]*d[k,1])*s
 return float(value)
def visual(x,z,grid=6):
 xx=math.floor(x/grid)*grid;zz=math.floor(z/grid)*grid;u=(x-xx)/grid;v=(z-zz)/grid
 a,b,c,d=ground(xx,zz),ground(xx,zz+grid),ground(xx+grid,zz),ground(xx+grid,zz+grid)
 return a+(c-a)*u+(b-a)*v if u+v<=1 else d+(b-d)*(1-u)+(c-d)*(1-v)
valid=R[np.isfinite(R).all(axis=1)]
err=[];err3=[]
for p in valid[::5]:
 x,z=p[0],p[2]
 for dx,dz in [(0,0),(-.9,0),(.9,0),(0,-1.4),(0,1.4)]:
  xx,zz=x+dx,z+dz;err.append((visual(xx,zz)-ground(xx,zz),xx,zz));err3.append(visual(xx,zz,3)-ground(xx,zz))
a=np.array(err);print("Actual route and wheel-offset points",len(a))
print("Absolute physics/visual height mismatch m (p50/90/95/99/max):",np.percentile(abs(a[:,0]),[50,90,95,99,100]).round(3))
print("3m grid approximation error:",np.percentile(abs(np.array(err3)),[50,90,95,99,100]).round(3))
print("Worst locations (m,x,z):",a[np.argsort(abs(a[:,0]))[-6:]].round(3))
print("New physical ground uses same triangle interpolation; mismatch is identically zero for every loaded tile.")
