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
            if(capture&&current==decoder){
                if(live&&text.Trim().ToLowerInvariant() is "stop" or "stop listening"){Abort("Stopped by voice.");return;}
                Note.Text=text;
                if(live&&control&&Intent.TryCommand(LiveCommands.Plain(text),out var heard)&&heard!=null)
                    Hint.Text="Hearing "+heard.Verb+" · waiting for the final words";
            }
        }));
        decoder=current;
    }
    bool checkingAudio;
    readonly List<double> levelsTest=new();
    double room,playback;
    string challenge="";
    void DeviceCheck(object sender,RoutedEventArgs e){
        if(capture||job!=null||rec!=null)return;
        if(!ready||Mode.SelectedIndex==2){ShowState("Select local English","Use a WebView2 voice model for calibration.");return;}
        if(MessageBox.Show(this,"Open your default microphone for up to 20 seconds? Stay quiet while NOIR measures room noise and plays a phrase. When prompted, repeat what you heard. Calibration replaces your preview and stays on this PC.","Test your devices",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
        Cancel();Note.Clear();Details.Visibility=Visibility.Collapsed;Settings.IsExpanded=false;
        challenge=DeviceMetrics.Phrases[Random.Shared.Next(DeviceMetrics.Phrases.Length)];
        levelsTest.Clear();checkingAudio=true;BeginAudio();Voice.IsEnabled=false;
    }
    async Task Calibrate(int id){
        bool Current()=>checkingAudio&&capture&&audioId==id;
        double Average()=>Math.Sqrt(levelsTest.Select(x=>x*x).DefaultIfEmpty().Average());
        try{
            ShowState("Room tone","Stay quiet for a moment. Listen for a phrase.");
            await Task.Delay(950);if(!Current())return;
            if(levelsTest.Count<3)throw new InvalidOperationException();
            room=Average();levelsTest.Clear();
            ShowState("Speaker check","Keep quiet while the phrase plays.");
            speech??=new SpeechSynthesizer();
            speech.SpeakAsync(challenge);
            await Task.Delay(350);
            while(Current()&&speech.State!=SynthesizerState.Ready)await Task.Delay(50);
            if(!Current())return;
            playback=Average();
            await Task.Delay(400);if(!Current())return;
            Post("repeat");Voice.IsEnabled=true;
            ShowState("Your turn","Repeat the phrase you heard. Press Stop if there was no sound.");
        }catch{if(Current())Abort("Device test unavailable. Check Windows sound settings.");}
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
        if(ready)Audio.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(new{action,id=audioId,fast=Fast,live,meter=true,monitor=checkingAudio,scan=scanning,device=scanning?"":InputId,
            sensitivity=Sensitivity.SelectedIndex switch{1=>"quiet",2=>"noisy",_=>"auto"},
            shortTurn=Fast&&(!live||control)&&!checkingAudio&&Kind.SelectedIndex==0&&Quick.IsChecked==true,auto=checkingAudio||live||AutoEnd.IsChecked==true||barge}));
    }
    void BeginAudio(bool interrupt=false){
        if(!ready){ShowState("Voice unavailable","Wait for WebView2 or choose Windows speech in settings.");return;}
        barge=interrupt;micFrames=0;strongest=0;lastLevel=Environment.TickCount64;capture=true;audioId++;audioStart=Environment.TickCount64;
        Busy(true);Voice.IsEnabled=!live;Voice.Content=live?"Mic on":"Finish";
        Mic.Text=live?(online?"● LIVE · "+Selected:"● LIVE · LOCAL"):"● MIC ON  ·  LOCAL";Mic.Foreground=Brushes.Orange;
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
        if(type=="devices"){ListInputs(data);return;}
        if(type=="scanned"){
            CloseMic();Busy(false);InputStatus.Text=$"{InputChoice.Items.Count-1} input options found. Choose a microphone.";
            ShowState("Choose your mic",InputStatus.Text);return;
        }
        if(type=="level"){
            var level=data.GetProperty("rms").GetDouble();
            Level(level);
            return;
        }
        if(type=="failed"){Abort(DeviceFailure(data.GetProperty("reason").GetString()));return;}
        if(type=="listening"){
            var aec=data.GetProperty("aec").GetBoolean();var ns=data.GetProperty("ns").GetBoolean();
            Engine.Text=$"Echo cancellation {(aec?"on":"unconfirmed")} · Noise suppression {(ns?"on":"unconfirmed")}";
            echoReady=aec;
            InputStatus.Text=Intent.Clean(data.GetProperty("device").GetString()??"Microphone")+" · "+data.GetProperty("rate").GetInt32()+" Hz";
            if(checkingAudio){await Calibrate(audioId);return;}
            if(barge&&!aec){Abort("Echo cancellation unavailable. Barge-in stopped.");return;}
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
            if(live){ShowState("Listening",(!aec?"Audio replies muted. ":"")+(control?"Say “Open Google Chrome” or focus an app and speak.":"Ask a question. Say stop to end."));return;}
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
            var recovered=Fast&&string.IsNullOrWhiteSpace(text);
            if(recovered)text=await Task.Run(()=>Recover(audioPath,bytes,c.Token)).WaitAsync(c.Token);
            if(job!=c||c.IsCancellationRequested)return;
            Note.Text=text;
            if(checkingAudio){
                checkingAudio=false;
                Details.Text=DeviceMetrics.Result(samples,text,challenge,room,playback,timer.ElapsedMilliseconds);
                Details.Visibility=Visibility.Visible;Explain.Visibility=Visibility.Collapsed;
                ShowState("Device report","Compare your transcript with the phrase below. No audio saved.");return;
            }
            if(recovered){ShowState(text.Length>0?"Check quiet speech":"No clear words","Try Find mics and Quiet voice. Edit the text before review.");return;}
            if(Fast&&Kind.SelectedIndex==0&&EnglishStream.NeedsSecondPass(text)){
                ShowState("Checking app name","Comparing this recording with supported app names.");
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
        }catch{if(job==c){checkingAudio=false;ShowState("Voice unavailable","Check the CPU runtime and model files or select Windows speech.");}}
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
