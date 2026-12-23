const clamp=(v,a,b)=>v<a?a:v>b?b:v;
const sstep=(a,b,x)=>{const t=clamp((x-a)/(b-a),0,1);return t*t*(3-2*t);};
const lerp=(a,b,t)=>a+(b-a)*t;
const SEED=1337;
function hash2(i,j){let h=(Math.imul(i|0,374761393)+Math.imul(j|0,668265263)+SEED)|0;h=Math.imul(h^(h>>>13),1274126177);h^=h>>>16;return (h>>>0)/4294967296;}
function vnoise(x,z){const xi=Math.floor(x),zi=Math.floor(z);const fx=x-xi,fz=z-zi;const u=fx*fx*(3-2*fx),w=fz*fz*(3-2*fz);const a=hash2(xi,zi),b=hash2(xi+1,zi),c=hash2(xi,zi+1),d=hash2(xi+1,zi+1);return a+(b-a)*u+(c-a)*w+(a-b-c+d)*u*w;}
function fbm(x,z,o){let s=0,amp=1,f=1,t=0;for(let i=0;i<o;i++){s+=amp*vnoise(x*f+i*17.1,z*f-i*9.3);t+=amp;amp*=0.5;f*=2.03;}return s/t;}
function gradeProf(a,step,g){const n=a.length,b=new Float32Array(n);for(let i=0;i<n;i++){let s=0,c=0;for(let j=Math.max(0,i-6);j<=Math.min(n-1,i+6);j++){s+=a[j];c++;}b[i]=s/c;}
  b[0]=a[0];const M=i=>g*(Array.isArray(step)||step.length?step[i]:step);for(let it=0;it<4;it++){for(let i=1;i<n;i++)b[i]=clamp(b[i],b[i-1]-M(i-1),b[i-1]+M(i-1));for(let i=n-2;i>=0;i--)b[i]=clamp(b[i],b[i+1]-M(i),b[i+1]+M(i));}return b;}
let FW=null,FMAP="island";const RMAP=()=>false, tr_=s=>s, CABINS=[];function freeBuildScene(){};
let FX=40000,FZ=-20000,FR=2600,FG=20;const FCELL=32;
// the island's lands from south to north follow the road's own lands, so trees, ground colour and snow come with them
const VZA=[[-3400,136000],[-1050,123700],[-850,122300],[700,94200],[900,92300],[3400,80000]];
function VZ(z){if(RMAP(FMAP))return DK.vz;const v=z-FZ;if(v<=VZA[0][0])return VZA[0][1];for(let i=1;i<VZA.length;i++)if(v<=VZA[i][0]){const a=VZA[i-1],b=VZA[i];return a[1]+(b[1]-a[1])*(v-a[0])/(b[0]-a[0]);}return VZA[VZA.length-1][1];}
function freeRaw(x,z){if(RMAP(FMAP))return dkH(x,z);const u=x-FX,v=z-FZ,r=Math.sqrt(u*u+v*v);
  const cr=r+560*(fbm(u*0.0007+3,v*0.0007-5,3)-0.5),land=sstep(FR+80,FR-560,cr);if(land<=0)return -26;
  const hills=fbm(u*0.0026+11,v*0.0026+4,4),rid=1-Math.abs(2*fbm(u*0.0042-7,v*0.0042+2,4)-1),north=sstep(-200,1300,v);
  // the northern range: higher, with knife-edged ridges (the ridge noise squared makes the crests sharp)
  const mu=(u-250)/1100,mv=(v-1650)/650,mtn=470*Math.exp(-(mu*mu+mv*mv))*(0.5+0.7*rid*rid);
  const cu=(u+150)/620,cv=(v+150)/620,hill=130*Math.exp(-(cu*cu+cv*cv));
  const eu=(u-1700)/480,ev=(v-250)/760,east=95*Math.exp(-(eu*eu+ev*ev))*(0.35+rid);
  let h=5+(hills-0.36)*115*(0.5+0.8*north)+rid*rid*rid*55*(0.3+north)+mtn+hill+east;h=Math.max(h,3+hills*6);

  h+=(vnoise(x*0.045+11,z*0.045)-0.5)*2.2+(vnoise(x*0.1-3,z*0.1+7)-0.5)*0.9;
  return -26+(h+26)*land;}
function freeLakeAt(L,x,z){const dx=x-L.x,dz=z-L.z;if(dx*dx+dz*dz>L.a*L.a*2.1)return 9;const c=Math.cos(L.ang),s=Math.sin(L.ang),p=(dx*c-dz*s)/L.a,q=(dx*s+dz*c)/L.b;return Math.sqrt(p*p+q*q);}
function freeBase(x,z){let h=freeRaw(x,z);if(FW)for(const L of FW.lakes){if(L.level===undefined)continue;const r=freeLakeAt(L,x,z);if(r<1.4){const bowl=L.level-L.dep*(1-r*r),w=sstep(1.4,0.9,r);h=h*(1-w)+Math.min(h,bowl)*w;if(r>1.0)h=Math.max(h,L.level+0.45*sstep(1.4,1.08,r));}}return h;}
function freeWater(x,z){if(FW&&FW.fords)for(const f of FW.fords){const dx=x-f.x,dz=z-f.z;if(Math.abs(dx*f.nx+dz*f.nz)<f.L&&Math.abs(dx*f.tx+dz*f.tz)<f.W)return f.lv;}if(RMAP(FMAP)){if(FW&&FW.lg){const l=dkLake(x,z);if(l&&l.sd<0)return l.lv;}if(FW&&FW.rc){const q=dkRiv(x,z);if(q&&q.dc<q.c+0.6)return q.h-0.12;}return -1e6;}if(FW)for(const L of FW.lakes)if(L.level!==undefined&&freeLakeAt(L,x,z)<1.05)return L.level;return 0;}
// the nearest point of a trail: its distance and the height of the trail bed there
function trailQ(x,z,md){const c=FCELL,gx=Math.floor((x-FW.x0)/c),gz=Math.floor((z-FW.z0)/c),rr=Math.ceil(md/c);let best=-1,bd=md,bt=0;const PX=FW.PX,PZ=FW.PZ;
  for(let j=gz-rr;j<=gz+rr;j++)for(let i=gx-rr;i<=gx+rr;i++){const L=FW.cells.get(i*8192+j);if(!L)continue;
    for(let k=0;k<L.length;k++){const s=L[k],ax=PX[s],az=PZ[s],vx=PX[s+1]-ax,vz=PZ[s+1]-az,l2=vx*vx+vz*vz||1;let t=((x-ax)*vx+(z-az)*vz)/l2;t=t<0?0:t>1?1:t;
      const dx=x-ax-vx*t,dz=z-az-vz*t,d=Math.sqrt(dx*dx+dz*dz);if(d<bd){bd=d;best=s;bt=t;}}}
  if(best<0)return null;const vx=PX[best+1]-PX[best],vz=PZ[best+1]-PZ[best];return {d:bd,h:FW.PH[best]+(FW.PH[best+1]-FW.PH[best])*bt,s:best+bt,sg:(x-PX[best])*vz-(z-PZ[best])*vx>0?1:-1};}
function freeHf(x,z){let h=freeBase(x,z);if(!FW)return h;if(FW.dk&&FW.rc){const q=dkRiv(x,z);if(q){const W=q.w;h+=(q.h+(vnoise(x*0.05,z*0.05)-0.5)*0.5-h)*sstep(W+3.5+3*vnoise(x*0.02,z*0.02),W,q.d);const cw=q.c;if(q.dc<cw+1.5)h-=0.55*sstep(cw+1.5,cw*0.4,q.dc);}
    if(FW.lg){const l=dkLake(x,z);if(l){if(l.sd<0)h=Math.min(h,l.lv-Math.min(40,0.6+(-l.sd)*0.45)+(vnoise(x*0.04,z*0.04)-0.5)*0.8);else{const t=l.lv+0.3+0.25*vnoise(x*0.09,z*0.09);if(h<t)h+=(t-h)*sstep(7.5,3.5,l.sd);else if(l.sd<6)h+=(t+0.4-h)*sstep(6,0,l.sd)*0.5;
      // where the land rises from the water (most of Haibat's shore) it does so as a sheer wall of limestone, flat on top
      if(l.sd>0.3&&l.sd<30&&FW.dk){const L=DK.lg,cx=L.cx||L.c,cz=L.cz||L.c,i=Math.round((x-L.x0)/cx),j=Math.round((z-L.z0)/cz),g=(a,b)=>L.sd[clamp(b,0,L.nz-1)*L.nx+clamp(a,0,L.nx-1)];let gx=g(i+1,j)-g(i-1,j),gz=g(i,j+1)-g(i,j-1);const gl=Math.hypot(gx,gz);
        if(gl>0.3){gx/=gl;gz/=gl;const r=30-l.sd,hf=dkH(x+gx*r,z+gz*r);if(hf>l.lv+9){const top=Math.min(hf,l.lv+45);h=Math.max(h,l.lv+0.3+(top-l.lv-0.3)*sstep(0.6,5.5,l.sd));}}}
      // where the land falls away below the lake the travertine stands as a wall: the ground at the foot is brought right up to the rim
      if(l.sd>3&&l.sd<34&&FW.dk){const L=DK.lg,cx=L.cx||L.c,cz=L.cz||L.c,fi=(x-L.x0)/cx,fj=(z-L.z0)/cz,i=Math.round(fi),j=Math.round(fj),g=(a,b)=>L.sd[clamp(b,0,L.nz-1)*L.nx+clamp(a,0,L.nx-1)];let gx=g(i+1,j)-g(i-1,j),gz=g(i,j+1)-g(i,j-1);const gl=Math.hypot(gx,gz);if(gl>0.3){gx/=gl;gz/=gl;const r=36-l.sd,hf=dkH(x+gx*r,z+gz*r);if(hf<l.lv-4&&hf<h)h+=(hf-h)*sstep(3.4,5.4,l.sd);}}}}}
    if(FW.cliff){const C=FW.cliff,dx=x-C.x0,dz=z-C.z0,sA=dx*C.ux+dz*C.uz,dA=dx*C.nx+dz*C.nz;if(sA>C.from&&sA<C.to&&dA>-10&&dA<90){const q=C.pts[clamp(Math.round((sA-C.from)/24),0,C.pts.length-1)],fl=q[2]+2;if(h>fl)h+=(fl+(dA-12)*0.03-h)*sstep(90,40,dA)*sstep(-10,6,dA);}}
    if(FW.pads){const L=FW.hc.get(Math.floor(x/32)*65536+Math.floor(z/32));if(L)for(const H of L){if(H.ph===undefined)continue;const dx=x-H.x,dz=z-H.z,u=Math.abs(dx*H.ca+dz*H.sa)-H.w/2,w=Math.abs(-dx*H.sa+dz*H.ca)-H.d/2,e=Math.max(u,w);if(e<3){h+=(H.ph-h)*sstep(3,0.6,e);}}}}
  for(const P of FW.pois){if(!P.fin)continue;const dx=x-P.x,dz=z-P.z;if(dx*dx+dz*dz<900){const d=Math.sqrt(dx*dx+dz*dz);h+=(P.h-h)*sstep(28,16,d);}}
  if(FW.cells.size){const q=trailMix(x,z);
    // the island's high ground: sharp rock teeth and gullies, kept clear of the trails (the trail runs between them)
    if(!FW.dk&&h>50){const u=x-FX,v=z-FZ,cr2=1-Math.abs(2*fbm(u*0.012+5,v*0.012-9,3)-1),hi=sstep(50,170,h)*(q?sstep(9,24,q.d):1);if(hi>0)h+=(Math.pow(cr2,5)*34-5)*hi;}
    // on the mountain the trail runs along one side of a valley: on its lower side the ground falls away steeply below the
    // road (the other side stays a rock wall), instead of the road sitting in a slot between two walls
    let rwL=FW.rw;if(FW.dk&&FMAP==='bamir'&&FW.trails[1]){const q2=trailQ(x,z,48);if(q2&&q2.s>=FW.trails[1].i0){rwL=FW.rwAt?FW.rwAt(q2.s):FW.rw;if(q2.d>rwL){const k=Math.floor(q2.s),P=islDropSide(),ds=P[k]||0;if(ds&&ds===q2.sg){const t=q2.h-0.5-(q2.d-rwL)*1.6,w=sstep(48,34,q2.d);if(h>t)h+=(t-h)*w;}}}}
    if(!FW.dk&&FW.trDone&&h>45){const q2=trailQ(x,z,48);if(q2&&q2.d>3.1){const k=Math.floor(q2.s),P=islDropSide(),ds=P[k]||0;if(ds&&ds===q2.sg){const t=q2.h-0.4-(q2.d-3.1)*1.7,w=sstep(48,36,q2.d);if(h>t)h+=(t-h)*w;}}}
    if(q){if(FW.dk&&FW.br&&dkOnSpan(x,z)){}else if(FW.dk){const dh=Math.abs(q.h-h),rw=rwL||2.7;h+=(q.h-h)*sstep(rw+dh*1.3+0.8,rw,q.d);}else{/* a narrow bed (about 6 m) with steep banks: the higher the cut or the drop, the wider its bank */const dh=Math.abs(q.h-h);h+=(q.h-h)*sstep(Math.min(15,3.1+1.6+dh*0.6),3.1,q.d);}}}
  // the fords: a shallow stream bed cut across the road, the water about knee deep in the middle
  if(FW.fords)for(const f of FW.fords){const dx=x-f.x,dz=z-f.z;if(dx*dx+dz*dz>(f.L+3)*(f.L+3))continue;const u=dx*f.nx+dz*f.nz,w=dx*f.tx+dz*f.tz;if(Math.abs(u)>f.L+2||Math.abs(w)>f.W+2.5)continue;
    const k=sstep(f.L+2,f.L-3,Math.abs(u))*sstep(f.W+2.5,f.W-0.5,Math.abs(w)),bed=f.lv-0.5*(1-Math.min(1,(w/f.W)*(w/f.W)));if(h>bed)h+=(bed-h)*k;}
  return h;}
// the trail beds near a point, mixed by nearness: on a trail you get its own bed, and between two trails close together the ground runs smoothly from one to the other
// which side of each trail point is the valley side (where the open ground lies lower), smoothed along the trail
function islDropSide(){if(FW.PS&&FW.PS.length===FW.PX.length)return FW.PS;const n=FW.PX.length,raw=new Float32Array(n),PS=new Int8Array(n);
  for(let k=0;k<n-1;k++){const vx=FW.PX[k+1]-FW.PX[k],vz=FW.PZ[k+1]-FW.PZ[k],l=Math.hypot(vx,vz);if(l<0.01||l>6)continue;const nx=vz/l,nz=-vx/l;
    // side +1 is where (x-a)x v > 0, i.e. along (vz,-vx)
    raw[k]=freeRaw(FW.PX[k]-nx*16,FW.PZ[k]-nz*16)-freeRaw(FW.PX[k]+nx*16,FW.PZ[k]+nz*16);}
  for(let k=0;k<n;k++){let a=0;for(let q=Math.max(0,k-25);q<=Math.min(n-1,k+25);q++)a+=raw[q];PS[k]=a>0?1:a<0?-1:0;}
  return FW.PS=PS;}
function trailMix(x,z){let md=1e9;const c=FCELL,gx=Math.floor((x-FW.x0)/c),gz=Math.floor((z-FW.z0)/c),PX=FW.PX,PZ=FW.PZ,PH=FW.PH;let sw=0,sh=0,mw=0;
  for(let j=gz-1;j<=gz+1;j++)for(let i=gx-1;i<=gx+1;i++){const L=FW.cells.get(i*8192+j);if(!L)continue;
    for(let k=0;k<L.length;k++){const s=L[k],ax=PX[s],az=PZ[s],vx=PX[s+1]-ax,vz=PZ[s+1]-az,l2=vx*vx+vz*vz||1;let t=((x-ax)*vx+(z-az)*vz)/l2;t=t<0?0:t>1?1:t;
      const dx=x-ax-vx*t,dz=z-az-vz*t,d2=dx*dx+dz*dz;if(d2>(FW.dk?400:225))continue;const d=Math.sqrt(d2),b=FW.dk?sstep(20,2.7,d):sstep(15,6.5,d);if(d<md)md=d;if(b<=0)continue;const w=b/((d+0.4)*(d+0.4)*(d+0.4));sw+=w;sh+=w*(PH[s]+(PH[s+1]-PH[s])*t);if(b>mw)mw=b;}}
  return sw>0?{h:sh/sw,w:mw,d:md}:null;}
function freeLat(x,z){if(!FW||!FW.cells.size)return 999;const q=trailQ(x,z,32);return q?q.d:999;}
function freePoiNear(x,z,m){if(!FW)return false;for(const P of FW.pois){const dx=x-P.x,dz=z-P.z;if(dx*dx+dz*dz<m*m)return true;}if(FW.extra)for(const o of FW.extra){const dx=x-o.x,dz=z-o.z;if(dx*dx+dz*dz<(m+o.r)*(m+o.r))return true;}return false;}
const FPOI=[
  {n:tr_('اردوگاه ساحلی'),u:0,v:-1900,k:'camp'},{n:tr_('فانوس دریایی'),u:-1900,v:-1250,k:'light'},{n:tr_('ساحل نخل‌ها'),u:1450,v:-1750,k:'view'},
  {n:tr_('دریاچهٔ آینه'),u:-640,v:-300,k:'view',lake:0},{n:tr_('تپهٔ بادها'),u:-150,v:-150,k:'top'},{n:tr_('کلبهٔ شکارچی'),u:1150,v:-380,k:'cabin'},
  {n:tr_('صخره‌های شرقی'),u:1720,v:330,k:'top'},{n:tr_('دریاچهٔ کاج'),u:-1330,v:600,k:'view',lake:1},{n:tr_('جنگل تاریک'),u:-260,v:760,k:'view'},
  {n:tr_('پناهگاه کوهستان'),u:-650,v:1480,k:'cabin'},{n:tr_('قلهٔ برفی'),u:250,v:1650,k:'top'},{n:tr_('دریاچهٔ یخی'),u:900,v:1130,k:'view',lake:2},
  {n:tr_('دماغهٔ شمالی'),u:1150,v:2000,k:'view'},{n:tr_('معدن متروکه'),u:1950,v:-720,k:'view'},{n:tr_('خلیج غربی'),u:-2050,v:280,k:'view'}];
function freeInit(){if(FW)return;if(RMAP(FMAP)){dkInit();return;}const t0=performance.now();
  FW={lakes:[{u:-900,v:-500,a:175,b:110,ang:0.4,dep:7},{u:-1560,v:720,a:135,b:90,ang:-0.3,dep:6},{u:1040,v:1270,a:85,b:62,ang:0.7,dep:5}],pois:[],trails:[],PX:[],PZ:[],PH:[],cells:new Map(),x0:FX-FR-300,z0:FZ-FR-300,found:new Set(),extra:[]};
  // lakes: the water stands a little below the lowest point of the shore
  for(const L of FW.lakes){L.x=FX+L.u;L.z=FZ+L.v;let lo=1e9;for(let a=0;a<6.283;a+=0.2){const c=Math.cos(L.ang),s=Math.sin(L.ang),p=Math.cos(a),q=Math.sin(a);lo=Math.min(lo,freeRaw(L.x+L.a*p*c+L.b*q*s,L.z-L.a*p*s+L.b*q*c));}L.level=lo-0.8;}
  // the coarse height grid the trails are planned on
  const G=FG,gx0=FX-FR-200,gz0=FZ-FR-200,n=Math.ceil((2*FR+400)/G)+1,H=new Float32Array(n*n),WT=new Uint8Array(n*n);
  for(let j=0;j<n;j++)for(let i=0;i<n;i++){const x=gx0+i*G,z=gz0+j*G,h=freeBase(x,z);H[j*n+i]=h;WT[j*n+i]=h<freeWater(x,z)+0.7?1:0;}
  Object.assign(FW,{gx0,gz0,gn:n,H,WT});
  const cellOf=(x,z)=>[clamp(Math.round((x-gx0)/G),1,n-2),clamp(Math.round((z-gz0)/G),1,n-2)];
  // the places: moved inland off the water, a summit found at the true top of the mountain
  FPOI.forEach((D,i)=>{let x=FX+D.u,z=FZ+D.v;
    if(D.lake!==undefined){const L=FW.lakes[D.lake];let best=null;for(let a=0;a<6.283;a+=0.1){const c=Math.cos(L.ang),s=Math.sin(L.ang),p=Math.cos(a)*1.5,q=Math.sin(a)*1.5,px=L.x+L.a*p*c+L.b*q*s,pz=L.z-L.a*p*s+L.b*q*c,sc=Math.hypot(px-FX,pz-FZ)+Math.abs(freeBase(px,pz)-L.level)*25;if(!best||sc<best[2])best=[px,pz,sc];}x=best[0];z=best[1];}
    if(D.k==='top'){let bx=x,bz=z,bh=-1e9;for(let a=-260;a<=260;a+=20)for(let b=-260;b<=260;b+=20){const h=freeBase(x+a,z+b);if(h>bh){bh=h;bx=x+a;bz=z+b;}}x=bx;z=bz;}
    for(let k=0;k<80&&freeBase(x,z)<freeWater(x,z)+2.2;k++){const u=x-FX,v=z-FZ,l=Math.hypot(u,v)||1;x-=u/l*20;z-=v/l*20;}
    FW.pois.push({i,n:D.n,k:D.k,x,z,h:freeBase(x,z)+0.2});});
  // which places a trail joins: the shortest net that links them all, then a few more links so the trails make loops
  const P=FW.pois,N=P.length,dist=(a,b)=>Math.hypot(P[a].x-P[b].x,P[a].z-P[b].z),E=[],inT=new Set([0]),has=new Set(),key=(a,b)=>Math.min(a,b)+','+Math.max(a,b);
  while(inT.size<N){let ba=-1,bb=-1,bd=1e9;for(const a of inT)for(let b=0;b<N;b++)if(!inT.has(b)){const d=dist(a,b);if(d<bd){bd=d;ba=a;bb=b;}}inT.add(bb);E.push([ba,bb]);has.add(key(ba,bb));}
  for(let a=0;a<N;a++){const o=[...Array(N).keys()].filter(b=>b!==a&&!has.has(key(a,b))).sort((p,q)=>dist(a,p)-dist(a,q));if(o.length&&dist(a,o[0])<1500&&E.length<N+6){E.push([a,o[0]]);has.add(key(a,o[0]));}}
  // each trail finds its own way over the land: it keeps off steep slopes and water, and joins a trail already made where it can
  const g=new Float32Array(n*n),from=new Int32Array(n*n),done=new Uint8Array(n*n),onT=new Uint8Array(n*n),NB=[[1,0,1],[-1,0,1],[0,1,1],[0,-1,1],[1,1,1.4142],[1,-1,1.4142],[-1,1,1.4142],[-1,-1,1.4142]];
  const astar=(sa,sb)=>{g.fill(1e30);done.fill(0);from.fill(-1);const [ax,az]=sa,[bx,bz]=sb,s0=az*n+ax,goal=bz*n+bx;g[s0]=0;
    const hk=[],hv=[],push=(k,v)=>{hk.push(k);hv.push(v);let i=hk.length-1;while(i>0){const p=(i-1)>>1;if(hv[p]<=hv[i])break;[hk[p],hk[i]]=[hk[i],hk[p]];[hv[p],hv[i]]=[hv[i],hv[p]];i=p;}},
      pop=()=>{const k=hk[0],lk=hk.pop(),lv=hv.pop();if(hk.length){hk[0]=lk;hv[0]=lv;let i=0;for(;;){const l=2*i+1,r=l+1;let m=i;if(l<hk.length&&hv[l]<hv[m])m=l;if(r<hk.length&&hv[r]<hv[m])m=r;if(m===i)break;[hk[m],hk[i]]=[hk[i],hk[m]];[hv[m],hv[i]]=[hv[i],hv[m]];i=m;}}return k;};
    push(s0,0);while(hk.length){const c=pop();if(done[c])continue;done[c]=1;if(c===goal)break;const ci=c%n,cj=(c-ci)/n;
      for(const [di,dj,l] of NB){const i=ci+di,j=cj+dj;if(i<1||j<1||i>=n-1||j>=n-1)continue;const q=j*n+i;if(done[q])continue;
        const L=l*G,sl=Math.abs(H[q]-H[c])/L,x=sl/0.07;let cost=L*(1+x*x)+(sl>0.16?L*60:0)+(WT[q]?L*70:0);if(onT[q])cost*=0.55;
        const ng=g[c]+cost;if(ng<g[q]){g[q]=ng;from[q]=c;push(q,ng+1.5*G*Math.hypot(i-bx,j-bz));}}}
    const path=[];for(let c=goal;c>=0;c=from[c]){path.push(c);if(c===s0)break;}return path.reverse();};
  for(const [a,b] of E){const A=P[a],B=P[b],cells=astar(cellOf(A.x,A.z),cellOf(B.x,B.z));if(cells.length<2)continue;
    let pts=[[A.x,A.z]];for(let k=1;k<cells.length-1;k++){const c=cells[k],i=c%n,j=(c-i)/n;pts.push([gx0+i*G,gz0+j*G]);}pts.push([B.x,B.z]);
    for(let it=0;it<3;it++){const q=[pts[0]];for(let k=0;k<pts.length-1;k++){const p0=pts[k],p1=pts[k+1];q.push([p0[0]*0.75+p1[0]*0.25,p0[1]*0.75+p1[1]*0.25],[p0[0]*0.25+p1[0]*0.75,p0[1]*0.25+p1[1]*0.75]);}q.push(pts[pts.length-1]);pts=q;}
    // even spacing of 2 m, a gentle wander of its own, and turns opened up so no two stretches of it pass closer than 14 m
    const resample=Q=>{const cum=[0];for(let k=1;k<Q.length;k++)cum.push(cum[k-1]+Math.hypot(Q[k][0]-Q[k-1][0],Q[k][1]-Q[k-1][1]));const Lt=cum[cum.length-1],n2=Math.max(2,Math.round(Lt/2)),out=[];let j=0;
      for(let q=0;q<=n2;q++){const s=Lt*q/n2;while(j<Q.length-2&&cum[j+1]<s)j++;const f=(s-cum[j])/((cum[j+1]-cum[j])||1);out.push([Q[j][0]+(Q[j+1][0]-Q[j][0])*f,Q[j][1]+(Q[j+1][1]-Q[j][1])*f]);}return out;};
    let rs=resample(pts);const m0=rs.length,L0=m0*2,ph=a*1.7+b;if(m0<6)continue;
    rs=rs.map((p,k)=>{const kp=Math.max(0,k-1),kn=Math.min(m0-1,k+1),tx=rs[kn][0]-rs[kp][0],tz=rs[kn][1]-rs[kp][1],tl=Math.hypot(tx,tz)||1,s=k*2;
      const w=(2.2*Math.sin(s/31+ph)+1.2*Math.sin(s/13+ph*2))*sstep(0,40,s)*sstep(L0,L0-40,s);return [p[0]+tz/tl*w,p[1]-tx/tl*w];});
    for(let it=0;it<24;it++){const n3=rs.length,HS=new Map(),c=8;rs.forEach((p,i)=>{const k=Math.floor(p[0]/c)*65536+Math.floor(p[1]/c);let Lh=HS.get(k);if(!Lh)HS.set(k,Lh=[]);Lh.push(i);});
      const D=rs.map(()=>[0,0]);let moved=0;
      for(let i=1;i<n3-1;i++){const p=rs[i],gx=Math.floor(p[0]/c),gz=Math.floor(p[1]/c);for(let dz=-2;dz<=2;dz++)for(let dx=-2;dx<=2;dx++){const Lh=HS.get((gx+dx)*65536+gz+dz);if(!Lh)continue;
        for(const j of Lh){if(Math.abs(i-j)<=10)continue;let ddx=p[0]-rs[j][0],ddz=p[1]-rs[j][1],d=Math.hypot(ddx,ddz);if(d<1e-3){ddx=(i<j?1:-1)*0.01;ddz=0;d=0.01;}if(d<14){const f=(14-d)*0.3/d;D[i][0]+=ddx*f;D[i][1]+=ddz*f;moved++;}}}}
      if(!moved)break;const Q=rs.map((p,i)=>{const l=Math.hypot(D[i][0],D[i][1]),f=l>1.2?1.2/l:1;return [p[0]+D[i][0]*f,p[1]+D[i][1]*f];});Q[0]=rs[0];Q[n3-1]=rs[n3-1];
      rs=Q.map((p,i)=>i===0||i===n3-1?p:[p[0]*0.5+(Q[i-1][0]+Q[i+1][0])*0.25,p[1]*0.5+(Q[i-1][1]+Q[i+1][1])*0.25]);rs=resample(rs);}
    const m=rs.length,X=rs.map(p=>p[0]),Z=rs.map(p=>p[1]);if(m<6)continue;
    // where it runs along a trail already made it simply joins it: only the new stretches become trails of their own
    const ov=new Uint8Array(m);if(FW.cells.size)for(let k=0;k<m;k++){const q=trailQ(X[k],Z[k],8);ov[k]=q&&q.d<6?1:0;}
    const runs=[];for(let k=0;k<m;){if(ov[k]){k++;continue;}let e=k;while(e+1<m&&!ov[e+1])e++;runs.push([Math.max(0,k-1),Math.min(m-1,e+1)]);k=e+1;}
    for(const [r0,r1] of runs){const mm=r1-r0+1;if(mm<14)continue;const XX=X.slice(r0,r1+1),ZZ=Z.slice(r0,r1+1);
      // the bed: the ground along it smoothed and held to a climb of at most 1 in 5, never under the water
      const raw=new Float32Array(mm);for(let k=0;k<mm;k++)raw[k]=freeHf(XX[k],ZZ[k]);
      const sm=new Float32Array(mm);for(let k=0;k<mm;k++){let s=0,c=0;for(let q=Math.max(0,k-5);q<=Math.min(mm-1,k+5);q++){s+=raw[q];c++;}sm[k]=s/c;}sm[0]=raw[0];sm[mm-1]=raw[mm-1];
      const pr=gradeProf(sm,2,0.12);for(let k=0;k<mm;k++)pr[k]=Math.max(pr[k],freeWater(XX[k],ZZ[k])-0.35);
      // where it meets a trail or comes into a place's clearing it takes their level exactly, so they meet without a step
      const FX_=new Uint8Array(mm);
      for(let k=0;k<mm;k++){let w=0,tg=pr[k];const q=FW.cells.size?trailQ(XX[k],ZZ[k],16):null;if(q&&(q.d<2.5||Math.abs(q.h-pr[k])<4)){const ww=sstep(16,6,q.d);if(ww>w){w=ww;tg=q.h;}}
        for(const Q of FW.pois){if(!Q.fin)continue;const d=Math.hypot(XX[k]-Q.x,ZZ[k]-Q.z);if(d<28){const ww=sstep(28,14,d);if(ww>w){w=ww;tg=Q.h;}}}pr[k]+=(tg-pr[k])*w;FX_[k]=w>0.97?1:0;}
      // and the climb between those fixed ends is held to the same 1 in 5
      for(let it=0;it<8;it++){for(let k=1;k<mm;k++)if(!FX_[k])pr[k]=clamp(pr[k],pr[k-1]-0.24,pr[k-1]+0.24);for(let k=mm-2;k>=0;k--)if(!FX_[k])pr[k]=clamp(pr[k],pr[k+1]-0.24,pr[k+1]+0.24);}
      const i0=FW.PX.length;for(let k=0;k<mm;k++){FW.PX.push(XX[k]);FW.PZ.push(ZZ[k]);FW.PH.push(pr[k]);}
      for(let k=0;k<mm-1;k++){const s=i0+k;for(const [x,z] of [[XX[k],ZZ[k]],[XX[k+1],ZZ[k+1]]]){const ck=Math.floor((x-FW.x0)/FCELL)*8192+Math.floor((z-FW.z0)/FCELL);let L=FW.cells.get(ck);if(!L){L=[];FW.cells.set(ck,L);}if(L[L.length-1]!==s)L.push(s);}
        const [ci,cj]=cellOf(XX[k],ZZ[k]);for(let dj=-1;dj<=1;dj++)for(let di=-1;di<=1;di++)onT[(cj+dj)*n+ci+di]=1;}
      // a place's clearing is levelled to where its first trail arrives (a summit is cut down to it)
      if(r0===0&&!A.fin){A.h=pr[0];A.fin=true;}if(r1===m-1&&!B.fin){B.h=pr[mm-1];B.fin=true;}
      FW.trails.push({a,b,i0,i1:i0+mm-1,L:mm*2});}}
  for(const Q of P)Q.fin=true;FW.trDone=true;FW.PS=null;
  // cabins at the camp and the cabins' places, set beside the clearing away from the trails
  for(const Q of P){if(Q.k!=='camp'&&Q.k!=='cabin')continue;for(let k=0;k<12;k++){const an=k/12*6.283,x=Q.x+Math.sin(an)*17,z=Q.z+Math.cos(an)*17;const q=trailQ(x,z,14);if(q&&q.d<10)continue;
    CABINS.push({x,z,th:an+Math.PI,k:Q.k==='camp'?0:k%2?2:1});break;}}
  freeBuildScene();FW.ms=Math.round(performance.now()-t0);
}
freeInit();console.log("Generated trails",FW.trails.length,"pois",FW.pois.length,"pts",FW.PX.length);

const fs=require('fs'),path=require('path');const out=path.join(__dirname,'../Assets/Resources/Worlds');fs.mkdirSync(out,{recursive:true});const nx=561,nz=561,cell=10,x0=-2800,z0=-2800;
const route=[];for(const t of FW.trails){for(let n=t.i0;n<=t.i1;n++){route.push([FW.PX[n]-FX,FW.PH[n],FW.PZ[n]-FZ]);}route.push([NaN,NaN,NaN]);}
const b=Buffer.alloc(28+nx*nz*4+route.length*12);b.write('AOR1');b.writeUInt32LE(nx,4);b.writeUInt32LE(nz,8);b.writeFloatLE(cell,12);b.writeFloatLE(x0,16);b.writeFloatLE(z0,20);b.writeUInt32LE(route.length,24);
let o=28;
for(let j=0;j<nz;j++){for(let i=0;i<nx;i++){const x=FX+x0+i*cell,z=FZ+z0+j*cell;b.writeFloatLE(freeHf(x,z),o);o+=4;}if(j%100===0) console.log('height rows',j);}
for(const p of route)for(const v of p){b.writeFloatLE(v,o);o+=4;}
fs.writeFileSync(path.join(out,'island.bytes'),b);
fs.writeFileSync(path.join(out,'island_places.json'),JSON.stringify({places:FW.pois.map(p=>({name:p.n,x:p.x-FX,y:p.h,z:p.z-FZ,kind:p.k})),lakes:FW.lakes.map(l=>({x:l.x-FX,z:l.z-FZ,a:l.a,b:l.b,angle:l.ang,level:l.level}))},null,2));
console.log('Island baked',b.length);
