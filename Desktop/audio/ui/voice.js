"use strict";
function detector(fast=false,short=false){
 let voice=0,quiet=0,started=false,noise=.002;
 return (rms,dt)=>{
  const loud=rms>Math.max(.009,noise*3.2);
  if(!loud)noise=noise*.965+rms*.035;
  voice=loud?voice+dt:0;quiet=loud?0:quiet+dt;
  if(!started&&voice>=.15){started=true;return "voice"}
  if(started&&quiet>(short ? .30 : fast ? .46 : .95))return "end";
  return "";
 };
}
if(typeof module!=="undefined")module.exports=detector;
else{
const post=(type,extra={})=>window.chrome.webview.postMessage({type,id,...extra});
let id=0,ctx,stream,source,pump,frames=[],active=false,detect,auto,live=false,talking=false,fast=false,short=false,monitor=false,meter=false;
function reset(){frames=[];detect=detector(fast,short);talking=false}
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
 if(!active)return;
 const pcm=encode(frames);
 if(live)reset();else close();
 post("final",{pcm});
}
async function start(key){
 close();id=key;
 try{
  const input=await navigator.mediaDevices.getUserMedia({audio:{channelCount:1,echoCancellation:true,noiseSuppression:true,autoGainControl:true},video:false});
  if(key!==id){input.getTracks().forEach(t=>t.stop());return}
  stream=input;
  const settings=stream.getAudioTracks()[0].getSettings();
  ctx=new AudioContext({sampleRate:16000});
  await ctx.resume();if(id!==key)return;
  if(ctx.sampleRate!==16000)throw Error();
  source=ctx.createMediaStreamSource(stream);
  pump=ctx.createScriptProcessor(1024,1,1);
  active=true;
  pump.onaudioprocess=e=>{
    if(!active||id!==key)return;
    const pcm=e.inputBuffer.getChannelData(0).slice();
    const rms=Math.sqrt(pcm.reduce((a,x)=>a+x*x,0)/pcm.length);
    if(meter)post("level",{rms});
    if(monitor)return;
    frames.push(pcm);
    const result=detect(rms,pcm.length/16000);
    if(result==="voice"){talking=true;post("voice")}
    if(fast&&talking)post("chunk",{pcm:encode(result==="voice"?frames:[pcm])});
    if((live||fast)&&!talking&&frames.length>7)frames.shift();
    if((result==="end"&&auto)||frames.length>=312){finish();return}
    if(!fast&&talking&&frames.length%32===0&&result!=="end")post("partial",{pcm:encode(frames.slice(-112))});
  };
  source.connect(pump);pump.connect(ctx.destination);
  post("listening",{aec:settings.echoCancellation===true,ns:settings.noiseSuppression===true});
 }catch{if(id===key){close();post("failed")}}
}
window.chrome.webview.addEventListener("message",({data:m})=>{
 if(m.action==="start"){fast=!!m.fast;short=!!m.shortTurn;meter=!!m.meter;monitor=!!m.monitor;auto=m.auto;live=!!m.live;start(m.id)}
 if(m.action==="repeat"&&m.id===id&&monitor){reset();monitor=false}
 if(m.action==="stop"){id=m.id;close()}
 if(m.action==="finish"&&m.id===id)finish();
});
post("ready");
}
