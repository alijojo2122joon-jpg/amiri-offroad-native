"""Independent byte-level roundtrip audit against every original geographical dataset."""
from pathlib import Path
import gzip,struct,json,base64,io,math
import numpy as np
from PIL import Image
ROOT=Path(__file__).resolve().parents[2]; STAGE=ROOT/'stage6-regional-maps';DEST=STAGE/'Assets/Resources/Worlds'
def verify(name):
 d=json.loads((ROOT/'original/maps'/f'{name}.json').read_text());b=gzip.decompress((DEST/f'{name}_regional.bytes').read_bytes());f=io.BytesIO(b)
 def read(fmt):
  n=struct.calcsize('<'+fmt);return struct.unpack('<'+fmt,f.read(n))
 def str2():return f.read(read('H')[0]).decode()
 def arr(dtype,n):return np.frombuffer(f.read(np.dtype(dtype).itemsize*n),dtype)
 def img(s):return np.array(Image.open(io.BytesIO(base64.b64decode(s.split(',',1)[1]))).convert('RGB'))
 assert f.read(4)==b'AOR2' and str2()==name
 origin=np.array(read('fff'));snow,rel=read('ff');assert np.allclose(origin,np.array([d['route'][k] for k in ['x0','h0','z0']])/10,atol=.01)
 grids={}
 for key,typ in [('dem','h'),('fdem','h'),('wide','h'),('drape','c'),('fdrape','c'),('lg','l')]:
  present=read('B')[0];o=d if key=='dem' else d.get(key);assert bool(present)==bool(o)
  if not present:continue
  nx,nz,x,z,cx,cz=read('IIffff');assert (nx,nz)==(o['nx'],o['nz']);assert abs(x+origin[0]-o['x0'])<.02 and abs(z+origin[2]-o['z0'])<.02
  src=img(o['dem' if key=='dem' else 'img'])
  if typ=='h':
   scale,offset=read('ff');packed=arr('<u2',nx*nz).reshape(nz,nx)
   assert np.array_equal(packed,src[:,:,0].astype('u2')*256+src[:,:,1])
   assert abs(scale-(1 if key=='wide' else .1))<1e-6
   grids[key]=(nx,nz,x,z,cx,cz,packed*scale+offset)
  elif typ=='c':assert np.array_equal(arr('u1',nx*nz*3).reshape(nz,nx,3),src)
  else:
   assert np.array_equal(arr('i1',nx*nz).reshape(nz,nx),src[:,:,0].astype('i2')-128)
   assert np.array_equal(arr('u1',nx*nz).reshape(nz,nx),np.floor(src[:,:,1]/30+.5))
 tracks=[]
 assert read('I')[0]==len([k for k in ('route','route2') if k in d])
 for key in ('route','route2'):
  if key not in d:continue
  t=d[key];n=read('I')[0];assert n==2*len(t['dx'])+1
  p=arr('<f4',n*3).reshape(n,3);pv=arr('u1',n)
  original=(np.cumsum(np.array([[t['x0'],t['h0'],t['z0']]]+list(zip(t['dx'],t['dh'],t['dz']))),axis=0)/10)-origin
  assert np.max(np.abs(p[::2]-original))<.02;assert np.max(np.abs(p[1::2]-(original[1:]+original[:-1])/2))<.02
  flags=np.zeros((n+1)//2,dtype='u1')
  for a,e in t.get('pav',[]):flags[a:e+1]=1
  assert np.array_equal(pv[::2],flags) and np.array_equal(pv[1::2],flags[:-1]&flags[1:])
  tracks.append(p)
 assert read('I')[0]==len(d['houses'])
 for x,z,w,h,a,k in d['houses']:
  xx,zz,ww,hh,aa,kk=read('fffffB');assert abs(xx+origin[0]-x/10)<.02 and abs(zz+origin[2]-z/10)<.02 and abs(ww-w/10)<.001 and abs(hh-h/10)<.001 and abs(aa-a/1000)<.00001 and kk==k
 assert read('I')[0]==len(d['poi'])
 for p in d['poi']:
  assert (str2(),str2(),str2())==(p['n'],p['en'],p['k']);x,z=read('ff');assert abs(x+origin[0]-p['x'])<.02 and abs(z+origin[2]-p['z'])<.02
 assert read('I')[0]==len(d.get('riv',[]))
 for v in d.get('riv',[]):
  w,c,n=read('ffI');assert n==len(v['x']);p=arr('<f4',n*3).reshape(n,3);assert np.max(np.abs(p+origin-np.array([v['x'],v['h'],v['z']]).T))<.03
 assert read('I')[0]==len(d.get('bridges',[]))
 for a,z in d.get('bridges',[]):assert read('II')==(a,z)
 assert read('I')[0]==len(d.get('lakes',[]))
 for l in d.get('lakes',[]):assert (str2(),str2())==(l['n'],l['en']);lv,ha=read('ff');assert abs(lv+origin[1]-l['lv'])<.01 and abs(ha-l['ha'])<.01
 assert read('I')[0]==len(d.get('falls',[]))
 for x,z,dx,dz,i in d.get('falls',[]):a=read('ffffI');assert np.allclose(a[:4],[x-origin[0],z-origin[2],dx,dz],atol=.02) and a[4]==i
 assert read('I')[0]==len(d.get('boats',[]))
 for x,z in d.get('boats',[]):assert np.allclose(read('ff'),[x-origin[0],z-origin[2]],atol=.02)
 assert not f.read()
 print(name,'PASS: exact grids, all road samples and paving flags, houses, waterways, POI, lake mask, features')
 return grids,tracks,origin
if __name__=='__main__':
 for n in ['dayk','bamir']:verify(n)
