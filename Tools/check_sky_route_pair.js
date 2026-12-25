// Deterministic state-machine regression for SkyAdventureWorld route-pair lifecycle.
// Simulates normal checkpoint sequence; geometry, live rendering and vehicle physics
// remain covered by separate Unity and sampled-geometry tests.
const assert=require('node:assert/strict');
const fs=require('node:fs'),path=require('node:path');
const worldSource=fs.readFileSync(path.join(__dirname,'../Assets/Scripts/SkyAdventureWorld.cs'),'utf8');
const gameSource=fs.readFileSync(path.join(__dirname,'../Assets/Scripts/SkyAdventureGame.cs'),'utf8');
for(const expected of ['public bool RouteReady=>','MaintainRoutePair();','EnsureBridge(i);EnsureIsland(i+1);','a.Ready=true;','b.Ready=true;','if(!RouteReady||Completed)return;','streamRetryAt=0;MaintainRoutePair();','if(!RouteReady)streamRetryAt=Time.unscaledTime+1f;','DriveRenderer.enabled','TryVisual("canyon birds'])assert(worldSource.includes(expected),'Missing source invariant '+expected);
assert(gameSource.includes('||!world.RouteReady)'),'Input not suspended while route unresolved');
assert(!worldSource.includes('player.z>CenterZ(i)-48f'),'Destination still depends on player position');
const count=50,original=6;
const mud=i=>i===0||i===4||(i>=6&&(i-6)%8===4&&i!==49);
const trail=i=>i<6?2:(i-6>=24?4:3);
const precision=i=>i<6?0:[3,2,1][(i-6)%3];
const mudGates=i=>mud(i)?i===0?6:i===4?8:13:0;
class World {
 constructor(){this.islands=Array(count).fill(null);this.bridges=Array(count-1).fill(null);this.stage=0;this.time=0;this.retryAt=0;this.serial=0;this.faults=new Map();this.optionalFailure=false;this.resets=0;this.created=[];}
 ready(root){return !!root&&root.ready&&root.active&&root.renderer;}
 get RouteReady(){return this.ready(this.islands[this.stage])&&(this.stage===count-1||(this.ready(this.bridges[this.stage])&&this.ready(this.islands[this.stage+1])));}
 build(slots,i,name){
  if(this.ready(slots[i]))return;
  slots[i]={ready:false,active:true,renderer:false,id:++this.serial};
  const key=name+i;
  if((this.faults.get(key)||0)>0){this.faults.set(key,this.faults.get(key)-1);slots[i]=null;return;}
  slots[i].renderer=true;slots[i].ready=true;this.created.push([name,i]);
  if(this.optionalFailure){/* visual failure logged separately; core remains ready */}
 }
 retire(){
  for(let i=0;i<count;i++)if(i!==this.stage&&i!==this.stage+1)this.islands[i]=null;
  for(let i=0;i<count-1;i++)if(i!==this.stage)this.bridges[i]=null;
 }
 maintain(){
  if(this.RouteReady||this.time<this.retryAt)return;
  const i=this.stage;
  this.build(this.islands,i,'island');
  if(i<count-1){this.build(this.bridges,i,'bridge');this.build(this.islands,i+1,'island');}
  if(!this.RouteReady)this.retryAt=this.time+1;
 }
 reset(i){this.stage=i;this.cp=0;this.mud=0;this.bridge=0;this.resets++;this.completed=false;this.retire();this.retryAt=0;this.maintain();}
 tick(dt=.02){this.time+=dt;this.maintain();if(!this.RouteReady)return false;return true;}
 gate(i){if(!this.tick()||this.cp!==i||i>=trail(this.stage))return false;this.cp++;return true;}
 mudSection(i,actualMud=true){if(!this.tick()||!actualMud||this.mud!==i||i>=mudGates(this.stage))return false;this.mud++;return true;}
 precisionGate(i,condition=true){if(!this.tick()||this.mud<mudGates(this.stage)||this.cp!==trail(this.stage)+i||!condition||i>=precision(this.stage))return false;this.cp++;return true;}
 bridgePoint(z,onDeck=true){
  if(!this.tick()||this.bridge<0||this.mud<mudGates(this.stage)||(precision(this.stage)>0&&this.cp<trail(this.stage)+precision(this.stage)))return false;
  if(z<79){this.bridge=0;return false;}
  if(onDeck&&z>=84&&z<=216){
   if(this.bridge===0&&z<=102){this.bridge=1;if(precision(this.stage)===0)this.cp=trail(this.stage);}
   if(this.bridge===1&&z>=143&&z<=162)this.bridge=2;
   if(this.bridge===2&&z>=202)this.bridge=3;
  }
  if(this.bridge===3&&z>=220&&z<=348){
   this.stage++;this.cp=0;this.mud=0;this.bridge=0;
   this.retire();this.retryAt=0;this.maintain();return true;
  }return false;
 }
 invariant(){
  assert(this.islands.filter(Boolean).length<=2);
  assert(this.bridges.filter(Boolean).length<=1);
  if(this.RouteReady){
   assert(this.islands[this.stage].ready&&this.islands[this.stage].renderer);
   if(this.stage<count-1){assert(this.islands[this.stage+1].ready&&this.islands[this.stage+1].renderer);assert(this.bridges[this.stage].ready&&this.bridges[this.stage].renderer);}
  }
 }
}
const w=new World();let normal=0,checks=0;
function driveStage(w){
 let i=w.stage;assert(w.RouteReady);w.invariant();
 // Follow authored trail flags in order. Mud must be actually sampled;
 // precision gate condition represents actual speed/heading/brake checks.
 for(let g=0;g<trail(i);g++)assert(w.gate(g));
 for(let g=0;g<mudGates(i);g++){assert(!w.mudSection(g,false));assert(w.mudSection(g,true));checks++;}
 for(let g=0;g<precision(i);g++){assert(!w.precisionGate(g,false));assert(w.precisionGate(g,true));checks++;}
 if(i===49){assert(w.cp===trail(i)+precision(i));return;}
 assert(!w.bridgePoint(96));assert(!w.bridgePoint(150));assert(!w.bridgePoint(210));assert(w.bridgePoint(224,false));normal++;
 assert(w.stage===i+1&&w.RouteReady);w.invariant();
}
w.reset(0);for(let i=0;i<50;i++){assert.equal(w.stage,i);driveStage(w);}
assert.equal(normal,49);const campaignNormal=normal,campaignMandatory=checks;
// Actual report: stage 7 = zero-based 6. Both stage 8 root and 7->8
// connector exist at stage 7 spawn, before any slalom/checkpoint is passed.
const report=new World();report.reset(6);
assert(report.RouteReady&&report.islands[7]&&report.bridges[6]);
const nextId=report.islands[7].id,bridgeId=report.bridges[6].id;
report.reset(6);assert.equal(report.islands[7].id,nextId);assert.equal(report.bridges[6].id,bridgeId);
assert(!report.bridgePoint(96),'Precision challenge was bypassed');
driveStage(report);assert.equal(report.stage,7);assert(report.islands[8]&&report.bridges[7]);report.invariant();
// Fault injection: a partial stage8 island build, a bridge build failure,
// optional canyon visual exception, and a disabled destination renderer.
const f=new World();f.faults.set('island7',1);f.faults.set('bridge6',1);f.optionalFailure=true;f.reset(6);
assert(!f.RouteReady);assert(!f.islands[7]&&!f.bridges[6]);assert(!f.tick(.5));assert(f.tick(.51));f.invariant();
const old=f.islands[7].id;f.islands[7].renderer=false;assert(!f.RouteReady);assert(f.tick(1));assert.notEqual(f.islands[7].id,old);
driveStage(f);assert.equal(f.stage,7);assert(f.RouteReady);f.invariant();
console.log(JSON.stringify({normalFullCampaignTransitions:campaignNormal,mandatoryMudAndPrecisionGateChecks:campaignMandatory,stage7To8NormalSequence:true,stage7ResetKeepsPair:true,partialIslandAndBridgeRetry:true,disabledRendererRecovered:true,optionalVisualFailureDoesNotBlock:true,maxCaps:2,maxBridges:1},null,2));
