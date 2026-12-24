// Reuse the user's actual source drawing operations via a deterministic SVG Canvas shim.
const fs=require('fs'),path=require('path'),crypto=require('crypto');
const sharp=require('/opt/codex/runtimes/codex-primary-runtime/dependencies/node/node_modules/sharp');
const src=fs.readFileSync(process.argv[2],'utf8');
const rand=src.slice(src.indexOf('function mulberry32('),src.indexOf('\n',src.indexOf('function mulberry32(')));
let atlas=src.slice(src.indexOf('function treeAtlas('),src.indexOf('const TEX={leaf:treeAtlas'));
atlas=atlas.slice(0,atlas.indexOf('  const t=new THREE.CanvasTexture(c)'))+'return c;}';
function canvas(){
  let output=[],tx=0,ty=0,stack=[],lines=[],clip=false;
  const o={width:512,height:512,getContext(){return ctx;},get svg(){return '<svg xmlns="http://www.w3.org/2000/svg" width="512" height="512" viewBox="0 0 512 512"><defs><clipPath id="leaves"><rect x="64" y="0" width="448" height="512"/></clipPath></defs>'+output.join('')+'</svg>';}};
  const emit=s=>output.push(clip?'<g clip-path="url(#leaves)">'+s+'</g>':s);
  const ctx={fillStyle:'#000',strokeStyle:'#000',globalAlpha:1,lineWidth:1,save(){stack.push([tx,ty,clip,this.fillStyle,this.strokeStyle,this.globalAlpha,this.lineWidth]);},restore(){[tx,ty,clip,this.fillStyle,this.strokeStyle,this.globalAlpha,this.lineWidth]=stack.pop();},beginPath(){lines=[];},rect(){},clip(){clip=true;},translate(x,y){tx+=x;ty+=y;},fillRect(x,y,w,h){emit('<rect x="'+(x+tx)+'" y="'+(y+ty)+'" width="'+w+'" height="'+h+'" fill="'+this.fillStyle+'" opacity="'+this.globalAlpha+'"/>');},moveTo(x,y){lines.push('M'+(x+tx)+' '+(y+ty));},lineTo(x,y){lines.push('L'+(x+tx)+' '+(y+ty));},stroke(){emit('<path d="'+lines.join(' ')+'" fill="none" stroke="'+this.strokeStyle+'" stroke-width="'+this.lineWidth+'" opacity="'+this.globalAlpha+'"/>');},ellipse(x,y,rx,ry,ang){lines=[x+tx,y+ty,rx,ry,ang*180/Math.PI];},fill(){let [x,y,rx,ry,a]=lines;emit('<ellipse cx="'+x+'" cy="'+y+'" rx="'+rx+'" ry="'+ry+'" transform="rotate('+a+' '+x+' '+y+')" fill="'+this.fillStyle+'" opacity="'+this.globalAlpha+'"/>');}};
  return o;
}
const gen=new Function('document',rand+'\n'+atlas+'\nreturn treeAtlas;')({createElement:canvas});
(async()=>{let layers=[],stats={};for(const [kind,x,y] of [['leaf',0,0],['birch',512,0],['needle',0,512]]){
  let png=await sharp(Buffer.from(gen(kind).svg)).png().toBuffer();
  stats[kind]={atlasOrigin:[x,y],pngSha256:crypto.createHash('sha256').update(png).digest('hex')};
  layers.push({input:png,left:x,top:y});
}
const target=path.resolve(__dirname,'../Assets/Resources/Woodland');
await sharp({create:{width:1024,height:1024,channels:4,background:{r:0,g:0,b:0,alpha:0}}}).composite(layers).png().toFile(path.join(target,'OriginalWoodland.png'));
stats.atlasSha256=crypto.createHash('sha256').update(fs.readFileSync(path.join(target,'OriginalWoodland.png'))).digest('hex');
fs.writeFileSync(path.join(target,'WoodlandSource.json'),JSON.stringify(stats,null,2)+'\n'); console.log(stats);
})().catch(e=>{console.error(e);process.exit(1)});
