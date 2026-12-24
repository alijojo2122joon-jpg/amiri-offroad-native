"""Lossless conversion of the original game's regional geographical assets.
Source attribution: original maps: SRTM / AWS Terrain Tiles, OpenStreetMap
contributors (ODbL), Microsoft building footprints where supplied.
No external downloads. No map points invented.
"""
from pathlib import Path
import base64, gzip, io, json, math, struct, hashlib
import numpy as np
from PIL import Image
ROOT=Path(__file__).resolve().parents[2]
OUT=ROOT/'stage6-regional-maps/Assets/Resources/Worlds'
def rgba(s):return np.array(Image.open(io.BytesIO(base64.b64decode(s.split(',',1)[1]))).convert('RGB'))
def routes(r):
 p=np.cumsum(np.array([[r['x0'],r['h0'],r['z0']]]+list(zip(r['dx'],r['dh'],r['dz'])),dtype=np.int64),axis=0)/10.
 paved=np.zeros(len(p),dtype=np.uint8)
 for a,b in r.get('pav',[]): paved[a:b+1]=1
 q=np.empty((len(p)*2-1,3));q[::2]=p;q[1::2]=(p[:-1]+p[1:])/2
 pv=np.empty(len(q),dtype=np.uint8);pv[::2]=paved;pv[1::2]=paved[:-1]&paved[1:]
 return q,pv
def convert(name):
 source=ROOT/'original/maps'/f'{name}.json';d=json.loads(source.read_text())
 track=[routes(d[k]) for k in ('route','route2') if k in d]
 origin=track[0][0][0].copy()
 w=io.BytesIO()
 def put(fmt,*x):w.write(struct.pack('<'+fmt,*x))
 def s(x):
  b=x.encode('utf8');put('H',len(b));w.write(b)
 def grid(key,kind,base=False):
  o=d if base else d.get(key)
  if o is None:put('B',0);return
  put('B',1);g=rgba(o['dem' if base else 'img']);nx,nz=o['nx'],o['nz']
  assert g.shape==(nz,nx,3)
  cx=o.get('cx',o.get('c',o.get('cell')));cz=o.get('cz',cx)
  put('IIffff',nx,nz,o['x0']-origin[0],o['z0']-origin[2],cx,cz)
  if kind=='height':
   h=(g[:,:,0].astype(np.uint16)*256+g[:,:,1]).astype('<u2')
   # Preserve exact integer sample; wide grid is metres, DEM is decimetres.
   put('ff',1 if key=='wide' else .1,1000-d['eb']-origin[1]);w.write(h.tobytes())
  elif kind=='lake':
   w.write((g[:,:,0].astype(np.int16)-128).astype(np.int8).tobytes())
   ids=np.floor(g[:,:,1]/30.+.5).astype(np.uint8);assert ids.max()<=len(d['lakes']);w.write(ids.tobytes())
  else:w.write(g.tobytes())
 w.write(b'AOR2');s(name);put('fffff',float(origin[0]),float(origin[1]),float(origin[2]),float(d.get('sn',1450)-origin[1]),float(d.get('rel',1)))
 grid('dem','height',True);grid('fdem','height');grid('wide','height');grid('drape','rgb');grid('fdrape','rgb');grid('lg','lake')
 put('I',len(track));lengths=[];counts=[]
 for p,pv in track:
  p=p-origin;put('I',len(p));w.write(p.astype('<f4').tobytes());w.write(pv.tobytes())
  lengths.append(float(np.linalg.norm(np.diff(p[:,[0,2]],axis=0),axis=1).sum()/1000));counts.append(len(p))
 put('I',len(d['houses']))
 for x,z,a,b,y,k in d['houses']:put('fffffB',x/10-origin[0],z/10-origin[2],a/10,b/10,y/1000,k)
 put('I',len(d['poi']))
 for p in d['poi']:s(p['n']);s(p['en']);s(p['k']);put('ff',p['x']-origin[0],p['z']-origin[2])
 put('I',len(d.get('riv',[])))
 for river in d.get('riv',[]):
  width,channel=(58,4) if river['w']>=30 else (river['w'],river['c'])
  put('ffI',width,channel,len(river['x']))
  p=np.array([river['x'],river['h'],river['z']]).T-origin
  w.write(p.astype('<f4').tobytes())
 put('I',len(d.get('bridges',[])))
 for a,b in d.get('bridges',[]):put('II',a,b)
 put('I',len(d.get('lakes',[])))
 for l in d.get('lakes',[]):s(l['n']);s(l['en']);put('ff',l['lv']-origin[1],l['ha'])
 put('I',len(d.get('falls',[])))
 for x,z,dx,dz,i in d.get('falls',[]):put('ffffI',x-origin[0],z-origin[2],dx,dz,i)
 put('I',len(d.get('boats',[])))
 for x,z in d.get('boats',[]):put('ff',x-origin[0],z-origin[2])
 data=w.getvalue();gzipdata=gzip.compress(data,compresslevel=9,mtime=0)
 p=OUT/f'{name}_regional.bytes';p.write_bytes(gzipdata)
 assert gzip.decompress(gzipdata)==data
 return dict(map=name,sourceSha256=hashlib.sha256(source.read_bytes()).hexdigest(),outputSha256=hashlib.sha256(gzipdata).hexdigest(),bytes=len(gzipdata),rawBytes=len(data),origin=origin.tolist(),routeSamples=counts,lengthsKm=lengths,houseCount=len(d['houses']),poiCount=len(d['poi']),riverCount=len(d.get('riv',[])),bridgeCount=len(d.get('bridges',[])),lakeCount=len(d.get('lakes',[])),drape='drape' in d,fineDrape='fdrape' in d,wideElevation='wide' in d)
if __name__=='__main__':
 results=[convert(n) for n in ('dayk','bamir')]
 print(json.dumps(results,indent=2))
 (OUT.parent.parent.parent/'Regional-Data-QA.json').write_text(json.dumps(results,indent=2)+'\n')
