"""Offline integrity and visualization; does not simulate Unity."""
import json, struct, pathlib, hashlib, sys
import numpy as np
root=pathlib.Path(__file__).resolve().parents[1]
folder=root/'Assets/Resources/Worlds'
raw=(folder/'island.bytes').read_bytes()
magic,nx,nz,cell,x0,z0,n=struct.unpack_from('<4sIIfffI',raw)
assert magic==b'AOR1' and nx==nz==561 and cell==10
assert len(raw)==28+4*nx*nz+12*n
h=np.frombuffer(raw,dtype='<f4',count=nx*nz,offset=28).reshape(nz,nx)
r=np.frombuffer(raw,dtype='<f4',count=3*n,offset=28+4*nx*nz).reshape(n,3)
assert np.isfinite(h).all()
sep=np.isnan(r).all(axis=1);assert np.sum(sep)==42
assert np.isfinite(r[~sep]).all()
d=json.loads((folder/'island_places.json').read_text());assert len(d['places'])==15 and len(d['lakes'])==3
assert min(h.flat)<0 and h.max()>300
assert np.all(np.abs(r[~sep][:,[0,2]])<2800)
for p in d['places']:assert abs(p['x'])<=2800 and abs(p['z'])<=2800 and np.isfinite(p['y'])
for l in d['lakes']:assert l['a']>0 and l['b']>0 and np.isfinite(l['level'])
length=0.
for group in np.split(r,np.flatnonzero(sep)):
    g=group[np.isfinite(group).all(axis=1)]
    if len(g)>1:length+=float(np.linalg.norm(np.diff(g[:,[0,2]],axis=0),axis=1).sum())
report=dict(check='Offline data integrity PASS (not Unity runtime)',grid=[nx,nz],sample_spacing_m=cell,world_extent_m=[(nx-1)*cell,(nz-1)*cell],min_height_m=float(h.min()),max_height_m=float(h.max()),trail_count=int(sep.sum()),trail_vertices=int((~sep).sum()),trail_length_km=length/1000,points_of_interest=len(d['places']),lakes=len(d['lakes']),sha256=hashlib.sha256(raw).hexdigest())
for f in ['CruiserMid.fbx','CruiserLow.fbx']:
    p=root/'Assets/Resources/CarModels'/f
    assert p.read_bytes().startswith(b'Kaydara FBX Binary')
    report[f]=dict(bytes=p.stat().st_size,sha256=hashlib.sha256(p.read_bytes()).hexdigest())
print(json.dumps(report,indent=2))
(root/'Test-Report.json').write_text(json.dumps(report,indent=2))
if '--preview' in sys.argv:
    import matplotlib
    matplotlib.use('Agg')
    import matplotlib.pyplot as plt
    from matplotlib.colors import LinearSegmentedColormap, LightSource
    from matplotlib.lines import Line2D
    cmap=LinearSegmentedColormap.from_list('island',[(0,'#142f40'),(.045,'#22586e'),(.06,'#d3c29e'),(.10,'#72844f'),(.24,'#405d3a'),(.45,'#575f54'),(.65,'#a5a9ab'),(1,'#f5f9ff')])
    fig,ax=plt.subplots(figsize=(10,10),dpi=145,facecolor='#13242b')
    rgb=LightSource(azdeg=315,altdeg=45).shade(h,cmap=cmap,vert_exag=1,dx=cell,dy=cell,blend_mode='soft')
    ax.imshow(rgb,extent=(x0,x0+nx*cell,z0,z0+nz*cell),origin='lower')
    for g in np.split(r,np.flatnonzero(sep)):
        if len(g)>1:ax.plot(g[:,0],g[:,2],color='#ffd98b',lw=.8,alpha=.90)
    for i,p in enumerate(d['places']):ax.scatter(p['x'],p['z'],s=90,color='#133e4d',edgecolors='#fff6c8',linewidths=1.4,zorder=4);ax.text(p['x'],p['z'],str(i+1),color='white',fontsize=7,ha='center',va='center',zorder=5,fontweight='bold')
    for lake in d['lakes']:
        theta=np.linspace(0,2*np.pi,70);u=np.cos(theta)*lake['a'];v=np.sin(theta)*lake['b'];c=np.cos(lake['angle']);s=np.sin(lake['angle']);ax.fill(lake['x']+u*c+v*s,lake['z']-u*s+v*c,color='#2a687e',alpha=.95)
    ax.text(-2600,2520,'N ↑',color='white',size=13,fontweight='bold')
    ax.plot([-2600,-1600],[-2550,-2550],color='white',lw=3);ax.text(-2100,-2440,'1 km',ha='center',color='white',size=10)
    ax.set(xticks=[],yticks=[]);ax.set_xlim(-2800,2800);ax.set_ylim(-2800,2800)
    fig.text(.08,.95,'AMIRI OFFROAD',size=25,weight='bold',color='white');fig.text(.08,.92,'ISLAND  /  ORIGINAL TERRAIN DATA',size=12,color='#f7c46e')
    fig.text(.08,.055,f'5.6 × 5.6 km sample area    •    15 landmarks    •    42 trails    •    3 lakes',color='white',size=12)
    fig.text(.08,.03,'Offline elevation preview — not a Unity screenshot or performance test.',color='#b0c9cf',size=10)
    fig.subplots_adjust(left=.07,right=.93,bottom=.09,top=.9);out=root.parent/'Amiri-Offroad-Island-Map.png';fig.savefig(out,facecolor=fig.get_facecolor())
