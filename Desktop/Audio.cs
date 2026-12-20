using System.Speech.Synthesis;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using Microsoft.Web.WebView2.Core;
namespace Noir;
public partial class Panel
{
    EnglishStream? decoder;
    bool Fast=>Mode.SelectedIndex==0;
    void StartStream(){
        decoder?.Cancel();
        EnglishStream? current=null;
        current=new EnglishStream(audioPath,text=>Dispatcher.InvokeAsync(()=>{
            if(capture&&current==decoder)Note.Text=text;
        }));
        decoder=current;
    }
    bool checkingAudio;
    async void DeviceCheck(object sender,RoutedEventArgs e){
        if(capture||job!=null||rec!=null)return;
        if(!ready||Mode.SelectedIndex==2){ShowState("Select local English","Wait for the voice engine to load.");return;}
        if(MessageBox.Show(this,"Play a phrase, then open the default microphone for up to 20 seconds? Repeat the phrase when the indicator lights. Replaces the preview. No audio or text is sent.","Local device test",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
        Cancel();Note.Clear();Busy(true);
        var c=job=new CancellationTokenSource(TimeSpan.FromSeconds(12));
        try{
            ShowState("Speaker check","When the mic lights, repeat the spoken phrase.");
            speech??=new SpeechSynthesizer();
            speech.SpeakAsync("The blue train arrives at ten.");
            await Task.Delay(350,c.Token);
            while(speech.State!=SynthesizerState.Ready)await Task.Delay(100,c.Token);
            if(job!=c)return;
            job=null;checkingAudio=true;BeginAudio();
        }catch{if(job==c)Abort("Playback unavailable. Check your default speaker.");}
        finally{c.Dispose();}
    }
    int audioId;
    bool capture,ready,barge;
    string? queuedSpeech;
    long audioStart;
    readonly string audioPath=Path.Combine(AppContext.BaseDirectory,"audio");
    async void InitAudio(object sender,RoutedEventArgs e){
        try{
            var env=await CoreWebView2Environment.CreateAsync(null,Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"NOIR","WebView"));
            await Audio.EnsureCoreWebView2Async(env);
            var core=Audio.CoreWebView2;
            core.Settings.AreDevToolsEnabled=false;core.Settings.AreDefaultContextMenusEnabled=false;
            core.SetVirtualHostNameToFolderMapping("voice.noir.invalid",Path.Combine(audioPath,"ui"),CoreWebView2HostResourceAccessKind.DenyCors);
            core.PermissionRequested+=(_,p)=>{
                p.SavesInProfile=false;
                p.State=capture&&p.PermissionKind==CoreWebView2PermissionKind.Microphone&&p.Uri.StartsWith("https://voice.noir.invalid/")?CoreWebView2PermissionState.Allow:CoreWebView2PermissionState.Deny;
            };
            core.NavigationStarting+=(_,args)=>args.Cancel=args.Uri!="https://voice.noir.invalid/index.html";
            core.NewWindowRequested+=(_,a)=>a.Handled=true;
            core.WebMessageReceived+=AudioMessage;
            core.ProcessFailed+=(_,_)=>{ready=false;if(capture)Abort("Audio process stopped. Restart NOIR.");};
            core.Navigate("https://voice.noir.invalid/index.html");
        }catch{Engine.Text="WebView2 unavailable. Switch to Windows speech or type.";}
    }
    void Post(string action){
        if(ready)Audio.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(new{action,id=audioId,fast=Fast,live,auto=live||AutoEnd.IsChecked==true||barge}));
    }
    void BeginAudio(bool interrupt=false){
        if(!ready){ShowState("Voice unavailable","Wait for WebView2 or choose Windows speech in settings.");return;}
        barge=interrupt;capture=true;audioId++;audioStart=Environment.TickCount64;
        Busy(true);Voice.IsEnabled=true;Voice.Content="Finish";
        Mic.Text=live?"● LIVE · TEXT TO "+Selected:"● MIC ON  ·  LOCAL";Mic.Foreground=Brushes.Orange;
        ShowState(interrupt?"Speaking":"Starting mic",interrupt?"Speak to interrupt. Listening is active.":"Starting local microphone.");
        try{Post("start");}catch{Abort("Cannot open the audio engine.");}
    }
    void EndAudio(){
        decoder?.Cancel();decoder=null;
        if(!capture)return;
        capture=false;barge=false;queuedSpeech=null;audioId++;
        try{Post("stop");}catch{}
    }
    async void AudioMessage(object? sender,CoreWebView2WebMessageReceivedEventArgs e){
        if(e.Source!="https://voice.noir.invalid/index.html")return;
        using var obj=JsonDocument.Parse(e.WebMessageAsJson);var data=obj.RootElement;
        var type=data.GetProperty("type").GetString();
        if(type=="ready"){ready=true;Engine.Text="Local English voice · default devices";
            _=Task.Run(()=>{try{EnglishStream.Warm(audioPath);}catch{Dispatcher.InvokeAsync(()=>Engine.Text="Fast model unavailable. Select local English.");}});return;}
        if(!capture||data.GetProperty("id").GetInt32()!=audioId)return;
        if(type=="failed"){Abort("Allow desktop microphone access or use Windows speech.");return;}
        if(type=="listening"){
            var aec=data.GetProperty("aec").GetBoolean();var ns=data.GetProperty("ns").GetBoolean();
            Engine.Text=$"Echo cancellation {(aec?"on":"unconfirmed")} · Noise suppression {(ns?"on":"unconfirmed")}";
            if((live||barge)&&!aec){Abort("Echo cancellation unavailable. Barge-in stopped.");return;}
            if(barge&&queuedSpeech is {} phrase){
                queuedSpeech=null;var id=audioId;
                System.Speech.Synthesis.Prompt prompt=new(phrase);
                EventHandler<System.Speech.Synthesis.SpeakCompletedEventArgs>? end=null;
                end=(_,a)=>{
                    if(a.Prompt!=prompt)return;
                    speech!.SpeakCompleted-=end;
                    Dispatcher.InvokeAsync(()=>{if(capture&&barge&&id==audioId){CloseMic();Busy(false);ShowState("Verified","Action confirmed. Microphone closed.");}});
                };
                try{speech!.SpeakCompleted+=end;speech.SpeakAsync(prompt);}catch{Abort("Voice playback unavailable.");}
            }
            if(live){ShowState("Live","Listening · text to provider · 3 minute cap");return;}
            if(!barge)ShowState("Listening",Engine.Text+" · 20s limit");
            return;
        }
        if(type=="chunk"&&Fast){
            try{decoder?.Push(Convert.FromBase64String(data.GetProperty("pcm").GetString()!));}
            catch{Abort("Audio stream disrupted. Try again.");}
            return;
        }
        if(type=="partial"){if(!checkingAudio)Partial(data.GetProperty("pcm").GetString()!);return;}
        if(type=="voice"){
            if(Fast)StartStream();
            if(live){InterruptTurn();return;}
            if(barge){barge=false;speech?.SpeakAsyncCancelAll();Note.Clear();ShowState("Listening","Interrupted. Speak your next request.");}
            return;
        }
        if(type!="final")return;
        partial?.Cancel();
        var streaming=decoder;decoder=null;
        if(live){Reply(data.GetProperty("pcm").GetString()!,streaming);return;}
        if(barge){Abort("No interruption detected.");return;}
        CloseMic();Busy(true);var c=job=new CancellationTokenSource(TimeSpan.FromSeconds(45));
        var timer=System.Diagnostics.Stopwatch.StartNew();ShowState("Understanding","Decoding locally. No audio uploaded.");
        try{
            var bytes=Convert.FromBase64String(data.GetProperty("pcm").GetString()!);
            var samples=new float[bytes.Length/2];
            for(int i=0;i<samples.Length;i++)samples[i]=BitConverter.ToInt16(bytes,i*2)/32768f;
            string file=SpeechFile;
            string lang=LanguageCode;
            using var cancel=c.Token.Register(()=>streaming?.Cancel());
            var text=Fast?(streaming==null?"":await streaming.Finish().WaitAsync(c.Token)):
                await Task.Run(()=>LocalSpeech.Run(file,samples,lang,c.Token)).WaitAsync(c.Token);
            if(job!=c||c.IsCancellationRequested)return;
            Note.Text=text;
            if(checkingAudio){
                checkingAudio=false;
                ShowState("Device check",$"Peak {samples.Select(x=>Math.Abs(x)).DefaultIfEmpty().Max():P0} · decode {timer.ElapsedMilliseconds} ms. Compare with ‘The blue train arrives at ten’.");return;
            }
            if(Fast&&Kind.SelectedIndex==0&&EnglishStream.NeedsSecondPass(text)){
                ShowState("Checking app name","A second local English model is checking the audio.");
                var guess=await Task.Run(()=>EnglishStream.SuggestApp(audioPath,text,samples,c.Token)).WaitAsync(c.Token);
                if(job!=c||c.IsCancellationRequested)return;
                if(guess!=null)Note.Text=guess;
                ShowState("Check the app name",guess==null?"Unclear app. Edit the command before review.":$"First heard “{text}”. Check the second reading, then press Ctrl + Shift + Enter to review.");
                return;
            }
            if(text!=""&&Kind.SelectedIndex==0&&Instant.IsChecked==true&&Notepad.GetForegroundWindow()!=handle&&Intent.CanReview(text)){
                job=null;Busy(false);Review();return;
            }
            ShowState(text==""?"Try again":"Review transcript",$"{timer.ElapsedMilliseconds} ms after endpoint · Edit before Ctrl + Shift + Enter.");
        }catch{if(job==c)ShowState("Voice unavailable","Check the CPU runtime and model files or select Windows speech.");}
        finally{if(job==c){job=null;Busy(false);}c.Dispose();}
    }
    void Say(string message){
        if(Speak.IsChecked!=true)return;
        try{
            speech??=new System.Speech.Synthesis.SpeechSynthesizer();
            if(Interrupt.IsChecked==true&&Mode.SelectedIndex!=2&&ready){
                queuedSpeech=message;BeginAudio(true);
            }else speech.SpeakAsync(message);
        }catch{CloseMic();Busy(false);ShowState("Verified","Speech output unavailable.");}
    }
}
