"""Sculpt layered forest ridges and gullies on the verified tropical island DEM.
No route or water topology changes; route, waterfall and shoreline protected."""
from pathlib import Path
import argparse,struct,json,hashlib
import numpy as np
from scipy.spatial import cKDTree
from PIL import Image,ImageDraw
parser=argparse.ArgumentParser();parser.add_argument('--source',required=True,type=Path);parser.add_argument('--places',required=True,type=Path);parser.add_argument('--output',type=Path,default=Path(__file__).resolve().parents[1]);args=parser.parse_args()
raw=args.source.read_bytes()
assert hashlib.sha1(f'blob {len(raw)}\0'.encode()+raw).hexdigest()=='a54b23660ad38ba8dc46f30337124e2a635260c1'
_,w,h,cell,x0,z0,n=struct.unpack_from('<4sIIfffI',raw)
H=np.frombuffer(raw,dtype='<f4',count=w*h,offset=28).reshape(h,w).copy()
R=np.frombuffer(raw,dtype='<f4',count=n*3,offset=28+w*h*4).reshape(n,3)
z,x=np.mgrid[0:h,0:w].astype(np.float64);x=x0+x*cell;z=z0+z*cell
def S(a,b,v):
 t=np.clip((v-a)/(b-a),0,1);return t*t*(3-2*t)
pts=R[np.isfinite(R).all(axis=1)]
dist,_=cKDTree(pts[:,[0,2]]).query(np.column_stack([x.ravel(),z.ravel()]));dist=dist.reshape(H.shape)
# Forest remains a real hilly landform behind/around the pre-existing routes.
# Keep 32m road margin exact; all 3m/6m drivable probes and 20m road blending unmodified.
mask=S(32,95,dist)*S(20,38,H)*(1-S(205,245,H))*S(-100,80,z)*(1-S(925,1090,z))
places=json.loads(args.places.read_text())
for p in places['places']:mask*=S(65,138,np.hypot(x-p['x'],z-p['z']))
for l in places['lakes']:
 mask*=S(max(l['a'],l['b'])+75,max(l['a'],l['b'])+155,np.hypot(x-l['x'],z-l['z']))
# Preserve whole Dark Forest cascade and its immediate stream corridor.
# The broad exclusion ensures exact geometry on the existing fall.
reserve=(x>=-690)&(x<=-325)&(z>=565)&(z<=1000)
# smooth padding around rectangle so valley doesn't create sudden boundary walls
exclude=np.maximum(np.maximum(-690-x,x+325),np.maximum(565-z,z-1000))
mask*=S(0,70,exclude)
def hill(cx,cz,ax,bz,angle,amp):
 c,s=np.cos(angle),np.sin(angle)
 u=((x-cx)*c+(z-cz)*s)/ax;v=(-(x-cx)*s+(z-cz)*c)/bz
 r=np.hypot(u,v)
 slope=(1-S(.20,1,r))
 # long, naturally nonuniform spurs with flatter canopy-bearing top
 return amp*slope*(.92+.08*np.cos(v*7.3+u*4))
def gully(cx,cz,ax,bz,angle,amp):
 c,s=np.cos(angle),np.sin(angle)
 u=((x-cx)*c+(z-cz)*s)/ax;v=(-(x-cx)*s+(z-cz)*c)/bz
 return -amp*(1-S(.05,1,np.hypot(u,v)))
# Interlocking ridges surround the route, not solid barriers across it.
d=(hill(-245,370,145,245,-.3,64)+hill(-720,495,175,205,.35,58)
  +hill(-970,520,205,155,.4,45)+hill(-190,650,130,190,-.55,44)
  +hill(380,570,180,150,.32,55)+hill(645,740,170,210,-.2,62)
  +hill(65,820,155,165,.1,39)+hill(-800,750,170,140,-.4,48)
  +gully(-160,530,155,65,.2,31)+gully(125,445,205,82,-.4,24)
  +gully(-960,680,130,85,.3,17)+gully(425,850,150,65,.6,19))*mask
# No new water or shore changes; valley bottoms remain at least 12m asl.
d=np.maximum(d,12-H);d[mask==0]=0
new=(H+d).astype('<f4')
change=new-H
assert np.isfinite(new).all()
assert np.array_equal(new[dist<=32],H[dist<=32])
assert np.array_equal(new[reserve],H[reserve])
assert np.array_equal(new[H<=20],H[H<=20])
assert np.array_equal(new[H>=245],H[H>=245])
assert np.array_equal((new>0),(H>0))
out=raw[:28]+new.tobytes()+raw[28+w*h*4:];assert out[28+w*h*4:]==raw[28+w*h*4:]
dst=args.output/'Assets/Resources/Worlds';dst.mkdir(parents=True,exist_ok=True);(dst/'island.bytes').write_bytes(out)
# regenerate relief minimap, preserve all original road pixels and lake polygons
grid=np.asarray(Image.fromarray(new).resize((512,512),Image.Resampling.BILINEAR))
rgb=np.empty((512,512,3),np.float32)
stops=[(-26,(14,42,70)),(-5,(22,114,133)),(0,(67,153,155)),(.1,(223,211,172)),(9,(207,198,150)),(18,(126,146,86)),(55,(65,109,66)),(170,(77,95,71)),(290,(113,128,119)),(440,(220,231,236)),(850,(247,250,252))]
for ch in range(3):rgb[:,:,ch]=np.interp(grid,[s[0] for s in stops],[s[1][ch] for s in stops])
dz,dx=np.gradient(grid);shade=np.clip(1+(dx+dz)*.012,.61,1.31)
im=Image.fromarray(np.uint8(np.clip(rgb*shade[:,:,None],0,255))[::-1]);draw=ImageDraw.Draw(im)
def xy(a,b):return ((a+2800)/5600*511,(2800-b)/5600*511)
paths=[q[np.isfinite(q).all(axis=1)] for q in np.split(R,np.flatnonzero(np.isnan(R[:,0])))]
for q in paths:
 if len(q)>1:draw.line([xy(t[0],t[2]) for t in q],fill=(207,180,126),width=1)
for lake in places['lakes']:
 poly=[]
 for a in np.linspace(0,2*np.pi,48):
  u=np.cos(a)*lake['a'];v=np.sin(a)*lake['b'];c=np.cos(lake['angle']);s=np.sin(lake['angle']);poly.append(xy(lake['x']+u*c+v*s,lake['z']-u*s+v*c))
 draw.polygon(poly,fill=(48,101,124) if lake['level']<100 else (143,190,207))
im.save(dst/'island_minimap.bytes',format='PNG',optimize=True)
report={'changed_samples':int(np.count_nonzero(change)),'max_lift_m':float(change.max()),'max_cut_m':float(change.min()),'min_modified_height':float(new[change!=0].min()),'route_32m_exact':True,'water_and_high_mountains_exact':True,'waterfall_reserve_exact':True,'route_bytes_exact':True,'new_island':False,'forest_ridges':8,'forest_gullies':4}
(args.output/'FOREST-LANDFORM-QA.json').write_text(json.dumps(report,indent=2));print(json.dumps(report,indent=2))
