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
 return {events,calls,stopCount:()=>stopCount,release:()=>release(),send:(action,id)=>handler({data:{action,id,auto:true}}),audio:amp=>pump.onaudioprocess({inputBuffer:{getChannelData:()=>new Float32Array(1024).fill(amp)}})};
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
