"""Re-sculpt the original island DEM, keeping every actual route, POI, lake and shoreline intact.
Reference-inspired compact ridge profiles; no third-party imagery. Offline generation only."""
import struct, json, hashlib, argparse
import numpy as np
from pathlib import Path
from scipy.spatial import cKDTree
from scipy.ndimage import gaussian_filter
from PIL import Image,ImageDraw
parser=argparse.ArgumentParser();parser.add_argument('--source',required=True,type=Path,help='Directory holding the untouched original Worlds files');parser.add_argument('--output',type=Path,default=Path(__file__).resolve().parents[1]);args=parser.parse_args()
root=args.output;src=args.source;dst=root/'Assets/Resources/Worlds';dst.mkdir(parents=True,exist_ok=True)
raw=(src/'island.bytes').read_bytes()
assert hashlib.sha1(f'blob {len(raw)}\0'.encode()+raw).hexdigest()=='0d009129c165b240f807829edeb0cf0dace1e48d', 'Expected unmodified original source map'
magic,w,h,cell,x0,z0,n=struct.unpack_from('<4sIIfffI',raw)
H=np.frombuffer(raw,dtype='<f4',count=w*h,offset=28).reshape(h,w).copy()
R=np.frombuffer(raw,dtype='<f4',count=n*3,offset=28+w*h*4).reshape(n,3)
z,x=np.mgrid[0:h,0:w].astype(np.float64);x=x0+x*cell;z=z0+z*cell
def smooth(a,b,v):
 t=np.clip((v-a)/(b-a),0,1);return t*t*(3-2*t)
pts=R[np.isfinite(R).all(axis=1)]
dist,_=cKDTree(pts[:,[0,2]]).query(np.column_stack([x.ravel(),z.ravel()]));dist=dist.reshape(H.shape)
# All shared road grid and interpolation probes protected. Existing narrow
# roadway is not changed by skyline sculpt; no sudden surface discontinuity.
mask=smooth(72,200,dist)*smooth(175,300,H)*smooth(960,1300,z)
places=json.loads((src/'island_places.json').read_text())
for p in places['places']:mask*=smooth(85,180,np.hypot(x-p['x'],z-p['z']))
for l in places['lakes']:
 dx=x-l['x'];dz=z-l['z']
 d=np.sqrt((dx*np.cos(l['angle'])-dz*np.sin(l['angle']))**2/l['a']**2+(dx*np.sin(l['angle'])+dz*np.cos(l['angle']))**2/l['b']**2)
 mask*=smooth(1.45,2.4,d)
# Explicit waterfall reserve is unchanged irrespective of later modifications.
mask[(x>=-550)&(x<=-420)&(z>=690)&(z<=840)]=0
def ridge(cx,cz,ax,bz,angle,amp):
 c=np.cos(angle);s=np.sin(angle);u=((x-cx)*c+(z-cz)*s)/ax;v=(-(x-cx)*s+(z-cz)*c)/bz
 r=np.hypot(u,v)
 # Compact sharp head with smooth taper toward the surrounding hillside.
 body=np.maximum(0,1-r)**1.55
 az=np.arctan2(v,u)
 # A few irregular radial ridges/furrows, vanish at summit and outer rim.
 flutes=(.5+.5*np.cos(az*5 + .55*np.sin(az*3)))**2
 return amp*body*(1-.18*flutes*np.sin(np.pi*np.clip(r,0,1)))
relief=ridge(340,1600,295,205,.36,205)+ridge(200,1760,220,145,-.63,133)+ridge(550,1590,260,150,.60,123)+ridge(690,1770,215,145,-.36,88)
# Reinforce natural flanks and cut broad mountain gullies. No terrain grain
# smaller than the source grid; physically smooth and cheap in Unity.
detail=H-gaussian_filter(H,3.8)
relief+=np.clip(detail*.40,-22,27)
relief-=28*np.exp(-(((x-500)+(z-1590)*.62)/70)**2-((z-1510)/190)**2)
new=(H+relief*mask).astype('<f4')
delta=new-H
assert np.isfinite(new).all()
assert np.array_equal(new[dist<=72],H[dist<=72])
assert np.array_equal(new[H<=175],H[H<=175])
assert np.all(new[H<=0]==H[H<=0])
assert np.array_equal(new[(x>=-550)&(x<=-420)&(z>=690)&(z<=840)],H[(x>=-550)&(x<=-420)&(z>=690)&(z<=840)])
assert np.max(new)<950 and np.max(new)>800
out=raw[:28]+new.tobytes()+raw[28+w*h*4:]
(dst/'island.bytes').write_bytes(out)
assert out[28+w*h*4:]==raw[28+w*h*4:]
# Regenerate relief map with same original road line, water polygons and coordinates.
grid=np.asarray(Image.fromarray(new).resize((512,512),Image.Resampling.BILINEAR))
rgb=np.empty((512,512,3),np.float32)
stops=[(-26,(16,44,65)),(0,(47,91,110)),(.1,(177,161,111)),(18,(126,146,86)),(55,(65,109,66)),(170,(77,95,71)),(290,(113,128,119)),(440,(220,231,236)),(850,(247,250,252))]
for ch in range(3):rgb[:,:,ch]=np.interp(grid,[s[0] for s in stops],[s[1][ch] for s in stops])
dz,dx=np.gradient(grid);shade=np.clip(1+(dx+dz)*.012,.61,1.31)
img=Image.fromarray(np.uint8(np.clip(rgb*shade[:,:,None],0,255))[::-1]);draw=ImageDraw.Draw(img)
def xy(a,b):return ((a+2800)/5600*511,(2800-b)/5600*511)
paths=[p[np.isfinite(p).all(axis=1)] for p in np.split(R,np.flatnonzero(np.isnan(R[:,0])))]
for p in paths:
 if len(p)>1:draw.line([xy(t[0],t[2]) for t in p],fill=(207,180,126),width=1)
for lake in places['lakes']:
 poly=[]
 for a in np.linspace(0,2*np.pi,48):
  u=np.cos(a)*lake['a'];v=np.sin(a)*lake['b'];c=np.cos(lake['angle']);s=np.sin(lake['angle']);poly.append(xy(lake['x']+u*c+v*s,lake['z']-u*s+v*c))
 draw.polygon(poly,fill=(48,101,124) if lake['level']<100 else (143,190,207))
img.save(dst/'island_minimap.bytes',format='PNG',optimize=True)
report={'old_max_m':float(H.max()),'new_max_m':float(new.max()),'max_delta_m':float(delta.max()),'min_delta_m':float(delta.min()),'changed_grid_samples':int(np.count_nonzero(delta)),'all_grid_samples':int(H.size),'max_delta_within_route_72m':float(np.abs(delta[dist<=72]).max()),'route_bytes_identical':True,'shoreline_unchanged':True,'waterfall_reserve_unchanged':True,'landmarks':len(places['places']),'lakes':len(places['lakes'])}
(root/'SCULPT-QA.json').write_text(json.dumps(report,indent=2));print(json.dumps(report,indent=2))
