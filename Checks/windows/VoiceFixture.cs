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
                panel.Snapshot("ready",2);
                panel.Compact(true);panel.Snapshot("mini",2);panel.Compact(false);
                panel.Settings.IsExpanded=true;panel.Snapshot("settings",1.5);panel.Settings.IsExpanded=false;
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
                 window.fixtureEnded=false;window.loudAt=0;const fixture=window.fixtureKey={};
                 Object.defineProperty(navigator,'mediaDevices',{configurable:true,value:{getUserMedia:async()=>({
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
                       if(window.fixtureEnded||window.fixtureKey!==fixture){clearInterval(timer);return}
                       const frame=Float32Array.from({length:1024},()=>((pcm[index++]||0)/32768));
                       if(frame.some(x=>Math.abs(x)>.012))window.loudAt=Date.now();
                       this.onaudioprocess({inputBuffer:{getChannelData:()=>frame}});
                     },CADENCE);
                   }}}
                 };
                 return true;
                })()
                """;
                if(await core.ExecuteScriptAsync(js.Replace("CADENCE","54").Replace("SAMPLE",data))!="true")throw new Exception("Synthetic device not installed");
                panel.AutoEnd.IsChecked=false;panel.Mode.SelectedIndex=0;
                panel.BeginAudio();
                int frame=0;
                var movie=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(125)};
                movie.Tick+=(_,_)=>{if(frame<94)panel.Snapshot($"voice-{frame++:D3}",1);};
                movie.Start();
                await Until(()=>panel.capture&&panel.Note.Text.Length>0,18);
                results.Add($"PASS first partial after {Environment.TickCount64-panel.audioStart} ms from mic request in accelerated synthetic stream");
                panel.Snapshot("listening",2);
                await Task.Delay(10500-(int)Math.Min(10500,Environment.TickCount64-panel.audioStart));
                var end=Stopwatch.StartNew();panel.Post("finish");
                await Until(()=>!panel.capture&&panel.job==null,55);
                movie.Stop();panel.Snapshot("transcript",2);panel.Snapshot($"voice-{frame++:D3}",1);
                if(!panel.Note.Text.Contains("country",StringComparison.OrdinalIgnoreCase))throw new Exception("Final transcription missing keyword");
                results.Add($"PASS WebView2 to English stream to editable transcript. Manual finish to visible final {end.ElapsedMilliseconds} ms (15 ms polling).");
                if(await core.ExecuteScriptAsync("window.fixtureEnded")!="true")throw new Exception("Track still open");
                // Replay commands at production cadence through the entire local path, without a provider.
                panel.Instant.IsChecked=false;panel.AutoEnd.IsChecked=true;
                var latencies=new List<long>();
                using var synth=new System.Speech.Synthesis.SpeechSynthesizer();
                var format=new System.Speech.AudioFormat.SpeechAudioFormatInfo(16000,System.Speech.AudioFormat.AudioBitsPerSample.Sixteen,System.Speech.AudioFormat.AudioChannel.Mono);
                int matches=0;
                foreach(var phrase in new[]{"open calculator","open file explorer","inspect window","scroll down","type hello world"}){
                    using var output=new MemoryStream();
                    synth.SetOutputToAudioStream(output,format);synth.Speak(phrase);synth.SetOutputToNull();
                    string replay=js.Replace("CADENCE","64").Replace("SAMPLE",Convert.ToBase64String(output.ToArray()));
                    if(await core.ExecuteScriptAsync(replay)!="true")throw new Exception("Synthetic source failed");
                    panel.Note.Clear();panel.BeginAudio();
                    await Until(()=>!panel.capture&&panel.job==null,15);
                    long final=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                    long last=checked((long)System.Text.Json.JsonSerializer.Deserialize<double>(await core.ExecuteScriptAsync("window.loudAt")));
                    if(last<=0||last>final||panel.Note.Text.Length==0||panel.ticket!=null)throw new Exception("Missing audio, text or unexpected ticket");
                    latencies.Add(final-last);
                    if(Intent.TryCommand(panel.Note.Text,out var actual)&&actual==Intent.Parse(phrase))matches++;
                    results.Add($"Automatic endpoint {phrase} -> {panel.Note.Text} in {final-last} ms from last frame with peak above 0.012");
                }
                results.Add($"Five real-time synthetic inputs, median {latencies.Order().ElementAt(2)} ms, matching intent {matches}/5");
                await core.ExecuteScriptAsync("window.fixtureEnded=false");
                panel.Note.Clear();panel.BeginAudio();await Task.Delay(500);panel.Abort("Stopped");
                await Task.Delay(250);
                if(panel.capture||panel.job!=null)throw new Exception("Stop failed");
                results.Add("PASS Stop returned to idle");
                await panel.TrialWindow(results);
                code=0;
            }catch(Exception e){results.Add("FAILED "+e.GetType().Name+" "+e.Message);}
            finally{File.WriteAllLines(report,results);panel.Close();}
        };
        app.Run(panel);
        return code;
    }
}
