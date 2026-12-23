"""Create compact road graph and minimap from original island data. No online service."""
from pathlib import Path
import struct,json,math,heapq
import numpy as np
from PIL import Image,ImageDraw
root=Path(__file__).resolve().parents[1];d=root/'Assets/Resources/Worlds'
raw=(d/'island.bytes').read_bytes()
magic,nx,nz,cell,x0,z0,count=struct.unpack_from('<4sIIfffI',raw)
h=np.frombuffer(raw,dtype='<f4',count=nx*nz,offset=28).reshape(nz,nx)
r=np.frombuffer(raw,dtype='<f4',offset=28+nx*nz*4).reshape(count,3)
paths=[p[np.isfinite(p).all(axis=1)] for p in np.split(r,np.flatnonzero(np.isnan(r[:,0])))]
paths=[p for p in paths if len(p)>1]
nodes=[];edges=set();ids=[];buckets={}
for trail,p in enumerate(paths):
 inds=sorted(set([*range(0,len(p),4),len(p)-1]));these=[]
 for i in inds:
  a=p[i];n=len(nodes);nodes.append(a);these.append(n);ids.append(trail)
  key=(math.floor(a[0]/12),math.floor(a[2]/12))
  for dx in [-1,0,1]:
   for dz in [-1,0,1]:
    for j in buckets.get((key[0]+dx,key[1]+dz),[]):
     b=nodes[j]
     if ids[j]!=trail and np.linalg.norm(a[[0,2]]-b[[0,2]])<=11 and abs(a[1]-b[1])<=3:edges.add((j,n))
  buckets.setdefault(key,[]).append(n)
 for a,b in zip(these,these[1:]):edges.add((a,b))
nodes=np.array(nodes,np.float32);adj=[[] for _ in nodes]
for a,b in edges:
 l=float(np.linalg.norm(nodes[a,[0,2]]-nodes[b,[0,2]]))
 adj[a].append((b,l));adj[b].append((a,l))
places=json.loads((d/'island_places.json').read_text())['places']
poi_ids=[int(np.argmin(np.sum((nodes[:,[0,2]]-[p['x'],p['z']])**2,axis=1))) for p in places]
dist=[math.inf]*len(nodes);dist[poi_ids[0]]=0;q=[(0,poi_ids[0])]
while q:
 cost,i=heapq.heappop(q)
 if cost!=dist[i]:continue
 for j,w in adj[i]:
  c=cost+w
  if c<dist[j]:dist[j]=c;heapq.heappush(q,(c,j))
assert all(math.isfinite(dist[i]) for i in poi_ids), 'Not all landmarks are connected'
with (d/'island_navigation.bytes').open('wb') as f:
 f.write(struct.pack('<4sII',b'AON1',len(nodes),len(edges)))
 f.write(nodes[:,[0,2]].astype('<f4').tobytes())
 for a,b in sorted(edges): f.write(struct.pack('<II',a,b))
# relief colors are derived from the same height samples, with true water levels.
grid=np.asarray(Image.fromarray(h).resize((512,512),Image.Resampling.BILINEAR))
frac=np.clip((grid+26)/400,0,1);rgb=np.empty((512,512,3),np.float32)
stops=[(-26,(20,54,77)),(0,(53,100,117)),(.1,(177,161,111)),(18,(137,150,88)),(55,(77,117,70)),(170,(91,107,74)),(290,(132,140,128)),(440,(231,236,239)),(700,(247,250,252))]
for ch in range(3):rgb[:,:,ch]=np.interp(grid,[s[0] for s in stops],[s[1][ch] for s in stops])
dz,dx=np.gradient(grid);shade=np.clip(1+(dx+dz)*.012,.66,1.3);rgb=np.uint8(np.clip(rgb*shade[:,:,None],0,255))
img=Image.fromarray(rgb[::-1]);draw=ImageDraw.Draw(img)
def xy(a,b): return ((a+2800)/5600*511,(2800-b)/5600*511)
for p in paths:
 draw.line([xy(t[0],t[2]) for t in p],fill=(207,180,126),width=1)
for lake in json.loads((d/'island_places.json').read_text())['lakes']:
 pts=[]
 for a in np.linspace(0,2*np.pi,48):
  u=np.cos(a)*lake['a'];v=np.sin(a)*lake['b'];c=np.cos(lake['angle']);s=np.sin(lake['angle']);pts.append(xy(lake['x']+u*c+v*s,lake['z']-u*s+v*c))
 draw.polygon(pts,fill=(48,101,124) if lake['level']<100 else (143,190,207))
img.save(d/'island_minimap.bytes',format='PNG',optimize=True)
report={'nodes':len(nodes),'edges':len(edges),'reachable_landmarks':sum(math.isfinite(dist[i]) for i in poi_ids),'route_from_camp_m':[round(dist[i]) for i in poi_ids]}
(root/'Navigation-Test.json').write_text(json.dumps(report,indent=2));print(report)
