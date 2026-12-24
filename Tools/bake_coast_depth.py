"""Generate compact world-space signed water depth from the actual island DEM.

No images or external sources. Uses the six-metre rendered terrain grid and
the weighted continuous road-height function from MapData, with the original
three lake levels/ellipses. Output is R8 (signed metres, quantized at 0.1255 m).
"""
import argparse, hashlib, json, math, struct
from pathlib import Path
import numpy as np
p=argparse.ArgumentParser()
p.add_argument('--map',required=True,type=Path)
p.add_argument('--places',required=True,type=Path)
p.add_argument('--output',type=Path,default=Path(__file__).resolve().parents[1])
a=p.parse_args()
raw=a.map.read_bytes()
magic,w,h,cell,x0,z0,count=struct.unpack_from('<4sIIfffI',raw)
assert magic==b'AOR1' and w>=2 and h>=2 and len(raw)==28+4*w*h+12*count
H=np.frombuffer(raw,'<f4',w*h,offset=28).reshape(h,w)
R=np.frombuffer(raw,'<f4',count*3,offset=28+4*w*h).reshape(count,3)
places=json.loads(a.places.read_text())
# Align raster to actual 6 m anchors, so loaded regular terrain hits exactly
# the same samples. Fine 3 m rough-road tiles are a bounded visual approximation.
step=6.;sx=math.floor(x0/step)*step;sz=math.floor(z0/step)*step
ex=math.ceil((x0+(w-1)*cell)/step)*step;ez=math.ceil((z0+(h-1)*cell)/step)*step
xs=np.arange(sx,ex+step*.5,step);zs=np.arange(sz,ez+step*.5,step);W=len(xs);N=len(zs)
X,Z=np.meshgrid(xs,zs)
fx=np.clip((X-x0)/cell,0,w-1.001);fz=np.clip((Z-z0)/cell,0,h-1.001)
ix=fx.astype(np.int32);iz=fz.astype(np.int32);u=fx-ix;v=fz-iz
height=((H[iz,ix]*(1-u)+H[iz,ix+1]*u)*(1-v)+(H[iz+1,ix]*(1-u)+H[iz+1,ix+1]*u)*v)
weighted=np.zeros_like(height);weights=np.zeros_like(height);best=np.full_like(height,24**2)
# Each actual route segment touches only a small local window of the grid.
for r0,r1 in zip(R[:-1],R[1:]):
 if not(np.isfinite(r0).all() and np.isfinite(r1).all()):continue
 dx=float(r1[0]-r0[0]);dz=float(r1[2]-r0[2]);l2=dx*dx+dz*dz
 if l2<.0001:continue
 i0=max(0,math.ceil((min(r0[0],r1[0])-24-sx)/step));i1=min(W,math.floor((max(r0[0],r1[0])+24-sx)/step)+1)
 j0=max(0,math.ceil((min(r0[2],r1[2])-24-sz)/step));j1=min(N,math.floor((max(r0[2],r1[2])+24-sz)/step)+1)
 if i1<=i0 or j1<=j0:continue
 x=X[j0:j1,i0:i1];z=Z[j0:j1,i0:i1]
 t=np.clip(((x-r0[0])*dx+(z-r0[2])*dz)/l2,0,1)
 q=(x-(r0[0]+t*dx))**2+(z-(r0[2]+t*dz))**2
 d=np.sqrt(q);falloff=np.maximum(0,1-d/24)
 weight=math.sqrt(l2)*falloff**2/(1+q/25)
 weighted[j0:j1,i0:i1]+=(r0[1]+t*(r1[1]-r0[1]))*weight
 weights[j0:j1,i0:i1]+=weight
 best[j0:j1,i0:i1]=np.minimum(best[j0:j1,i0:i1],q)
def smooth(t):return t*t*(3-2*t)
roadHeight=np.divide(weighted,weights,out=height.copy(),where=weights>1e-5)
mountain=np.maximum(np.clip((roadHeight-75)/155,0,1),np.clip((Z-350)/750,0,1)*.85)
roadHalf=3.2+(1.95-3.2)*smooth(mountain)
blend=(1-smooth(np.clip((np.sqrt(best)-roadHalf*.70)/(20-roadHalf*.70),0,1)))*(weights>1e-5)
ground=height*(1-blend)+roadHeight*blend
level=np.zeros_like(ground)
lakeStats=[]
for lake in places['lakes']:
 dx=X-lake['x'];dz=Z-lake['z'];c=np.cos(lake['angle']);s=np.sin(lake['angle'])
 u=(dx*c-dz*s)/lake['a'];v=(dx*s+dz*c)/lake['b']
 mask=(u*u+v*v)<1.12**2
 level[mask]=lake['level']
 lakeStats.append({'level':lake['level'],'wet_samples':int(np.count_nonzero(mask&(ground<lake['level']))),'max_depth':float(np.max(lake['level']-ground[mask]))})
signed=level-ground
# Encode negative land depth too: interpolating across the waterline remains
# continuous. Deep ocean saturation begins at 26m; dry land saturates at -6m.
encoded=np.rint(np.clip((signed+6)/32,0,1)*255).astype(np.uint8)
out=a.output/'Assets/Resources/Worlds/coast-depth.bytes';out.parent.mkdir(parents=True,exist_ok=True)
blob=struct.pack('<4sIIffff',b'CWD1',W,N,float(sx),float(sz),float(ex-sx),float(ez-sz))+encoded.tobytes()
out.write_bytes(blob)
restored=encoded.astype(np.float64)/255*32-6
interior=(signed>=-6)&(signed<=26)
err=np.abs(restored[interior]-signed[interior])
assert W<2048 and N<2048 and np.max(err)<=16/255+1e-6 and np.isfinite(ground).all()
sea=(level==0)&(signed>=0)
# Compare bilinear encoded texture with the renderer's two triangles in
# coastal cells. This checks the approximation where the actual surf is seen.
cross=((np.minimum.reduce([signed[:-1,:-1],signed[1:,:-1],signed[:-1,1:],signed[1:,1:]])<=1.5)&
       (np.maximum.reduce([signed[:-1,:-1],signed[1:,:-1],signed[:-1,1:],signed[1:,1:]])>=-.4)&
       (level[:-1,:-1]==0)&(level[1:,:-1]==0)&(level[:-1,1:]==0)&(level[1:,1:]==0))
j,i=np.nonzero(cross)
rng=np.random.default_rng(42);u=rng.random(len(i));v=rng.random(len(i))
a0,b0,c0,d0=signed[j,i],signed[j+1,i],signed[j,i+1],signed[j+1,i+1]
tri=np.where(u+v<=1,a0+(c0-a0)*u+(b0-a0)*v,d0+(b0-d0)*(1-u)+(c0-d0)*(1-v))
a1,b1,c1,d1=restored[j,i],restored[j+1,i],restored[j,i+1],restored[j+1,i+1]
bilinear=(a1*(1-u)+c1*u)*(1-v)+(b1*(1-u)+d1*u)*v
surf_error=np.abs(tri-bilinear)[np.abs(tri)<=2]
sha=lambda b:hashlib.sha256(b).hexdigest()
report={'dimensions':[W,N],'step_m':step,'raw_bytes':len(blob),'r8_texture_bytes':int(encoded.nbytes),'rgba32_fallback_bytes':int(encoded.nbytes*4),
 'map_sha256':sha(raw),'coast_blob_sha256':sha(blob),'signed_depth_error_max_m':float(err.max()),'sea_wet_samples':int(np.count_nonzero(sea)),
 'sea_shallows_under_2m':int(np.count_nonzero(sea&(signed<2))),'sea_shallows_under_6m':int(np.count_nonzero(sea&(signed<6))),
 'sea_deep_over_16m':int(np.count_nonzero(sea&(signed>16))),'shore_interpolation_median_p95_p99_m':[float(t) for t in np.quantile(surf_error,[.50,.95,.99])],'shore_interpolation_test_samples':int(surf_error.size),'lakes':lakeStats,'bounds':[sx,sz,ex,ez]}
(a.output/'COAST-QA.json').write_text(json.dumps(report,indent=2))
print(json.dumps(report,indent=2))
