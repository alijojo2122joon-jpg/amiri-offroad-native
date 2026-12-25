// Regression of Stage1 5/6 missed last muddy section using exact sampled mud-depth grid.
// Offline tire-path model, not a Unity physics run.
const assert=require('node:assert/strict');
const fs=require('node:fs'),path=require('node:path');
const world=fs.readFileSync(path.join(__dirname,'../Assets/Scripts/SkyAdventureWorld.cs'),'utf8');
const motor=fs.readFileSync(path.join(__dirname,'../Assets/Scripts/VehicleMotor.cs'),'utf8');
assert(world.includes('RecordMudContact(wheel,x,z,sideBit)')&&world.includes('a.Mud.SampleDepth(p.x,p.y,out float d)')&&world.includes('a.MudContacts[gate]|=(byte)sideBit'));
assert(!world.includes('void MudGateAt(')&&world.includes('MudCompletedCount(CurrentStage)'));
assert(motor.includes('Sky.PressMud(wi,wc.x,wc.z,load/staticLoad,dt,w.at.x>=0?1:2)'));
const PI=Math.PI, G=2.5, count=50;
function smooth(a,b,x){let t=Math.min(1,Math.max(0,(x-a)/(b-a)));return t*t*(3-2*t);}
function spec(i){if(i<6)return {j:i,k:-1,r:[0,0,18,12,8,13][i],y:[180,196,212,233,254,280][i],b:[13,63,21,-48,25,34][i],h:[3,5.5,8,0,0,0][i],rx:[88,98,104,106,112,110][i],rz:[94,96,92,95,98,96][i],half:[3.8,3.3,2.85,2.7,2.85,2.65][i]};let j=i-6,k=i===49?5:j%8;
  let r=[18+2*(j%3),-13-2*(j%3),21+2*(j%3),8,19+2*(j%3),24+2*(j%3),-16,16+2*(j%3)][k];
  let y=290+27*Math.sin(j*.31)+8*Math.cos(j*.61),b=[30,42,27,17,22,25,24,31][k]*(Math.floor(j/8)%2===0?1:-1);
  return {j,k,r,y,b,h:k===3?0:2.1+.35*(j%5),rx:94+3*(j%7),rz:96+2*((j*3)%6),half:2.55-.04*(j%5)};}
function roadX(i,z){if(Math.abs(z)>=70)return 0;let {j,k,b}=spec(i),t=(z+70)/140,w=Math.sin(t*PI)**2;
 if(i<6)return i===1||i===3?b*w:b*Math.sin(t*PI*(i===0||i===4?4:i===5?3:2))*w;return k===1?b*w:k===0?b*w*Math.sin(t*PI*3):k===2?b*w*(.78*Math.sin(t*PI*3)+.22*Math.sin(t*PI*5)):k===6?b*w*Math.sin(t*PI*2):b*w*Math.sin(t*PI*2+(j%3-1)*.35);}
function roadY(i,z){let {r,y,h}=spec(i),t=Math.max(0,Math.min(1,(z+70)/140)),w=Math.sin(t*PI);if(i<6)return i>=2?y+r*smooth(-25,40,z):y+h*w*w;return y+r*smooth(-46,46,z)+h*w*w*Math.sin(2*PI*t);}
function trailWidth(i,z){let {half,j}=spec(i),weight=smooth(-59,-49,z)*(1-smooth(53,65,z)),t=weight*(.76+.24*Math.sin(z*.23+i)),narrow=2.05+.035*(j%4),d=roadX(i,z+.5)-roadX(i,z-.5);
 if(i<6){if(i===1||i===3)t*=1-smooth(-43,-35,z)*(1-smooth(43,50,z));return half+(Math.min(half,i<3?2.30:i===4?2.24:2.15)-half)*t;}return (half+(narrow-half)*t)*Math.hypot(1,d);}
function valid(i,x,z){let {rx,rz,k,b}=spec(i),nx=x/rx,nz=z/rz,a=Math.atan2(nz,nx),e=1+.055*Math.sin(a*3+i*.91)+.035*Math.cos(a*7+i*.8);
 if(i===1&&x>0)e*=1-.22*smooth(.35,.97,Math.cos(a));if(i===3&&x<0)e*=1-.19*smooth(.35,.97,-Math.cos(a));
 if(Math.abs(x)<14&&Math.abs(z)>72)e=Math.max(e,1.005);
 if(Math.hypot(nx,nz)>e)return false;
 if(i===1||i===3){let cut=smooth(-30,-20,z)*(1-smooth(24,37,z));if(cut>.001){let edge=i===3?-135+(roadX(i,z)+3.05+135)*cut:130+(roadX(i,z)-3.5-130)*cut;if(i===3?x<edge:x>edge)return false;}}
 if(k===1||k===6){let side=b>=0?1:-1,cut=smooth(-46,-30,z)*(1-smooth(30,47,z)),v=side*roadX(i,z)+trailWidth(i,z)+5.4,edge=rx*1.2+(v-rx*1.2)*cut;if(side*x>edge)return false;}
 return true;}
function supported(i,x,z){let {rx,rz}=spec(i),ex=Math.ceil(rx*1.12/G)*G,ez=Math.ceil(rz*1.12/G)*G,fx=(x+ex)/G,fz=(z+ez)/G,ix=Math.floor(fx),iz=Math.floor(fz),u=fx-ix,v=fz-iz,a=ix*G-ex,b=iz*G-ez;
 return u+v<=1?valid(i,a,b)&&valid(i,a,b+G)&&valid(i,a+G,b):valid(i,a+G,b)&&valid(i,a,b+G)&&valid(i,a+G,b+G);}

function deck(i,x,z){if((i!==1&&i!==3)||z< -35.5||z>43)return false; let rows=Math.ceil(78.5/.84)+1,step=78.5/(rows-1),f=(z+35.5)/step,j=Math.min(rows-2,Math.floor(f)),u=f-j,c=roadX(i,-35.5+j*step)*(1-u)+roadX(i,-35.5+(j+1)*step)*u;return Math.abs(x-c)<=(i===1?2.65:2.2);}
function surface(i,x,z){return supported(i,x,z)||deck(i,x,z);}


const S=smooth,clamp=(x,a,b)=>Math.max(a,Math.min(b,x)),lerp=(a,b,t)=>a+(b-a)*t;
function projection(i,z){return Math.hypot(1,roadX(i,z+.5)-roadX(i,z-.5));}
const mudStage=i=>i===0||i===4||i>=6&&spec(i).k===4;
const begin=i=>i===0?-24:i===4?6:-20,end=i=>i===0?-8:i===4?25:10;
function mudWidth(i,z){let p=projection(i,z);return Math.max(2.95,trailWidth(i,z)/p+.80)*p;}
function basin(i,x,z){let s=spec(i),has=i>=6&&(s.k===3||s.k===7);if(i>=6&&!has)return 999;let lx=i<6?[-20,33,17,29,-46,43][i]:(s.b>0?-57:57),lz=i<6?[20,0,20,18,20,-12][i]:s.k===3?20:8,rx=i<6?[11,13,13,15,15,13][i]:12+s.j%3,rz=i<6?[15,17,18,16,19,16][i]:14+s.j%4;let nx=(x-lx)/rx,nz=(z-lz)/rz,a=Math.atan2(nz,nx);return Math.hypot(nx,nz)/(1+.085*Math.sin(3*a+i*.8)+.055*Math.cos(5*a-i));}
function ford(i,x,z){let enabled=i===0||i===2||i===4||i>=6&&spec(i).k===3;if(!enabled)return [999,999,999];let cz=i<6?[-45,5,45,0,-44,0][i]:-44,cx=i<6?[2.88,62.21,-5.36,0,5.48,0][i]:roadX(i,cz),u=x-cx,v=(z-cz-.70*Math.sin(u*.18))*.42;return [Math.max(Math.abs(u)/13,Math.abs(v)/3.7),u,v];}
function wet(i,x,z){return S(1.36,1.78,ford(i,x,z)[0])*S(1.32,1.65,basin(i,x,z));}
function radius(i,x,z){let s=spec(i),nx=x/s.rx,nz=z/s.rz,a=Math.atan2(nz,nx),r=Math.hypot(nx,nz),e=1+.055*Math.sin(a*3+i*.91)+.035*Math.cos(a*7+i*.8);if(i===1&&x>0)e*=1-.22*S(.35,.97,Math.cos(a));if(i===3&&x<0)e*=1-.19*S(.35,.97,-Math.cos(a));if(Math.abs(x)<14&&Math.abs(z)>72)e=Math.max(e,1.005);return r/e;}
const mass=(x,z,cx,cz,rx,rz,height,seed,needle)=>{let nx=(x-cx)/rx,nz=(z-cz)/rz,r=Math.hypot(nx,nz),a=Math.atan2(nz,nx);let ragged=r*(1+(needle?.11:.14)*Math.sin(a*(needle?6:5)+seed)+(needle?.06:.08)*Math.cos(a*(needle?11:9)-seed));let core=(1-S(needle?.36:.34,needle?.88:1.03,ragged))*height,foot=(1-S(needle?.48:.76,needle?1.19:1.83,r))*height*(needle?.16:.18),crown=(1-S(needle?.08:.12,needle?.50:.65,r))*((needle?4:3)+(needle?2.5:5)*Math.sin(a*(needle?4:3)+seed)*Math.min(1,2*r));return Math.max(0,core+foot+crown);};
function karst(i,x,z){let p=i===0?[[-44,-22,15,23,53,1],[50,9,19,17,70,3],[-55,46,18,13,46,5]]:i===1?[[-47,-19,19,26,80,2],[-67,24,16,17,60,4],[73,-52,14,17,52,8]]:[[-59,-11,18,20,82,3],[53,15,21,24,69,7],[-35,54,14,17,50,9]];let a=p.map(t=>mass(x,z,...t,false)),m=Math.max(...a);return m+.24*(a.reduce((r,v)=>r+v,0)-m);}
function ridge(i,x,z,half){let dx=x-roadX(i,z),p=i===0?[[-21,-29,11,16,50,5],[23,-12,12,17,60,8],[-23,18,12,21,73,3],[24,39,13,16,46,9]]:i===1?[[-19,-24,11,24,58,4],[-22,13,13,24,78,6],[-18,42,10,14,43,9]]:[[-23,-10,12,18,68,4],[23,16,11,24,83,1],[-21,48,13,15,68,7]];
let a=p.map(t=>mass(dx,z,...t,true));return (Math.max(...a)+(i===1?.09:.10)*a.reduce((r,v)=>r+v,0))*S(half+5.25,half+17.5,Math.abs(dx))*S(1.05,1.55,basin(i,x,z));}
function rough(i,x,z,newRough){let s=spec(i),dx=x-roadX(i,z),w=trailWidth(i,z),weight=S(-59,-49,z)*(1-S(53,65,z));if(i===1||i===3)weight*=1-S(-43,-35,z)*(1-S(43,50,z));weight*=(1-S(w+.35,w+3.4,Math.abs(dx)))*wet(i,x,z);
let severity=i>=6?1.05+.22*s.j/43+.07*(s.j%4):i===5?1.08:1+.095*i;
let grade=Math.abs(roadY(i,z+.5)-roadY(i,z-.5))/projection(i,z),extra=newRough?1-S(.18,.34,grade):0;
let bump=(.105+.030*extra)*Math.sin(z*.91+dx*.90+i)+(.085+.025*extra)*Math.sin(z*.48-dx*1.3+i*.7)+(.10+.025*extra)*Math.cos(z*.63+dx*.83);
let rut=-(.16+.045*extra)*Math.exp(-(((Math.abs(dx)-.86)/.75)**2));let camber=.18*Math.sin(z*.16+i*.8)*clamp(dx/Math.max(1,w),-1,1),shoulder=-.56*S(w-.28,w+1.55,Math.abs(dx));return weight*severity*(bump+rut+camber+shoulder);}
function ramp(i,x,z){let dx=Math.abs(x-roadX(i,z)),rise=i===0?2.35*S(-29,-11,z)*(1-S(-6,25,z)):i===4?1.25*S(4,23,z)*(1-S(26,54,z)):mudStage(i)?2.1*S(-34,-9,z)*(1-S(10,34,z)):0;return rise*(1-S(3.5,7.8,dx))*wet(i,x,z);}
function bank(i,x,z){if(!mudStage(i))return 0;let p=projection(i,z),offset=Math.abs(x-roadX(i,z))/p,edge=mudWidth(i,z)/p;let along=S(begin(i)-5,begin(i)+2,z)*(1-S(end(i)-2,end(i)+5,z)),b=S(edge+.55,edge+2.45,offset)*(1-S(edge+3.20,edge+6.50,offset));return along*b*wet(i,x,z)*(1.50+.45*Math.sin((z+i*300)*.47+i)+.18*Math.cos(x*.63));}
function top(i,x,z,newRough){let s=spec(i),phase=i*1.35,dx=Math.abs(x-roadX(i,z)),w=i>=6?trailWidth(i,z):s.half,relief=Math.min(i,9);
let wave=4.8*Math.sin(x*.060+phase)*Math.cos(z*.056-.5*phase)+2.6*Math.sin(x*.135+z*.112+phase);
let hillA=Math.exp(-((x+s.rx*.54)**2/760+(z-12)**2/2600)),hillB=Math.exp(-((x-s.rx*.55)**2/650+(z+22)**2/1800));
let scenic=s.y+wave+hillA*(12+4*relief)+hillB*(9+3*relief)-4.5*S(.76,1,radius(i,x,z))+karst(i,x,z)*S(w+8,w+21,dx);
let h=lerp(roadY(i,z),scenic,S(w+2.9,w+17,dx))+ridge(i,x,z,w);
let r=basin(i,x,z);
if(r<1.42){let level=i<6?[181,199,214,239,258,286][i]:s.y+s.r*.38+2.4,depth=i<6?[3.5,4,4.7,4.1,4.2,4.3][i]:3.6+.2*(s.j%5);let target=level-depth*(1-S(.12,.98,r))+2.6*S(.78,1.12,r),mask=(1-S(1.13,1.42,r))*S(w+5,w+11,dx);h=lerp(h,target,mask);}
let [fr,u,v]=ford(i,x,z);if(fr<999&&Math.abs(u)<16&&Math.abs(v)<5.6){let level=i<6?[180.79,201.37,229.94,233,254.15,280][i]:roadY(i,-44)+.16,a=Math.abs(u),b=Math.abs(v);let target=level-.26*(1-S(.62,2.65,b))+.35*S(2.15,3.8,b)+.66*S(10,13,a);h=lerp(h,target,(1-S(3.75,5.60,b))*(1-S(13,16,a)));}
return h+rough(i,x,z,newRough)+ramp(i,x,z)+(newRough?bank(i,x,z):0);}
function terrain(i,x,z,newRough=true){let {rx,rz}=spec(i),ex=Math.ceil(rx*1.12/G)*G,ez=Math.ceil(rz*1.12/G)*G,fx=(x+ex)/G,fz=(z+ez)/G,ix=Math.floor(fx),iz=Math.floor(fz),u=fx-ix,v=fz-iz,a=ix*G-ex,b=iz*G-ez;if(!supported(i,x,z))return null;
let h0=top(i,a,b,newRough),h1=top(i,a,b+G,newRough),h2=top(i,a+G,b,newRough),h3=top(i,a+G,b+G,newRough);
if(u+v<=1)return {h:h0+(h2-h0)*u+(h1-h0)*v,n:1/Math.hypot(1,(h2-h0)/G,(h1-h0)/G)};
return {h:h3+(h1-h3)*(1-u)+(h2-h3)*(1-v),n:1/Math.hypot(1,(h3-h1)/G,(h3-h2)/G)};}

function makeMud(i){
 const cell=.28,b=begin(i),e=end(i),depthAt=(x,z)=>{
  let ground=terrain(i,x,z);
  if(!ground||ground.n<.77||ford(i,x,z)[0]<=.95||basin(i,x,z)<=.95)return 0;
  let w=mudWidth(i,z),shape=S(b,b+1.7,z)*(1-S(e-1.7,e,z))*(1-S(w-.65,w,Math.abs(x-roadX(i,z))));
  let wz=z+300*i,texture=.87+.09*Math.sin(x*1.15+wz*.71)+.09*Math.cos(wz*.49-x*.88);
  return clamp(.32*shape*texture,0,.35);
 };
 let lo=Infinity,hi=-Infinity;for(let z=b;z<=e+.1;z+=.5){let x=roadX(i,z),w=mudWidth(i,z);lo=Math.min(lo,x-w);hi=Math.max(hi,x+w);}
 let minX=Math.floor((lo-1)/cell)*cell,minZ=Math.floor((b+i*300-.6)/cell)*cell-i*300,nx=Math.ceil((hi+1-minX)/cell)+1,nz=Math.ceil((e+.6-minZ)/cell)+1;
 let values=[];for(let j=0;j<nz;j++)for(let k=0;k<nx;k++)values.push(depthAt(minX+k*cell,minZ+j*cell));
 const sample=(x,z)=>{let gx=(x-minX)/cell,gz=(z-minZ)/cell;if(gx<0||gz<0||gx>=nx-1||gz>=nz-1)return 0;let k=Math.floor(gx),j=Math.floor(gz),u=gx-k,v=gz-j,m=j*nx+k,h0=values[m],h1=values[m+nx],h2=values[m+1],h3=values[m+nx+1];return u+v<=1?h0+(h2-h0)*u+(h1-h0)*v:h3+(h1-h3)*(1-u)+(h2-h3)*(1-v)};
 const footprint=(x,z)=>{if(sample(x,z)<.075)return false;let tangent=roadX(i,z+.5)-roadX(i,z-.5),norm=Math.hypot(1,tangent);return [-1,1].every(side=>sample(x+side*.94/norm,z-side*.94*tangent/norm)>=.075);};
 let gates=[],count=Math.max(3,Math.ceil((e-b-4.8)/2.25)+1),minDepth=1,routeMissing=0;
 for(let n=0;n<count;n++){let t=lerp(b+2.4,e-2.4,n/(count-1));let found=false;for(let probe=0;probe<=6;probe++){
 let z=t+(probe===0?0:(probe%2===0?1:-1)*Math.floor((probe+1)/2)*.20);
 if(gates.length&&z<=gates.at(-1)+1.2)continue;
 if(footprint(roadX(i,z),z)){gates.push(z);found=true;break;}
 }assert(found,'Missing gate '+(i+1)+' at '+t);}
 for(let z=b+2.4;z<=e-2.4;z+=.125){let x=roadX(i,z),depth=sample(x,z);minDepth=Math.min(minDepth,depth);if(!footprint(x,z))routeMissing++;}
 assert(routeMissing===0,'Gap in actual muddy lane on island '+(i+1));
 assert(minDepth>=.21,'Mud too shallow on island '+(i+1));
 // Consecutive target points must all be passed from within real mud.
 function traverse(path){let phase=0;for(let p of path)while(phase<gates.length&&Math.abs(p.z-gates[phase])<1.35&&Math.abs(p.x-roadX(i,p.z))<1.15*projection(i,p.z)&&footprint(p.x,p.z))phase++;return phase;}
 const drive=[],bypass=[];for(let z=b;z<=e;z+=.25){drive.push({z,x:roadX(i,z)});bypass.push({z,x:roadX(i,z)+mudWidth(i,z)+1.5});}
 assert(traverse(drive)===gates.length,'Normal traversal rejected on island '+(i+1));
 assert(traverse(bypass)===0,'Grass bypass incorrectly passed on island '+(i+1));
 assert(traverse(drive.slice(Math.floor(drive.length*.5)))===0,'Skipped start section incorrectly passed on island '+(i+1));
 // Existing regular gate support posts are kept, not placed inside the wheel path.
 let clear=Infinity;let regular=i<6?[-28,28]:i-6>=24?[-47,-16,18,47]:[-40,0,40];
 for(let q of regular)if(q>=b-4&&q<=e+4)for(let side of [-1,1]){
   let px=roadX(i,q)+side*(trailWidth(i,q)+.9);
   for(let zz=q-4;zz<=q+4;zz+=.1)clear=Math.min(clear,Math.hypot(roadX(i,zz)-px,zz-q)-.13);
 }
 assert(clear>1.65,'Existing trail flag blocks mud center line on island '+(i+1));
 return {stage:i+1,gates,begin:b,end:e,sample,footprint};
}

class Evidence{
 constructor(field){this.field=field;this.mask=field.gates.map(()=>0);this.prior=Array(4).fill(null);this.phase=0;}
 release(w){this.prior[w]=null;}
 press(w,x,z,sideBit){
  let f=this.field;if(f.sample(x,z)<.055){this.release(w);return;}
  let to=[x,z],from=this.prior[w]||to,dist=Math.hypot(x-from[0],z-from[1]);
  if(dist>3){from=to;dist=0;}this.prior[w]=to;
  let steps=Math.max(1,Math.ceil(dist/.28));
  for(let n=0;n<=steps;n++){
   let px=lerp(from[0],x,n/steps),pz=lerp(from[1],z,n/steps);
   if(f.sample(px,pz)<.055)continue;
   for(let g=this.phase;g<f.gates.length;g++)if(Math.abs(pz-f.gates[g])<=1.35)this.mask[g]|=sideBit;
  }
  while(this.phase<f.gates.length&&this.mask[this.phase]===3)this.phase++;
 }
 get passed(){return this.mask.filter(x=>x===3).length;}
}
function drive(i,field,offsetAt,step=.15,onlySide=0){
 let e=new Evidence(field),old=0;
 for(let z=field.begin-4;z<=field.end+4;z+=step){
  let x=roadX(i,z),slope=roadX(i,z+.5)-roadX(i,z-.5),norm=Math.hypot(1,slope),offset=offsetAt(z);
  // Actual body center shifted sideways along the road tangent. Four real
  // wheel contacts with normal Cruiser footprint, not hypothetical chassis offsets.
  let cx=x+offset/norm,cz=z-offset*slope/norm;
  if(old<field.gates.length&&Math.abs(cz-field.gates[old])<1.35&&Math.abs(cx-roadX(i,cz))<1.15*projection(i,cz)&&field.footprint(cx,cz))old++;
  for(let wheel=0;wheel<4;wheel++){
   let side=wheel%2===0?1:-1,bit=side===1?1:2,fwd=wheel<2?1.45:-1.35;
   let wx=cx+(side*.88+fwd*slope)/norm,wz=cz+(fwd-side*.88*slope)/norm;
   if(onlySide!==0&&onlySide!==bit){e.release(wheel);continue;}
   if(field.sample(wx,wz)>.035)e.press(wheel,wx,wz,bit);else e.release(wheel);
  }
 }
 return {e,old};
}
let countGates=0,report=[];
for(let i=0;i<50;i++)if(mudStage(i)){
 let f=makeMud(i),normal=drive(i,f,()=>0),single=drive(i,f,()=>0,.15,1),bypass=drive(i,f,()=>7),drift=drive(i,f,()=>1.15);
 assert(normal.e.passed===f.gates.length,'Normal four-tire contact rejected stage '+(i+1));
 assert(single.e.passed===0,'One-side grass shortcut accepted stage '+(i+1));
 assert(bypass.e.passed===0,'Grass bypass accepted stage '+(i+1));
 assert(drift.e.passed===f.gates.length,'Real muddy off-center driving rejected stage '+(i+1));
 // Returning for missed gate credits that gate only, without invalidating
 // later verified sections; contacts may be collected in either direction.
 let rescue=new Evidence(f);for(let g=1;g<f.gates.length;g++)for(let bit of [1,2]){
  let z=f.gates[g];rescue.release(bit);rescue.press(bit,roadX(i,z),z,bit);
 }
 assert(rescue.phase===0&&rescue.passed===f.gates.length-1);
 for(let bit of [1,2]){let z=f.gates[0];rescue.release(bit);rescue.press(bit,roadX(i,z),z,bit);}
 assert(rescue.phase===f.gates.length);
 countGates+=f.gates.length;report.push({stage:i+1,gates:f.gates.length,normal:normal.e.passed,drift:drift.e.passed,oneSide:single.e.passed,bypass:bypass.e.passed});
}
let f=makeMud(0),drift=drive(0,f,z=>1.45*S(-14,-11.9,z));
console.log(JSON.stringify({stage1LastGate:f.gates.at(-1),oldChassisCount:drift.old,newActualTireCount:drift.e.passed,totalMudGates:countGates,report},null,2));
assert(drift.old===5&&drift.e.passed===6,'Stage 1 final missed-gate reproduction failed');
