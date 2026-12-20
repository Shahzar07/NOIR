const test=require("node:test"),assert=require("node:assert/strict"),detector=require("../Desktop/audio/ui/voice.js");
function run(series){const d=detector();return series.flatMap(([r,n])=>Array.from({length:n},()=>d(r,.064))).filter(Boolean)}
test("silence and low fan floor",()=>assert.deepEqual(run([[.002,100]]),[]));
test("short transient cannot interrupt",()=>assert.deepEqual(run([[.3,2],[.002,24]]),[]));
test("sustained voice triggers once",()=>assert.deepEqual(run([[.04,20]]),["voice"]));
test("don't cut a mid-sentence pause",()=>assert.deepEqual(run([[.04,8],[0,8],[.045,8]]),["voice"]));
test("utterance finishes after silence",()=>assert.deepEqual(run([[.035,5],[.001,15]]),["voice","end"]));
const fs=require('node:fs'),vm=require('node:vm');
function simulation(delayed=false){
 let stopCount=0,handler,pump,request,release;
 const events=[],calls=[];
 const input={getTracks:()=>[{stop(){stopCount++}}],getAudioTracks:()=>[{getSettings:()=>({noiseSuppression:true,echoCancellation:true})}]};
 const context={window:{chrome:{webview:{postMessage:m=>events.push(m),addEventListener:(k,f)=>handler=f}}},navigator:{mediaDevices:{getUserMedia:opts=>{
   calls.push(opts);return delayed?new Promise(r=>release=()=>r(input)):Promise.resolve(input)
 }}},AudioContext:class{
   sampleRate=16000;async resume(){}async close(){}createMediaStreamSource(){return {connect(){},disconnect(){}}}
   createScriptProcessor(){return pump={connect(){},disconnect(){}}}
 },btoa};
 vm.runInNewContext(fs.readFileSync(require.resolve('../Desktop/audio/ui/voice.js'),'utf8'),context);
 return {events,calls,stopCount:()=>stopCount,release:()=>release(),send:(action,id,live=false,fast=false,extras={})=>handler({data:{action,id,live,fast,auto:true,...extras}}),audio:amp=>pump.onaudioprocess({inputBuffer:{getChannelData:()=>new Float32Array(1024).fill(amp)}})};
}
const turn=()=>new Promise(r=>setImmediate(r));
test("no passive mic; explicit start requests AEC and NS, voice ends on silence",async()=>{
 const m=simulation();assert.equal(m.calls.length,0);m.send("start",1);await turn();
 assert.ok(m.calls[0].audio.echoCancellation&&m.calls[0].audio.noiseSuppression);
 for(let i=0;i<4;i++)m.audio(.1);
 for(let i=0;i<15;i++)m.audio(0);
 assert.deepEqual(m.events.map(e=>e.type),["ready","listening","voice","final"]);assert.equal(m.stopCount(),1);
 assert.equal(Buffer.from(m.events.at(-1).pcm,"base64").length,19*2048);
});
test("stop discards pending audio",async()=>{
 const m=simulation();m.send("start",1);await turn();m.audio(.05);m.send("stop",2);m.send("finish",1);
 assert.equal(m.stopCount(),1);assert.equal(m.events.some(e=>e.type==="final"),false);
});
test("late microphone consent is cancelled",async()=>{
 const m=simulation(true);m.send("start",1);m.send("stop",2);m.release();await turn();
 assert.equal(m.stopCount(),1);assert.deepEqual(m.events.map(e=>e.type),["ready"]);
});
test("partial transcription while speaking and two separate live utterances",async()=>{
 const m=simulation();m.send("start",4,true);await turn();
 for(let j=0;j<2;j++){
   for(let i=0;i<34;i++)m.audio(.05);
   assert.equal(m.events.at(-1).type,"partial");
   for(let i=0;i<15;i++)m.audio(0);
 }
 assert.equal(m.events.filter(e=>e.type==="voice").length,2);
 assert.equal(m.events.filter(e=>e.type==="final").length,2);
 assert.equal(m.stopCount(),0);m.send("stop",5);assert.equal(m.stopCount(),1);
});
test("silent live channel does not generate turns",async()=>{
 const m=simulation();m.send("start",8,true);await turn();
 for(let i=0;i<550;i++)m.audio(0);
 assert.deepEqual(m.events.map(e=>e.type),["ready","listening"]);
 m.send("stop",9);
});
test("stop during speech drops all future chunks",async()=>{
 const m=simulation();m.send("start",2,true);await turn();
 for(let i=0;i<34;i++)m.audio(.05);
 m.send("stop",3);const count=m.events.length;
 for(let i=0;i<400;i++)m.audio(.05);
 assert.equal(m.events.length,count);
});
test("fast English streams contiguous PCM and finishes at 512 ms of quiet",async()=>{
 const m=simulation();m.send("start",6,true,true);await turn();
 for(let i=0;i<4;i++)m.audio(.05);
 for(let i=0;i<7;i++)m.audio(0);
 assert.equal(m.events.at(-1).type,"chunk");
 m.audio(0);
 const blocks=m.events.filter(e=>e.type==="chunk").map(e=>Buffer.from(e.pcm,"base64"));
 assert.equal(m.events.at(-1).type,"final");
 assert.equal(blocks.length,10);
 assert.deepEqual(Buffer.concat(blocks),Buffer.from(m.events.at(-1).pcm,"base64"));
 m.send("stop",7);const count=m.events.length;
 for(let i=0;i<12;i++)m.audio(.05);
 assert.equal(count,m.events.length);
});
test("command mode ends at five quiet frames, 320 ms",async()=>{
 const m=simulation();m.send("start",11,false,true,{shortTurn:true});await turn();
 for(let i=0;i<8;i++)m.audio(.12);
 for(let i=0;i<4;i++)m.audio(0);
 assert.equal(m.events.at(-1).type,"chunk");m.audio(0);
 assert.equal(m.events.at(-1).type,"final");
});
test("calibration measures speaker output without feeding speech recognition",async()=>{
 const m=simulation();m.send("start",12,false,true,{monitor:true,meter:true});await turn();
 for(let i=0;i<15;i++)m.audio(.07);
 assert.equal(m.events.filter(e=>e.type==="level").length,15);
 assert.equal(m.events.some(e=>e.type==="voice"||e.type==="chunk"),false);
 m.send("repeat",12);for(let i=0;i<4;i++)m.audio(.1);
 for(let i=0;i<9;i++)m.audio(0);
 assert.equal(m.events.at(-1).type,"final");
 assert.equal(Buffer.from(m.events.at(-1).pcm,"base64").length,12*2048);
});
test("44.1 and 48 kHz device clocks give contiguous 16 kHz mono across callbacks",()=>{
 for(const rate of [16000,44100,48000]){
  const frames=[],push=detector.convert(rate,f=>frames.push(f));
  for(let i=0;i<rate*2;i+=1024)push(new Float32Array(Math.min(1024,rate*2-i)).fill(.125));
  assert.equal(frames.length,31);assert.ok(frames.every(f=>f.length===1024&&f.every(v=>Math.abs(v-.125)<.000001)));
 }
});
test("manual Finish preserves quiet speech even if VAD never fired",async()=>{
 const m=simulation();m.send("start",14,false,true);await turn();
 for(let j=0;j<45;j++)m.audio(.001);
 m.send("finish",14);
 assert.equal(Buffer.from(m.events.at(-1).pcm,"base64").length,45*2048);
});
test("soft speech triggers with quiet sensitivity and chosen input",async()=>{
 const m=simulation();m.send("start",15,false,true,{sensitivity:"quiet",device:"headset"});await turn();
 assert.equal(m.calls[0].audio.deviceId.exact,"headset");
 for(let j=0;j<10;j++)m.audio(.003);
 assert.ok(m.events.some(x=>x.type==="voice"));m.send("stop",16);
});
test("device scan closes immediately without posting PCM",async()=>{
 const m=simulation();m.send("start",18,false,true,{scan:true});await turn();
 assert.equal(m.stopCount(),1);assert.deepEqual(m.events.map(e=>e.type),["ready","scanned"]);
});
