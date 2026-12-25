// Offline route regression. Mirrors active C# domain, deck triangle rows, and phase regions.
// Checks support and approximate kinematic footprints, not Unity rigid-body traction or visuals.
const assert=require('node:assert/strict');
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

function bridge(i,x,z){
 const a=spec(i),b=spec(i+1),start=84,end=216,rows=Math.ceil(132/1.8)+1,step=132/(rows-1);
 if(z<start||z>end)return null;
 let f=(z-start)/step,j=Math.min(rows-2,Math.floor(f)),u=Math.max(0,Math.min(1,f-j));
 let curve=i<6?[1.9,-2.3,2.8,-3.1,2.8,-3.1][i]:(a.j%2===0?1:-1)*(3+.65*(a.j%5));
 let half=i<6?[2.75,1.72,1.95,1.72,1.60,1.72][i]:a.k===1||a.k===6?1.60:a.k===5?1.76:1.80+.05*(a.j%3);
 function row(n){let v=n/(rows-1),w=Math.sin(PI*v)**2;return [curve*w,a.y+a.r+(b.y-a.y-a.r)*v+1.4*w];}
 let r=row(j),s=row(j+1),cx=r[0]*(1-u)+s[0]*u,h=r[1]*(1-u)+s[1]*u;
 return Math.abs(x-cx)<=half?{cx,h,half,grade:Math.abs(s[1]-r[1])/step}:null;
}
function worldSupport(i,x,z){
 // At seam, the island and bridge overlap. Native spatial sampling picks
 // exactly one nearest island and one floor-indexed bridge.
 let stage=Math.max(0,Math.min(49,Math.round((z+i*300)/300)));
 let bp=Math.max(0,Math.min(48,Math.floor((z+i*300)/300)));
 return surface(stage,x,z+(i-stage)*300)||bridge(bp,x,z+(i-bp)*300)!==null;
}
let wheelSamples=0,bridgeSamples=0,bridgeGrade=0,precisionChecks=0,seamChecks=0;
for(let i=0;i<50;i++){
 // Actual cap triangulation + boardwalk validity. Four wheel points of
 // a generous 2.30m track x 3.10m wheelbase rotated to the road tangent.
 for(let z=-84;z<=84;z+=.125){
  let x=roadX(i,z),slope=roadX(i,z+.5)-roadX(i,z-.5),norm=Math.hypot(1,slope);
  for(let side of [-1.15,1.15])for(let f of [-1.55,1.55]){
   let px=x+(side+f*slope)/norm,pz=z+(f-side*slope)/norm;
   assert(worldSupport(i,px,pz),'Unsupported wheel stage '+(i+1)+' z '+z);
   wheelSamples++;
  }
 }
 if(i<49){
  let a=spec(i),b=spec(i+1),curve=i<6?[1.9,-2.3,2.8,-3.1,2.8,-3.1][i]:(a.j%2===0?1:-1)*(3+.65*(a.j%5));
  let center=z=>curve*Math.sin(PI*Math.max(0,Math.min(1,(z-84)/132)))**2;
  for(let z=80;z<=220;z+=.125){
   let x=center(z),slope=center(z+.5)-center(z-.5),norm=Math.hypot(1,slope);
   for(let side of [-1.15,1.15])for(let f of [-1.55,1.55]){
    let px=x+(side+f*slope)/norm,pz=z+(f-side*slope)/norm;
    assert(worldSupport(i,px,pz),'Unsupported bridge wheel '+(i+1)+' z '+z);
    bridgeSamples++;
    if(z<=88||z>=212)seamChecks++;
   }
   if(z>=84&&z<=216){let sample=bridge(i,x,z);assert(sample);bridgeGrade=Math.max(bridgeGrade,sample.grade);}
  }
  assert(Math.abs(bridge(i,0,84).h-roadY(i,84))<1e-7);
  assert(Math.abs(bridge(i,0,216).h-roadY(i+1,-84))<1e-7);
 }
 if(i>=6){
  let kind=(i-6)%3,zs=kind===0?[54,64,74]:kind===1?[74,59]:[68];
  for(let n=0;n<zs.length;n++){
   let z=zs[n],x=roadX(i,z)+(kind===0?(n%2===0?1.2:-1.2):0);
   for(let side of [-1.15,1.15])for(let f of [-1.55,1.55]){
    let slope=roadX(i,z+.5)-roadX(i,z-.5),norm=Math.hypot(1,slope);
    assert(worldSupport(i,x+(side+f*slope)/norm,z+(f-side*slope)/norm),'Precision wheel unsupported stage '+(i+1));precisionChecks++;
   }
  }
 }
}
assert(bridgeGrade<.32);
console.log(JSON.stringify({stages:50,bridges:49,wheelSamples,bridgeSamples,seamChecks,precisionChecks,maxBridgeGradePercent:+(bridgeGrade*100).toFixed(2)},null,2));
// Progression regression: old narrow destination trigger, skipped regular
// flags, frame step larger than one gate zone, deliberate precision lock.
function traverse(i,frames,precisionDone){
 let phase=0,advanced=false,old=frames[0];
 for(let z of frames.slice(1)){
  let n=Math.abs(z-old)<=25?Math.max(1,Math.ceil(Math.abs(z-old)/1.5)):1;
  if(Math.abs(z-old)>25)old=z;
  if(i>=6&&!precisionDone){phase=0;old=z;continue;}
  for(let k=1;k<=n;k++){
   const p=old+(z-old)*k/n;
   if(p<79)phase=0;
   if(p>=84&&p<=216){
    if(!phase&&p<=102)phase=1;
    if(phase===1&&p>=143&&p<=162)phase=2;
    if(phase===2&&p>=202)phase=3;
   }
   if(phase===3&&p>=220&&p<=348){advanced=true;break;}
  }
  old=z;
 }
 return advanced;
}
for(let i=0;i<49;i++){
 let frames=[78,99,122,145,168,191,214,237,260];
 assert(traverse(i,frames,true),'High-speed gate sweep failed '+i);
 assert(!traverse(i,[78,245],true),'Teleport incorrectly passed '+i);
 if(i>=6)assert(!traverse(i,frames,false),'Skipped precision task incorrectly passed '+i);
}
console.log('49 high-speed legal bridge traversals; 49 teleport rejections; 43 incomplete precision bridge rejections.');
