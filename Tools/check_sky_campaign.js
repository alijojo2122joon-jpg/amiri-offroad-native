// Offline numerical reference checks for the authored 44 new Sky Journey stages.
// Mirrors the layout formulas and triangle-domain test. It does not replace
// a Unity build, vehicle traversal, or actual terrain/texture rendering.
const assert=require('node:assert/strict');
const PI=Math.PI, G=2.5, count=50;
function smooth(a,b,x){let t=Math.min(1,Math.max(0,(x-a)/(b-a)));return t*t*(3-2*t);}
function spec(i){let j=i-6,k=i===49?5:j%8;
  let r=[18+2*(j%3),-13-2*(j%3),21+2*(j%3),8,19+2*(j%3),24+2*(j%3),-16,16+2*(j%3)][k];
  let y=290+27*Math.sin(j*.31)+8*Math.cos(j*.61),b=[30,42,27,17,22,25,24,31][k]*(Math.floor(j/8)%2===0?1:-1);
  return {j,k,r,y,b,h:k===3?0:2.1+.35*(j%5),rx:94+3*(j%7),rz:96+2*((j*3)%6),half:2.55-.04*(j%5)};}
function roadX(i,z){if(Math.abs(z)>=70)return 0;let {j,k,b}=spec(i),t=(z+70)/140,w=Math.sin(t*PI)**2;
 return k===1?b*w:k===0?b*w*Math.sin(t*PI*3):k===2?b*w*(.78*Math.sin(t*PI*3)+.22*Math.sin(t*PI*5)):k===6?b*w*Math.sin(t*PI*2):b*w*Math.sin(t*PI*2+(j%3-1)*.35);}
function roadY(i,z){let {r,y,h}=spec(i),t=Math.max(0,Math.min(1,(z+70)/140)),w=Math.sin(t*PI);return y+r*smooth(-46,46,z)+h*w*w*Math.sin(2*PI*t);}
function trailWidth(i,z){let {half,j}=spec(i),weight=smooth(-59,-49,z)*(1-smooth(53,65,z)),t=weight*(.76+.24*Math.sin(z*.23+i)),narrow=2.05+.035*(j%4),d=roadX(i,z+.5)-roadX(i,z-.5);
 return (half+(narrow-half)*t)*Math.hypot(1,d);}
function valid(i,x,z){let {rx,rz,k,b}=spec(i),nx=x/rx,nz=z/rz,a=Math.atan2(nz,nx),e=1+.055*Math.sin(a*3+i*.91)+.035*Math.cos(a*7+i*.8);
 if(Math.abs(x)<14&&Math.abs(z)>72)e=Math.max(e,1.005);
 if(Math.hypot(nx,nz)>e)return false;
 if(k===1||k===6){let side=b>=0?1:-1,cut=smooth(-46,-30,z)*(1-smooth(30,47,z)),v=side*roadX(i,z)+trailWidth(i,z)+5.4,edge=rx*1.2+(v-rx*1.2)*cut;if(side*x>edge)return false;}
 return true;}
function supported(i,x,z){let {rx,rz}=spec(i),ex=Math.ceil(rx*1.12/G)*G,ez=Math.ceil(rz*1.12/G)*G,fx=(x+ex)/G,fz=(z+ez)/G,ix=Math.floor(fx),iz=Math.floor(fz),u=fx-ix,v=fz-iz,a=ix*G-ex,b=iz*G-ez;
 return u+v<=1?valid(i,a,b)&&valid(i,a,b+G)&&valid(i,a+G,b):valid(i,a+G,b)&&valid(i,a,b+G)&&valid(i,a+G,b+G);}
let samples=0,maxGrade=0,maxBridge=0,minRadius=Infinity,minWidth=Infinity,minY=Infinity,maxY=-Infinity;
for(let i=6;i<count;i++){let s=spec(i);minY=Math.min(minY,s.y);maxY=Math.max(maxY,s.y);
 assert(Number.isFinite(s.y)&&s.y>=250&&s.y<=330);assert.equal(roadX(i,-84),0);assert.equal(roadX(i,84),0);
 assert(Math.abs(roadY(i,-84)-s.y)<1e-8);assert(Math.abs(roadY(i,84)-s.y-s.r)<1e-8);
 let gates=i-6>=24?[-47,-16,18,47]:[-40,0,40];assert(gates.every((x,j)=>!j||x>gates[j-1]));
 for(let z=-84;z<=84;z+=.25){let x=roadX(i,z),w=trailWidth(i,z);
   for(let side of [-.75,0,.75]){assert(supported(i,x+side*w,z),`Island ${i+1} has no driving triangle at z=${z} x=${x+side*w}`);samples++;}
   if(Math.abs(z)<=75){let dx=(roadX(i,z+.05)-roadX(i,z-.05))/.1,dd=(roadX(i,z+.05)-2*x+roadX(i,z-.05))/.0025,dy=(roadY(i,z+.05)-roadY(i,z-.05))/.1;
    maxGrade=Math.max(maxGrade,Math.abs(dy)/Math.hypot(dx,1));minRadius=Math.min(minRadius,(1+dx*dx)**1.5/Math.max(Math.abs(dd),1e-10));
    minWidth=Math.min(minWidth,w/Math.hypot(1,roadX(i,z+.5)-roadX(i,z-.5)));}
 }
 if(i<count-1){let next=spec(i+1);maxBridge=Math.max(maxBridge,(Math.abs(next.y-s.y-s.r)+1.4*PI)/132);}
}
assert(maxGrade<.43);assert(minRadius>5.9);assert(maxBridge<.32);assert(minWidth>=2.04);
console.log(JSON.stringify({addedIslands:44,totalIslands:count,bridges:count-1,triangleSupportSamples:samples,minProjectedHalfWidthM:+minWidth.toFixed(3),tightestAnalyticTurnRadiusM:+minRadius.toFixed(2),maxAnalyticCenterGradePercent:+(maxGrade*100).toFixed(1),maxAnalyticBridgeGradePercent:+(maxBridge*100).toFixed(1),elevationRangeM:[+minY.toFixed(1),+maxY.toFixed(1)],scope:"geometric profile + triangle existence; Unity/device play test required"},null,2));

let precisionGates=0,precisionTriangleChecks=0;
for(let i=6;i<count;i++){
 const kind=(i-6)%3,zs=kind===0?[54,64,74]:kind===1?[74,59]:[68];
 for(let k=0;k<zs.length;k++){
   const z=zs[k],x=roadX(i,z)+(kind===0?(k%2===0?1.2:-1.2):0);
   precisionGates++;
   for(const dx of [-1.65,0,1.65])for(const dz of [-1.35,0,1.35]){
     assert(supported(i,x+dx,z+dz),`Precision gate lacks terrain on island ${i+1}`);
     precisionTriangleChecks++;
   }
 }
}
assert.equal(precisionGates,89);assert.equal(precisionTriangleChecks,801);
console.log(JSON.stringify({precisionGates,precisionTriangleChecks,scope:"geometry only; speed, reversing, parking hold and camera must be tested in Unity"},null,2));
