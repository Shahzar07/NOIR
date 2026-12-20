"use strict";
// Always classify fixed 64 ms, 16 kHz frames, regardless of the hardware clock.
function detector(fast=false,short=false,sensitivity="auto"){
 let voice=0,quiet=0,started=false,noise=.0008;
 const floor=sensitivity==="quiet" ? .0015 : sensitivity==="noisy" ? .014 : .004;
 return (rms,dt)=>{
  const loud=rms>Math.max(floor,noise*2.5);
  if(!loud)noise=noise*.95+rms*.05;
  voice=loud?voice+dt:0;quiet=loud?0:quiet+dt;
  if(!started&&voice>=.15){started=true;return "voice"}
  if(started&&quiet>(short ? .30 : fast ? .46 : .95))return "end";
  return "";
 };
}
// Area-average resampling with state across callbacks. Handles 44.1 and 48 kHz sound cards.
function convert(rate,consume){
 if(!Number.isFinite(rate)||rate<8000||rate>192000)throw Error("sample rate");
 const ratio=rate/16000;
 let out=new Float32Array(1024),n=0,sum=0,left=ratio;
 return input=>{
  if(rate===16000&&input.length===1024&&n===0){consume(input.slice());return}
  for(const v of input){
   let weight=1;
   while(weight>1e-9){
    const w=Math.min(weight,left);sum+=v*w;left-=w;weight-=w;
    if(left<1e-9){
     out[n++]=sum/ratio;left=ratio;sum=0;
     if(n===1024){consume(out);n=0;out=new Float32Array(1024)}
    }
   }
  }
 };
}
if(typeof module!=="undefined"){module.exports=detector;module.exports.convert=convert}
else{
const post=(type,extra={})=>window.chrome.webview.postMessage({type,id,...extra});
let id=0,ctx,stream,source,pump,frames=[],active=false,detect,auto,live=false,talking=false,fast=false,short=false,monitor=false,meter=false,sensitivity;
function reset(){frames=[];detect=detector(fast,short,sensitivity);talking=false}
function close(){
 active=false;
 stream?.getTracks().forEach(t=>t.stop());stream=null;
 pump?.disconnect();source?.disconnect();pump=source=null;
 if(ctx)ctx.close().catch(()=>{});ctx=null;reset();
}
function encode(blocks){
 let n=blocks.reduce((s,f)=>s+f.length,0),out=new Int16Array(n),i=0;
 for(const block of blocks)for(const v of block)out[i++]=Math.round(Math.max(-1,Math.min(1,v))*32767);
 let bytes=new Uint8Array(out.buffer),str="";
 for(let j=0;j<bytes.length;j+=8192)str+=String.fromCharCode(...bytes.subarray(j,j+8192));
 return btoa(str);
}
function finish(){
 if(!active||monitor)return;
 const pcm=encode(frames);
 if(live)reset();else close();
 post("final",{pcm});
}
function frame(pcm){
 if(!active)return;
 const rms=Math.sqrt(pcm.reduce((a,x)=>a+x*x,0)/pcm.length);
 if(meter)post("level",{rms});
 if(monitor)return;
 frames.push(pcm);
 const result=detect(rms,pcm.length/16000);
 if(result==="voice"){talking=true;post("voice")}
 if(fast&&talking)post("chunk",{pcm:encode(result==="voice"?frames.slice(-10):[pcm])});
 if(live&&!talking&&frames.length>10)frames.shift();
 if((result==="end"&&auto)||frames.length>=312){finish();return}
 if(!fast&&talking&&frames.length%32===0&&result!=="end")post("partial",{pcm:encode(frames.slice(-112))});
}
async function devices(key){
 if(!navigator.mediaDevices.enumerateDevices)return;
 try{
  const list=(await navigator.mediaDevices.enumerateDevices()).filter(x=>x.kind==="audioinput"&&x.deviceId&&x.deviceId!=="default")
    .map((x,i)=>({key:x.deviceId,name:x.label||"Input "+(i+1)}));
  if(key===id)post("devices",{list});
 }catch{}
}
async function start(m){
 close();const key=id=m.id;
 try{
  const audio={channelCount:1,echoCancellation:true,noiseSuppression:true,autoGainControl:true};
  if(m.device)audio.deviceId={exact:m.device};
  const input=await navigator.mediaDevices.getUserMedia({audio,video:false});
  if(key!==id){input.getTracks().forEach(t=>t.stop());return}
  stream=input;
  const track=input.getAudioTracks()[0],settings=track.getSettings();
  track.onended=()=>{if(active&&key===id){close();post("failed",{reason:"Ended"})}};
  if(m.scan){await devices(key);if(key===id){close();post("scanned")}return}
  devices(key);
  ctx=new AudioContext();
  await ctx.resume();if(id!==key)return;
  source=ctx.createMediaStreamSource(stream);
  pump=ctx.createScriptProcessor(1024,1,1);
  const convertFrame=convert(ctx.sampleRate,frame);
  active=true;
  pump.onaudioprocess=e=>{if(active&&id===key)convertFrame(e.inputBuffer.getChannelData(0))};
  source.connect(pump);pump.connect(ctx.destination);
  post("listening",{device:track.label||"Default microphone",rate:ctx.sampleRate,aec:settings.echoCancellation===true,ns:settings.noiseSuppression===true});
 }catch(e){if(id===key){close();post("failed",{reason:e.name||"Unavailable"})}}
}
window.chrome.webview.addEventListener("message",({data:m})=>{
 if(m.action==="start"){fast=!!m.fast;short=!!m.shortTurn;meter=!!m.meter;monitor=!!m.monitor;auto=m.auto;live=!!m.live;sensitivity=m.sensitivity;start(m)}
 if(m.action==="repeat"&&m.id===id&&monitor){reset();monitor=false}
 if(m.action==="stop"){id=m.id;close()}
 if(m.action==="finish"&&m.id===id)finish();
});
post("ready");
}
