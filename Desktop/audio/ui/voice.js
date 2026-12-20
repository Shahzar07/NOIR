"use strict";
function detector(){
 let voice=0,quiet=0,started=false,noise=.002;
 return (rms,dt)=>{
  const loud=rms>Math.max(.009,noise*3.2);
  if(!loud)noise=noise*.965+rms*.035;
  voice=loud?voice+dt:0;quiet=loud?0:quiet+dt;
  if(!started&&voice>=.15){started=true;return "voice"}
  if(started&&quiet>.95)return "end";
  return "";
 };
}
if(typeof module!=="undefined")module.exports=detector;
else{
const post=(type,extra={})=>window.chrome.webview.postMessage({type,id,...extra});
let id=0,ctx,stream,source,pump,frames=[],active=false,detect,auto,playback;
function close(){
 active=false;
 stream?.getTracks().forEach(t=>t.stop());stream=null;
 pump?.disconnect();source?.disconnect();pump=source=null;
 if(ctx)ctx.close().catch(()=>{});ctx=null;frames=[];
}
function finish(){
 if(!active)return;
 let n=frames.reduce((s,f)=>s+f.length,0),out=new Int16Array(n),i=0;
 for(const block of frames)for(const v of block)out[i++]=Math.round(Math.max(-1,Math.min(1,v))*32767);
 close();
 let bytes=new Uint8Array(out.buffer),str="";
 for(let j=0;j<bytes.length;j+=8192)str+=String.fromCharCode(...bytes.subarray(j,j+8192));
 post("final",{pcm:btoa(str)});
}
async function start(key){
 close();id=key;detect=detector();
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
    frames.push(pcm);
    const result=detect(Math.sqrt(pcm.reduce((a,x)=>a+x*x,0)/pcm.length),pcm.length/16000);
    if(result==="voice")post("voice");
    if((result==="end"&&auto)||frames.length>=312)finish();
  };
  source.connect(pump);pump.connect(ctx.destination);
  post("listening",{aec:settings.echoCancellation===true,ns:settings.noiseSuppression===true});
 }catch{if(id===key){close();post("failed")}}
}
window.chrome.webview.addEventListener("message",({data:m})=>{
 if(m.action==="start"){auto=m.auto;start(m.id)}
 if(m.action==="stop"){id=m.id;close()}
 if(m.action==="finish"&&m.id===id)finish();
});
post("ready");
}
