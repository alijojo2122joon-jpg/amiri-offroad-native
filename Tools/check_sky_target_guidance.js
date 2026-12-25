// Regression for all pending checkpoint, mud, precision, bridge and finish targets.
// Uses exact sampled terrain-support formulas, not rendered Unity or physical driving.
const assert=require('node:assert/strict');
const PI=Math.PI, G=2.5, count=50;
function smooth(a,b,x){let t=Math.min(1,Math.max(0,(x-a)/(b-a)));return t*t*(3-2*t);}
function spec(i){if(i<6)return {j:i,k:-1,r:[0,0,18,12,8,13][i],y:[180,196,212,233,254,280][i],b:[13,63,21,-48,25,34][i],h:[3,5.5,8,0,0,0][i],rx:[88,98,104,106,112,110][i],rz:[94,96,92,95,98,96][i],half:[3.8,3.3,2.85,2.7,2.85,2.65][i]};let j=i-6,k=i===49?5:j%8;
  let r=[18+2*(j%3),-13-2*(j%3),21+2*(j%3),8,19+2*(j%3),24+2*(j%3),-16,16+2*(j%3)][k];
  let y=290+27*Math.sin(j*.31)+8*Math.cos(j*.61),b=[30,42,27,17,22,25,24,31][k]*(Math.floor(j/8)%2===0?1:-1);
  return {j,k,r,y,b,h:k===3?0:2.1+.35*(j%5),rx:94+3*(j%7),rz:96+2*((j*3)%6),half:2.55-.04*(j%5)};}
function baseRoadX(i,z){if(Math.abs(z)>=70)return 0;let {j,k,b}=spec(i),t=(z+70)/140,w=Math.sin(t*PI)**2;
 if(i<6)return i===1||i===3?b*w:b*Math.sin(t*PI*(i===0||i===4?4:i===5?3:2))*w;return k===1?b*w:k===0?b*w*Math.sin(t*PI*3):k===2?b*w*(.78*Math.sin(t*PI*3)+.22*Math.sin(t*PI*5)):k===6?b*w*Math.sin(t*PI*2):b*w*Math.sin(t*PI*2+(j%3-1)*.35);}
function baseRoadY(i,z){let {r,y,h}=spec(i),t=Math.max(0,Math.min(1,(z+70)/140)),w=Math.sin(t*PI);if(i<6)return i>=2?y+r*smooth(-25,40,z):y+h*w*w;return y+r*smooth(-46,46,z)+h*w*w*Math.sin(2*PI*t);}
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
let bump=(newRough?.135:.105)*Math.sin(z*.91+dx*.90+i)+(newRough?.110:.085)*Math.sin(z*.48-dx*1.3+i*.7)+(newRough?.125:.10)*Math.cos(z*.63+dx*.83);
let rut=-(newRough?.205:.16)*Math.exp(-(((Math.abs(dx)-.86)/.75)**2));let camber=.18*Math.sin(z*.16+i*.8)*clamp(dx/Math.max(1,w),-1,1),shoulder=-.56*S(w-.28,w+1.55,Math.abs(dx));return weight*severity*(bump+rut+camber+shoulder);}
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

let seamFix=false;
function rowPoint(i,z,extend=false){
 let a=spec(i),b=spec(i+1),rows=Math.ceil(132/1.8)+1,step=132/(rows-1),f=(extend?(z-84)/132:clamp((z-84)/132,0,1))*(rows-1);
 let j=clamp(Math.floor(f),0,rows-2),u=extend?f-j:clamp(f-j,0,1),curve=i<6?[1.9,-2.3,2.8,-3.1,2.8,-3.1][i]:(a.j%2===0?1:-1)*(3+.65*(a.j%5));
 function row(n){let v=n/(rows-1),w=Math.sin(PI*v)**2;return [curve*w,a.y+a.r+(b.y-a.y-a.r)*v+1.4*w];}
 let r=row(j),s=row(j+1);return {x:lerp(r[0],s[0],u),h:lerp(r[1],s[1],u)};
}
function roadX(i,z){
 if(seamFix&&i>0&&z< -84)return rowPoint(i-1,z+300).x;
 if(seamFix&&i<49&&z>84)return rowPoint(i,z).x;
 return baseRoadX(i,z);
}
function roadY(i,z){
 if(seamFix&&i>0&&z< -77)return lerp(spec(i).y,rowPoint(i-1,z+300,true).h-.055,1-S(-81.5,-77,z));
 if(seamFix&&i<49&&z>77)return lerp(spec(i).y+spec(i).r,rowPoint(i,z,true).h-.055,S(77,81.5,z));
 if(i>0&&z< -84){
  let a=spec(i-1),s=spec(i),u=clamp((z+216)/132,0,1);return lerp(a.y+a.r,s.y,u)+1.4*Math.sin(PI*u)**2;
 }
 return baseRoadY(i,z);
}
function sampleSurface(i,x,z){
 let deck=bridge(i,x,z),idx=z<150?i:i+1,rz=z<150?z:z-300;
 let cap=terrain(idx,x,rz,true);
 let h=Math.max(cap?cap.h:-Infinity,deck?deck.h:-Infinity);
 return Number.isFinite(h)?h:null;
}

seamFix=true;
function worldSupported(i,x,z){
 const idx=clamp(Math.round((z+i*300)/300),0,49),bp=clamp(Math.floor((z+i*300)/300),0,48);
 return surface(idx,x,z+(i-idx)*300)||bridge(bp,x,z+(i-bp)*300)!==null;
}
function routePoint(i,z){
 if(i<49&&z>=84&&z<=216)return {x:rowPoint(i,z).x,z};
 if(i<49&&z>216)return {x:roadX(i+1,z-300),z};
 return {x:roadX(i,z),z};
}
function guide(i,driver,target){
 const min=-84,max=i<49?384:84;
 let near=routePoint(i,clamp(driver.z,min,max)),best=(near.x-driver.x)**2+(near.z-driver.z)**2;
 if(best>2.25)for(let z=Math.max(min,driver.z-18);z<=Math.min(max,driver.z+18);z+=1.5){
  let p=routePoint(i,z),d=(p.x-driver.x)**2+(p.z-driver.z)**2;if(d<best){best=d;near=p;}
 }
 if(best>6.25)return near;
 if(Math.abs(target.z-driver.z)<=5)return target;
 return routePoint(i,near.z+clamp(target.z-near.z,-6,6));
}
let goals=0,cues=0;
for(let i=0;i<50;i++){
 let targets=[];const ordinary=i<6?(i===1?[-12,24]:[-28,28]):i-6>=24?[-47,-16,18,47]:[-40,0,40];
 for(let z of ordinary)targets.push({x:roadX(i,z),z});
 if(mudStage(i)){let b=begin(i),e=end(i),n=Math.max(3,Math.ceil((e-b-4.8)/2.25)+1);for(let k=0;k<n;k++){let z=lerp(b+2.4,e-2.4,k/(n-1));targets.push({x:roadX(i,z),z});}}
 if(i>=6){let kind=(i-6)%3,zs=kind===0?[54,64,74]:kind===1?[74,59]:[68];for(let k=0;k<zs.length;k++){let z=zs[k];targets.push({x:roadX(i,z)+(kind===0?(k%2===0?1.2:-1.2):0),z});}}
 if(i<49)for(let z of [92,150,208,224])targets.push(routePoint(i,z));else targets.push(routePoint(i,68));
 for(let target of targets){
  assert(worldSupported(i,target.x,target.z),'Actual pending marker in void stage '+(i+1)+' '+JSON.stringify(target));goals++;
  for(let z of i<49?[-100,-70,-30,0,65,90,160,225,265,310,390]:[-100,-70,-30,0,65,88])for(let offset of [-8,0,8]){
   let driver={x:routePoint(i,clamp(z,-84,i<49?384:84)).x+offset,z};
   let cue=guide(i,driver,target);assert(worldSupported(i,cue.x,cue.z),'Cue in void stage '+(i+1)+' '+JSON.stringify(cue));cues++;
  }
 }
}
console.log(JSON.stringify({allStages:50,actualGoals:goals,supportedRouteGuidanceCues:cues},null,2));
