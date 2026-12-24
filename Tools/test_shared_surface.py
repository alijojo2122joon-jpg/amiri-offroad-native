"""Numerical regression for real DEM/junction, visual/physical triangle identity.
Not Unity runtime, not a physical phone FPS test."""
import math,struct,numpy as np
from pathlib import Path
from collections import defaultdict
from functools import lru_cache
raw=Path('amiri-native/Stage3/Assets/Resources/Worlds/island.bytes').read_bytes()
_,w,h,cell,x0,z0,n=struct.unpack_from('<4siifffi',raw)
H=np.frombuffer(raw,dtype='<f4',count=w*h,offset=28).reshape(h,w)
R=np.frombuffer(raw,dtype='<f4',count=n*3,offset=28+w*h*4).reshape(n,3)
buckets=defaultdict(list)
for i in range(n-1):
 a,b=R[i],R[i+1]
 if not (np.isfinite(a).all() and np.isfinite(b).all()):continue
 for z in range(math.floor((min(a[2],b[2])-24)/32),math.floor((max(a[2],b[2])+24)/32)+1):
  for x in range(math.floor((min(a[0],b[0])-24)/32),math.floor((max(a[0],b[0])+24)/32)+1):buckets[x,z].append(i)
buckets={k:np.array(v) for k,v in buckets.items()}
def ground(x,z,weighted=True):
 fx=np.clip((x-x0)/cell,0,w-1.001);fz=np.clip((z-z0)/cell,0,h-1.001);i,j=int(fx),int(fz);u,v=fx-i,fz-j
 value=(H[j,i]*(1-u)+H[j,i+1]*u)*(1-v)+(H[j+1,i]*(1-u)+H[j+1,i+1]*u)*v
 ids=buckets.get((math.floor(x/32),math.floor(z/32)))
 if ids is not None:
  a=R[ids];b=R[ids+1];d=b-a;ln=d[:,0]**2+d[:,2]**2
  t=np.clip(np.divide((x-a[:,0])*d[:,0]+(z-a[:,2])*d[:,2],ln,out=np.zeros_like(ln),where=ln>0),0,1)
  q=(x-(a[:,0]+t*d[:,0]))**2+(z-(a[:,2]+t*d[:,2]))**2;k=q.argmin();dist=math.sqrt(q[k])
  if dist<24:
   weight=np.sqrt(ln)*np.maximum(0,1-np.sqrt(q)/24)**2/(1+q/25)
   t0=np.clip((dist-3.7)/(20-3.7),0,1);f=1-t0*t0*(3-2*t0)
   road=np.dot(weight,a[:,1]+t*d[:,1])/weight.sum() if weighted and weight.sum()>1e-5 else a[k,1]+t[k]*d[k,1]
   value=value*(1-f)+road*f
 return float(value)
@lru_cache(maxsize=20)
def tile(kx,kz,n):
 step=192/(n-1);g=np.array([[ground(kx*192+x*step,kz*192+z*step) for x in range(n)] for z in range(n)])
 if n==65:
  for j in range(1,n-1,2):
   g[j,0]=(g[j-1,0]+g[j+1,0])*.5;g[j,-1]=(g[j-1,-1]+g[j+1,-1])*.5
   g[0,j]=(g[0,j-1]+g[0,j+1])*.5;g[-1,j]=(g[-1,j-1]+g[-1,j+1])*.5
 return g
def get_h(x,z,n):
 kx,kz=math.floor(x/192),math.floor(z/192);step=192/(n-1);g=tile(kx,kz,n)
 fx=np.clip((x-kx*192)/step,0,n-1.0001);fz=np.clip((z-kz*192)/step,0,n-1.0001);i,j=int(fx),int(fz);u,v=fx-i,fz-j
 a,b,c,d=g[j,i],g[j+1,i],g[j,i+1],g[j+1,i+1]
 return a+(c-a)*u+(b-a)*v if u+v<=1 else d+(b-d)*(1-u)+(c-d)*(1-v)
old=np.array([[ground(x,z,False) for x in np.linspace(-177,-154,93)] for z in np.linspace(-331,-307,97)])
new=np.array([[ground(x,z,True) for x in np.linspace(-177,-154,93)] for z in np.linspace(-331,-307,97)])
jump=lambda a:max(np.abs(np.diff(a,axis=0)).max(),np.abs(np.diff(a,axis=1)).max())
print('Original crossing step vs blended, m:',round(jump(old),3),round(jump(new),3));assert jump(new)<.7 and jump(old)>9
for kx,kz in [(0,-10),(-1,-2),(0,8),(-1,8)]:
 fine=tile(kx,kz,65);east=tile(kx+1,kz,33);north=tile(kx,kz+1,33)
 assert np.allclose(fine[::2,-1],east[:,0]);assert np.allclose(fine[-1,::2],north[0,:])
 assert np.allclose(fine[1::2,-1],.5*(east[:-1,0]+east[1:,0]));assert np.allclose(fine[-1,1::2],.5*(north[0,:-1]+north[0,1:]))
 print('Stitched 3/6m tile',kx,kz,'exact')
rng=np.random.default_rng(57)
for x,z in rng.uniform([-177,-331],[-154,-307],(500,2)):
 n=65;g=tile(math.floor(x/192),math.floor(z/192),n);step=192/(n-1)
 u0=(x-math.floor(x/192)*192)/step;v0=(z-math.floor(z/192)*192)/step;i,j=int(u0),int(v0);u,v=u0-i,v0-j
 if u+v<=1:render=g[j,i]*(1-u-v)+g[j,i+1]*u+g[j+1,i]*v
 else:render=g[j+1,i+1]*(u+v-1)+g[j+1,i]*(1-u)+g[j,i+1]*(1-v)
 assert abs(render-get_h(x,z,n))<1e-9
print('500 wheel/terrain barycentric samples exact')
