using System.IO;
using System.Windows;
using System.Diagnostics;
using Microsoft.Web.WebView2.Core;
namespace Noir;
public partial class Panel
{
    static int RunVoiceFixture(){
        var app=new Application();
        var panel=new Panel();
        var results=new List<string>();
        var report=Path.GetFullPath("voice-results.txt");
        int code=1;
        panel.Loaded+=async(_,_)=>{
            try{
                async Task Until(Func<bool> condition,int seconds){
                    var clock=Stopwatch.StartNew();
                    while(!condition()){if(clock.Elapsed.TotalSeconds>seconds)throw new TimeoutException(panel.State.Text+" / "+panel.Engine.Text);await Task.Delay(15);}
                }
                await Until(()=>panel.ready,25);
                results.Add("PASS WPF panel and WebView2 local origin ready");
                var core=panel.Audio.CoreWebView2;
                core.PermissionRequested+=(_,e)=>e.State=CoreWebView2PermissionState.Deny;
                // Supply only a fixed, checksum-verified test recording. Never request physical input.
                var bytes=File.ReadAllBytes("sample.wav");
                int offset=Array.IndexOf(bytes,(byte)'d');
                for(offset=0;offset<bytes.Length-8;offset++)
                    if(BitConverter.ToInt32(bytes,offset)==0x61746164)break;
                var data=Convert.ToBase64String(bytes[(offset+8)..]);
                string js="""
                (()=>{
                 const buf=Uint8Array.from(atob('SAMPLE'),x=>x.charCodeAt(0));
                 const pcm=new Int16Array(buf.buffer);
                 window.fixtureEnded=false;
                 Object.defineProperty(navigator,'mediaDevices',{value:{getUserMedia:async()=>({
                    getTracks:()=>[{stop(){window.fixtureEnded=true}}],
                    getAudioTracks:()=>[{getSettings:()=>({echoCancellation:true,noiseSuppression:true})}]
                 })}});
                 window.AudioContext=class{
                   sampleRate=16000;
                   async resume(){} async close(){}
                   createMediaStreamSource(){return {connect(){},disconnect(){}}}
                   createScriptProcessor(){return {disconnect(){},connect(){
                     let index=0;
                     const timer=setInterval(()=>{
                       if(window.fixtureEnded){clearInterval(timer);return}
                       const frame=Float32Array.from({length:1024},()=>((pcm[index++]||0)/32768));
                       this.onaudioprocess({inputBuffer:{getChannelData:()=>frame}});
                     },54);
                   }}}
                 };
                 return true;
                })()
                """;
                if(await core.ExecuteScriptAsync(js.Replace("SAMPLE",data))!="true")throw new Exception("Synthetic device not installed");
                panel.AutoEnd.IsChecked=false;panel.Mode.SelectedIndex=0;
                panel.BeginAudio();
                await Until(()=>panel.capture&&panel.Note.Text.Length>0,18);
                results.Add($"PASS first partial after {Environment.TickCount64-panel.audioStart} ms from mic request in accelerated synthetic stream");
                await Task.Delay(10500-(int)Math.Min(10500,Environment.TickCount64-panel.audioStart));
                var end=Stopwatch.StartNew();panel.Post("finish");
                await Until(()=>!panel.capture&&panel.job==null,55);
                if(!panel.Note.Text.Contains("country",StringComparison.OrdinalIgnoreCase))throw new Exception("Final transcription missing keyword");
                results.Add($"PASS WebView2 to English stream to editable transcript. Manual finish to visible final {end.ElapsedMilliseconds} ms (15 ms polling).");
                if(await core.ExecuteScriptAsync("window.fixtureEnded")!="true")throw new Exception("Track still open");
                panel.Note.Clear();panel.BeginAudio();await Task.Delay(500);panel.Abort("Stopped");
                await Task.Delay(250);
                if(panel.capture||panel.job!=null)throw new Exception("Stop failed");
                results.Add("PASS Stop returned to idle");code=0;
            }catch(Exception e){results.Add("FAILED "+e.GetType().Name+" "+e.Message);}
            finally{File.WriteAllLines(report,results);panel.Close();}
        };
        app.Run(panel);
        return code;
    }
}
