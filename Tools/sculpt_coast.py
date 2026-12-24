"""Coastal headlands, protected roads and exact original shoreline/underwater DEM."""
from pathlib import Path
import argparse,struct,json,hashlib
import numpy as np
from scipy.spatial import cKDTree
from scipy.ndimage import distance_transform_edt
from PIL import Image,ImageDraw
p=argparse.ArgumentParser();p.add_argument('--source',required=True,type=Path);p.add_argument('--places',required=True,type=Path);p.add_argument('--output',type=Path,default=Path(__file__).resolve().parents[1]);args=p.parse_args()
raw=(args.source/'island.bytes').read_bytes()
assert hashlib.sha1(f'blob {len(raw)}\0'.encode()+raw).hexdigest()=='0b388e23b51a54c2eadf7228681625a3402a856b'
_,w,h,cell,x0,z0,n=struct.unpack_from('<4sIIfffI',raw)
H=np.frombuffer(raw,dtype='<f4',count=w*h,offset=28).reshape(h,w).copy()
R=np.frombuffer(raw,dtype='<f4',count=n*3,offset=28+w*h*4).reshape(n,3)
z,x=np.mgrid[0:h,0:w].astype(np.float64);x=x0+x*cell;z=z0+z*cell
def smooth(a,b,v):
 t=np.clip((v-a)/(b-a),0,1);return t*t*(3-2*t)
pts=R[np.isfinite(R).all(axis=1)]
dist,_=cKDTree(pts[:,[0,2]]).query(np.column_stack([x.ravel(),z.ravel()]));dist=dist.reshape(H.shape)
# Keep all water cells plus their entire neighbouring 20m ring unchanged.
shore_dist=distance_transform_edt(H>2)*cell
mask=smooth(20,65,shore_dist)*smooth(2,7,H)*(1-smooth(88,145,H))*smooth(52,135,dist)
places=json.loads(args.places.read_text())
for poi in places['places']:mask*=smooth(68,145,np.hypot(x-poi['x'],z-poi['z']))
for lake in places['lakes']:
 dd=np.hypot(x-lake['x'],z-lake['z']);mask*=smooth(max(lake['a'],lake['b'])+40,max(lake['a'],lake['b'])+125,dd)
def headland(cx,cz,ax,bz,angle,amp):
 c=np.cos(angle);s=np.sin(angle);u=((x-cx)*c+(z-cz)*s)/ax;v=(-(x-cx)*s+(z-cz)*c)/bz
 r=np.hypot(u,v)
 # Steep seaward shoulders and a rounded, greener top; coherent erosion grooves.
 plateau=1-smooth(.34,1,r)
 flutes=.83+.17*np.cos(u*8.2+v*2.7+.25*np.sin(v*11))
 return amp*plateau*flutes
# Two western headlands separated by the original West Bay and a southwestern
# limestone escarpment near the lighthouse. East coast gets a smaller green bluff.
delta=(headland(-2210,470,180,185,.1,94)+headland(-2255,125,155,135,-.12,78)+
       headland(-1810,-1390,170,205,.36,92)+headland(2195,830,150,155,-.22,72)+
       headland(1900,-1370,145,148,.18,56))*mask
# Preserve original submerged shelf, narrow pale beach and all through roads.
new=(H+delta).astype('<f4');change=new-H
assert np.array_equal(new[H<=2],H[H<=2])
assert np.array_equal(new[shore_dist<=20],H[shore_dist<=20])
assert np.array_equal(new[dist<=52],H[dist<=52])
assert np.all((new>0)==(H>0))
assert np.isfinite(new).all()
out=raw[:28]+new.tobytes()+raw[28+w*h*4:];assert out[28+w*h*4:]==raw[28+w*h*4:]
dst=args.output/'Assets/Resources/Worlds';dst.mkdir(parents=True,exist_ok=True);(dst/'island.bytes').write_bytes(out)
grid=np.asarray(Image.fromarray(new).resize((512,512),Image.Resampling.BILINEAR))
rgb=np.empty((512,512,3),np.float32)
stops=[(-26,(14,42,70)),(-5,(22,114,133)),(0,(67,153,155)),(.1,(223,211,172)),(9,(207,198,150)),(18,(126,146,86)),(55,(65,109,66)),(170,(77,95,71)),(290,(113,128,119)),(440,(220,231,236)),(850,(247,250,252))]
for ch in range(3):rgb[:,:,ch]=np.interp(grid,[s[0] for s in stops],[s[1][ch] for s in stops])
dz,dx=np.gradient(grid);shade=np.clip(1+(dx+dz)*.012,.61,1.31)
img=Image.fromarray(np.uint8(np.clip(rgb*shade[:,:,None],0,255))[::-1]);draw=ImageDraw.Draw(img)
def xy(a,b):return ((a+2800)/5600*511,(2800-b)/5600*511)
paths=[q[np.isfinite(q).all(axis=1)] for q in np.split(R,np.flatnonzero(np.isnan(R[:,0])))]
for q in paths:
 if len(q)>1:draw.line([xy(t[0],t[2]) for t in q],fill=(207,180,126),width=1)
for lake in places['lakes']:
 poly=[]
 for a in np.linspace(0,2*np.pi,48):
  u=np.cos(a)*lake['a'];v=np.sin(a)*lake['b'];c=np.cos(lake['angle']);s=np.sin(lake['angle']);poly.append(xy(lake['x']+u*c+v*s,lake['z']-u*s+v*c))
 draw.polygon(poly,fill=(48,101,124) if lake['level']<100 else (143,190,207))
img.save(dst/'island_minimap.bytes',format='PNG',optimize=True)
report={'changed_grid_samples':int(np.count_nonzero(change)),'max_lift_m':float(change.max()),'water_and_shore_20m_exact':True,'route_near_52m_exact':True,'route_bytes_exact':True,'no_new_islands':True,'old_max_m':float(H.max()),'new_max_m':float(new.max()),'headlands':[]}
for cx,cz in [(-2210,470),(-2255,125),(-1810,-1390),(2195,830),(1900,-1370)]:
 region=(x-cx)**2+(z-cz)**2<160**2
 report['headlands'].append({'xz':[cx,cz],'old_max':round(float(H[region].max()),2),'new_max':round(float(new[region].max()),2),'added_max':round(float(change[region].max()),2)})
(args.output/'COAST-QA.json').write_text(json.dumps(report,indent=2));print(json.dumps(report,indent=2))
