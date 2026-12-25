// Regenerate Covenant's original terrain, preserving the documented world anchors.
// Usage: node scripts/Generate-Geography.mjs <original-r16-directory> <empty-output-directory>
import fs from 'node:fs';
import path from 'node:path';
function reshape(old) {
const W=1537,H=1025, CW=769,CH=513, N=CW*CH, S=18, SCALE=180;
const clamp=(x,a,b)=>Math.max(a,Math.min(b,x)), mix=(a,b,t)=>a+(b-a)*t, sm=(a,b,x)=>{let t=clamp((x-a)/(b-a),0,1);return t*t*(3-2*t)}, fade=t=>t*t*t*(t*(t*6-15)+10);
function hash(x,y,seed){let n=(Math.imul(x,374761393)+Math.imul(y,668265263)+Math.imul(seed,1274126177))|0;n=Math.imul(n^(n>>>13),1274126177);return ((n^(n>>>16))>>>0)/4294967295*2-1}
function noise(x,z,seed){let i=Math.floor(x),j=Math.floor(z),u=fade(x-i),v=fade(z-j);return mix(mix(hash(i,j,seed),hash(i+1,j,seed),u),mix(hash(i,j+1,seed),hash(i+1,j+1,seed),u),v)}
function fbm(x,z,scale,seed,oct=4){let a=1,v=0,s=0;for(let k=0;k<oct;k++){v+=a*noise(x/scale,z/scale,seed+k*19);s+=a;a*=.50;scale*=.51}return v/s}
function sample(a,w,h,x,z){x=clamp(x,0,w-1.000001);z=clamp(z,0,h-1.000001);let i=Math.floor(x),j=Math.floor(z),u=x-i,v=z-j,k=j*w+i;return mix(mix(a[k],a[k+1],u),mix(a[k+w],a[k+w+1],u),v)}
const oldAt=(x,z)=>sample(old,W,H,x/2,z/2);
const anchors=[[640,1250,135],[1400,1300,65],[330,1360,45],[830,1560,22],[875,1370,32],[1140,830,70],[820,620,60],[1200,510,55],[1100,270,50],[1470,750,65],[760,990,45],[1330,1060,35],[1580,1090,65],[2650,950,135],[2480,660,55],[2850,620,40]];
// Existing shoreline anchoring near six ports; retain the original shoreline locally.
for(let [x,z,dir] of [[1650,880,1],[1550,430,1],[2550,850,-1],[2560,520,-1],[1650,1360,1],[2600,1650,-1]]){for(let i=0;i<400&&oldAt(x,z)>19;i++)x+=2*dir;anchors.push([x,z,54])}
function keep(x,z){let k=0;for(let [cx,cz,r] of anchors){let d=Math.hypot(x-cx,z-cz);if(d<r*1.65)k=Math.max(k,1-sm(r*.45,r*1.65,d))}return k}
const mainRiver=[[880,1570],[950,1440],[1010,1270],[940,1060],[1030,870],[965,650],[1060,450],[1005,270],[1010,40]], tributary=[[1390,1370],[1260,1180],[1150,990],[1030,870]];
function distancePolyline(x,z,pts){let d=1e9;for(let i=1;i<pts.length;i++){let [ax,az]=pts[i-1],[bx,bz]=pts[i],dx=bx-ax,dz=bz-az,t=clamp(((x-ax)*dx+(z-az)*dz)/(dx*dx+dz*dz),0,1);d=Math.min(d,Math.hypot(x-ax-t*dx,z-az-t*dz))}return d}
const coarse=new Float32Array(N),base=new Float32Array(N),protect=new Float32Array(N),water=new Uint8Array(N);
for(let j=0;j<CH;j++)for(let i=0;i<CW;i++){const k=j*CW+i,x=i*4,z=j*4,b=oldAt(x,z),p=keep(x,z),f=1-p*.86;protect[k]=p;base[k]=b;
 let wx=x+f*(62*fbm(x,z,310,101)+22*fbm(x,z,86,181)),wz=z+f*(62*fbm(x,z,290,201)+22*fbm(x,z,82,281));
 let h=oldAt(wx,wz), land=sm(16,34,h),up=sm(34,102,h),coastal=1-sm(10,24,Math.abs(b-S));
 // Nearshore variations: irregular headlands, beaches, and protected harbor approaches.
 h += f*coastal*(7.8*fbm(x,z,110,351,4)+3.3*fbm(x,z,42,372,3));
 const n1=fbm(x+.32*z,z-.20*x,205,401,5), n2=fbm(x-.42*z,z+.20*x,94,501,4);
 const ridge=(1-Math.abs(noise((x+.30*z)/109,(z-.23*x)/210,601)))*.62+(1-Math.abs(noise((x-.46*z)/51,(z+.35*x)/115,602)))*.38;
 const asperity=fbm(x,z,35,701,3);
 const low=(6.5*n1+6*n2+3.8*asperity), high=27*(ridge-.58)+28*n1+12*n2+7*asperity;
 h += f*land*(low+up*high);
 // Broad asymmetric mountain shoulders; preserve the existing summit locations and retain safe altitude range.
 h += f*up*8*(1-sm(125,173,h));
 // The authored river corridor remains low and continuous; it is carved to exact water levels by the existing assembler.
 const d=Math.min(distancePolyline(x,z,mainRiver),distancePolyline(x,z,tributary));
 if(d<92&&h>20) h-=f*land*(3+4*up)*(1-sm(12,92,d));
 // Maintain separation of two landmasses and a connected land interior.
 if(b>28)h=Math.max(S+1.5,h);if(b<7)h=Math.min(S-3,h);
 h=mix(h,b,p*.83);coarse[k]=clamp(h,2.5,176); water[k]=coarse[k]<=S?1:0;
}
const dirs=[[-1,0],[1,0],[0,-1],[0,1],[-1,-1],[-1,1],[1,-1],[1,1]];
function route(a){
 const seen=new Uint8Array(N),parent=new Int32Array(N).fill(-1),levels=new Float32Array(N),order=new Int32Array(N);
 const heap=new Int32Array(N),hp=new Float32Array(N);let size=0,count=0;
 function push(k,l){let i=size++;while(i>0){let p=(i-1)>>1;if(hp[p]<=l)break;heap[i]=heap[p];hp[i]=hp[p];i=p}heap[i]=k;hp[i]=l}
 function pop(){let k=heap[0],l=hp[0],n=heap[--size],v=hp[size];if(size){let i=0;while(true){let c=i*2+1;if(c>=size)break;if(c+1<size&&hp[c+1]<hp[c])c++;if(hp[c]>=v)break;heap[i]=heap[c];hp[i]=hp[c];i=c}heap[i]=n;hp[i]=v}return [k,l]}
 for(let j=0;j<CH;j++)for(let i=0;i<CW;i++){let k=j*CW+i;if(a[k]<=S||i===0||j===0||i===CW-1||j===CH-1){seen[k]=1;levels[k]=a[k];push(k,a[k])}}
 while(size){let [k,l]=pop();order[count++]=k;let x=k%CW,z=(k/CW)|0;for(let [dx,dz] of dirs){let i=x+dx,j=z+dz;if(i<0||i>=CW||j<0||j>=CH)continue;let q=j*CW+i;if(seen[q])continue;seen[q]=1;parent[q]=k;let f=Math.max(a[q],l+.0015);levels[q]=f;push(q,f)}}
 const acc=new Float32Array(N);for(let i=0;i<N;i++)acc[i]=a[i]>S?1:0;for(let n=count-1;n>=0;n--){let k=order[n],p=parent[k];if(p>=0)acc[p]+=acc[k]}
 return {acc,parent,levels,count};
}
function blur(a,passes=1){let src=a;for(let p=0;p<passes;p++){let out=new Float32Array(N);for(let j=0;j<CH;j++)for(let i=0;i<CW;i++){let k=j*CW+i,sum=4*src[k],w=4;for(let [dx,dz] of dirs){let x=i+dx,z=j+dz;if(x<0||x>=CW||z<0||z>=CH)continue;let weight=dx&&dz?1:2;sum+=weight*src[z*CW+x];w+=weight}out[k]=sum/w}src=out}return src}
// Stream-power erosion routed by a priority flood, with widening by surrounding material removal.
for(let pass=0;pass<3;pass++){
 const {acc,parent}=route(coarse),cut=new Float32Array(N);
 for(let k=0;k<N;k++){if(coarse[k]<=S+1||parent[k]<0)continue;let dp=coarse[k]-coarse[parent[k]],area=acc[k]*16,power=sm(160,2200,area),large=sm(1500,18000,area),alt=sm(29,100,coarse[k]);
 let depth=(1.0+2.4*alt)*power+(2.8+2.3*alt)*large;depth*=.42+.58*sm(.02,2.0,dp);
 cut[k]=depth*(1-.88*protect[k])*sm(S+1,S+13,coarse[k]);}
 const valley=blur(cut,3);for(let k=0;k<N;k++){if(coarse[k]<=S)continue;let loss=cut[k]*.50+valley[k]*.85;coarse[k]=Math.max(S+.06,coarse[k]-loss);}
}
// Hydraulic particle erosion: water follows local gradients, transports sediment and deposits as it loses energy.
let rng=912734811;function rand(){rng^=rng<<13;rng^=rng>>>17;rng^=rng<<5;return (rng>>>0)/4294967296}
function deposit(x,z,amount){let ix=Math.floor(x),iz=Math.floor(z),u=x-ix,v=z-iz,k=iz*CW+ix;for(let [q,w] of [[k,(1-u)*(1-v)],[k+1,u*(1-v)],[k+CW,(1-u)*v],[k+CW+1,u*v]])coarse[q]+=amount*w*(1-.92*protect[q]);}
for(let n=0;n<175000;n++){let x=2+rand()*(CW-5),z=2+rand()*(CH-5);if(sample(coarse,CW,CH,x,z)<S+3)continue;let vx=0,vz=0,speed=1,waterAmount=1,sediment=0;
 for(let life=0;life<36;life++){let ix=x|0,iz=z|0,u=x-ix,v=z-iz,k=iz*CW+ix;if(x<2||z<2||x>=CW-2||z>=CH-2||coarse[k]<S+.3)break;
 let h=sample(coarse,CW,CH,x,z),gx=(1-v)*(coarse[k+1]-coarse[k])+v*(coarse[k+CW+1]-coarse[k+CW]),gz=(1-u)*(coarse[k+CW]-coarse[k])+u*(coarse[k+CW+1]-coarse[k+1]);
 vx=.24*vx-.76*gx;vz=.24*vz-.76*gz;let len=Math.hypot(vx,vz);if(len<.0001)break;vx/=len;vz/=len;let nx=x+vx,nz=z+vz;if(nx<2||nz<2||nx>=CW-2||nz>=CH-2)break;let nh=sample(coarse,CW,CH,nx,nz),dh=nh-h,capacity=Math.max(-dh,.02)*speed*waterAmount*1.75;
 if(sediment>capacity||dh>0){let amt=dh>0?Math.min(sediment,dh):.25*(sediment-capacity);deposit(x,z,amt);sediment-=amt;}else{let amt=Math.min((capacity-sediment)*.24,-dh*.45,.75);if(amt>0){let actual=0;for(let [dx,dz,w] of [[0,0,.28],[-1,0,.12],[1,0,.12],[0,-1,.12],[0,1,.12],[-1,-1,.06],[1,-1,.06],[-1,1,.06],[1,1,.06]]){let q=k+dz*CW+dx,e=Math.min(amt*w*(1-.94*protect[q]),Math.max(0,coarse[q]-S-.03));coarse[q]-=e;actual+=e}sediment+=actual;}}
 speed=Math.sqrt(Math.max(.02,speed*speed-dh*.7));waterAmount*=.965;x=nx;z=nz;if(waterAmount<.16)break;
 }
}
// Thermal transport prevents needle-like numerical artifacts; slopes above 40 degrees lose loose material.
for(let pass=0;pass<3;pass++){let delta=new Float32Array(N);for(let j=1;j<CH-1;j++)for(let i=1;i<CW-1;i++){let k=j*CW+i;if(coarse[k]<S+2||protect[k]>.8)continue;let q=k,best=0;for(let [dx,dz] of dirs){let v=k+dz*CW+dx,ex=coarse[k]-coarse[v]-Math.hypot(dx,dz)*4*.84;if(ex>best){best=ex;q=v}}if(q!==k&&coarse[q]>S){let v=best*.18*(1-protect[k])*(1-protect[q]);delta[k]-=v;delta[q]+=v}}for(let k=0;k<N;k++)coarse[k]+=delta[k]}
// Fine-scale relief, restrained where terrain is flat and at shoreline; continuous across tile boundaries.
const out=new Float32Array(W*H);for(let j=0;j<H;j++)for(let i=0;i<W;i++){let x=i*2,z=j*2,k=j*W+i,h=sample(coarse,CW,CH,i/2,j/2),p=sample(protect,CW,CH,i/2,j/2),b=old[k],detail=fbm(x,z,19,993,3),relief=sm(37,110,h);h+=(.65+2.3*relief)*detail*(1-p*.9)*sm(S+1,S+6,h);let edge=Math.min(x,3072-x,z,2048-z);let band=59+12*Math.sin((x+z)/63)+7*Math.sin((x-z)/22);let t=clamp(edge/band,0,1);t=t*t*(3-2*t);h=Math.min(h,8+(h-8)*t);out[k]=clamp(h,2.0,177);}
return out;
}

function png(w,h,bit,type,raw){const tab=new Uint32Array(256);for(let i=0;i<256;i++){let c=i;for(let j=0;j<8;j++)c=c&1?0xedb88320^(c>>>1):c>>>1;tab[i]=c>>>0}
const u32=(x)=>[x>>>24,(x>>>16)&255,(x>>>8)&255,x&255];function chunk(t,data){let r=new Uint8Array(12+data.length);r.set(u32(data.length));for(let i=0;i<4;i++)r[4+i]=t.charCodeAt(i);r.set(data,8);let c=0xffffffff;for(let i=4;i<8+data.length;i++)c=tab[(c^r[i])&255]^(c>>>8);r.set(u32((c^0xffffffff)>>>0),8+data.length);return r}
let z=new Uint8Array(raw.length+Math.ceil(raw.length/65535)*5+6);z.set([120,1]);let p=2;let a=1,b=0;for(let i=0;i<raw.length;i++){a=(a+raw[i])%65521;b=(b+a)%65521}for(let i=0;i<raw.length;i+=65535){let n=Math.min(65535,raw.length-i);z[p++]=i+n===raw.length?1:0;z[p++]=n&255;z[p++]=n>>>8;z[p++]=(~n)&255;z[p++]=((~n)>>>8)&255;z.set(raw.subarray(i,i+n),p);p+=n}z.set(u32((b<<16)|a),p);let hdr=new Uint8Array(13);hdr.set(u32(w));hdr.set(u32(h),4);hdr[8]=bit;hdr[9]=type;let parts=[new Uint8Array([137,80,78,71,13,10,26,10]),chunk("IHDR",hdr),chunk("IDAT",z),chunk("IEND",new Uint8Array())];let out=new Uint8Array(parts.reduce((a,b)=>a+b.length,0)),pos=0;for(let x of parts){out.set(x,pos);pos+=x.length}return out}

const W=1537,H=1025,RES=257,MAX=180;
const [src,out]=process.argv.slice(2).map(p=>path.resolve(p));
if(!src||!out||src===out)throw new Error("Specify distinct source and empty output directories.");
if(fs.existsSync(out)&&fs.readdirSync(out).length)throw new Error("Output directory must be empty.");
const original=new Float32Array(W*H), seen=new Uint8Array(W*H);
for(let z=0;z<4;z++)for(let x=0;x<6;x++){
  const b=fs.readFileSync(path.join(src,`tile_${x}_${z}.r16`));
  if(b.length!==RES*RES*2)throw new Error("Invalid source tile size");
  for(let j=0;j<RES;j++)for(let i=0;i<RES;i++){
    const v=b.readUInt16LE((j*RES+i)*2),k=(z*256+j)*W+x*256+i,h=Math.fround(v*MAX/65535);
    if(seen[k]&&original[k]!==h)throw new Error("Mismatched source seam");
    original[k]=h;seen[k]=1;
  }
}
const g=reshape(original),q=new Uint16Array(W*H);
for(let i=0;i<g.length;i++)q[i]=Math.round(g[i]/MAX*65535);
fs.mkdirSync(out,{recursive:true});
for(let z=0;z<4;z++)for(let x=0;x<6;x++){
 const b=Buffer.alloc(RES*RES*2);
 for(let j=0;j<RES;j++)for(let i=0;i<RES;i++)b.writeUInt16LE(q[(z*256+j)*W+x*256+i],(j*RES+i)*2);
 fs.writeFileSync(path.join(out,`tile_${x}_${z}.r16`),b);
}
const rows=new Uint8Array(H*(W*2+1));for(let j=0;j<H;j++)for(let i=0;i<W;i++){let v=q[(H-1-j)*W+i],p=j*(W*2+1)+1+i*2;rows[p]=v>>>8;rows[p+1]=v&255}
fs.writeFileSync(path.join(out,"heightmap.png"),png(W,H,16,0,rows));
const PW=769,PH=513,clamp=(v,a,b)=>Math.max(a,Math.min(b,v)), mix=(a,b,t)=>a+(b-a)*t;
function shade(g,contours){
 const out=new Uint8Array(PH*(PW*3+1)); const palette=[[2,[16,45,62]],[18,[49,91,110]],[18.005,[211,198,157]],[23,[190,189,132]],[36,[142,164,107]],[55,[119,149,93]],[80,[155,150,109]],[110,[151,137,120]],[145,[190,180,157]],[180,[237,231,217]]];
 for(let j=0;j<PH;j++)for(let i=0;i<PW;i++){let x=i*2,z=(PH-1-j)*2,k=z*W+x,h=g[k],ii=Math.max(0,x-2),jj=Math.max(0,z-2),dx=(g[z*W+Math.min(W-1,x+2)]-g[z*W+ii])/8,dz=(g[Math.min(H-1,z+2)*W+x]-g[jj*W+x])/8;
 let lit=clamp((-.54*dx+.54*dz+.65)/Math.sqrt(dx*dx+dz*dz+1),0,1),bright=h<=18?1:.72+lit*.42;
 let base=palette[palette.length-1][1];for(let p=1;p<palette.length;p++){if(h<=palette[p][0]){let t=clamp((h-palette[p-1][0])/(palette[p][0]-palette[p-1][0]),0,1);base=palette[p][1].map((v,c)=>mix(palette[p-1][1][c],v,t));break}}
 const contour=contours&&h>18&&(Math.floor(h/5)!==Math.floor(g[z*W+Math.min(W-1,x+2)]/5)||Math.floor(h/5)!==Math.floor(g[Math.min(H-1,z+2)*W+x]/5));let factor=contour?(Math.floor(h/5)%5===0?.60:.76):1;
 const p=j*(PW*3+1)+1+i*3;for(let c=0;c<3;c++)out[p+c]=clamp(Math.round(base[c]*bright*factor),0,255);
 }return png(PW,PH,8,2,out);
}
fs.writeFileSync(path.join(out,"topography.png"),shade(g,true));
fs.writeFileSync(path.join(out,"relief.png"),shade(g,false));
console.log("Generated 24 shared-edge R16 tiles and matching cartographic previews.");
