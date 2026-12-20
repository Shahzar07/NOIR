using System.Speech.Recognition;
using System.Speech.Synthesis;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Runtime.InteropServices;
using System.Windows.Media;

namespace Noir;
public partial class Panel : Window
{
    [STAThread] public static void Main(string[] args){
#if VOICE_FIXTURE
        if(args.Contains("--sample-window")){Environment.ExitCode=SampleApp();return;}
        if(args.Contains("--voice-fixture")){Environment.ExitCode=RunVoiceFixture();return;}
#endif
        if(args.Contains("--self-test")){Environment.ExitCode=Diagnostics.Run();return;}
        if(args.Contains("--benchmark")){Environment.ExitCode=Bench.Run(false);return;}
        if(args.Contains("--browser-fixtures")&&Environment.GetEnvironmentVariable("GITHUB_ACTIONS")=="true"){Environment.ExitCode=Bench.Run(true);return;}
        using var mutex=new Mutex(true,@"Local\NoirVoiceNotepad01",out bool first);
        if(!first){MessageBox.Show("NOIR is already open.");return;}
        new Application().Run(new Panel());
    }
    readonly Guard gate=new();
    Plan plan=new();
    readonly DispatcherTimer watch=new(){Interval=TimeSpan.FromMilliseconds(60)};
    Ticket? ticket;
    Surface? surface;
    (long Window,string Id)? focusedStep;
    void ModeChanged(object sender,RoutedEventArgs e){completedCommand=false;if(ticket!=null||steps!=null)Abort("Mode changed. Review again.");}
    CancellationTokenSource? job;
    SpeechRecognitionEngine? rec;
    SpeechSynthesizer? speech;
    string heard="";
    long began;
    bool hotkeys,finishing,completedCommand;
    public bool ShortcutsReady=>hotkeys;
    nint handle,inFlight;
    System.Drawing.Point pointer;
    [DllImport("user32")] static extern bool SetWindowDisplayAffinity(nint window,uint affinity);
    [DllImport("user32")] static extern bool GetCursorPos(out System.Drawing.Point point);
    [DllImport("user32")] static extern short GetAsyncKeyState(int key);
    public Panel(){
        InitializeComponent();InputChoice.ItemsSource=new[]{DefaultInput};InputChoice.SelectedIndex=0;InitPanel();InitWatch();ApiKey.PasswordChanged+=(_,_)=>Busy(false);ApiModel.TextChanged+=(_,_)=>Busy(false);Loaded+=InitAudio;
        SourceInitialized+=(_,_)=>{
            handle=new WindowInteropHelper(this).Handle;
            Left=SystemParameters.WorkArea.Left+(SystemParameters.WorkArea.Width-Width)/2;
            Top=SystemParameters.WorkArea.Top+16;
            SetWindowDisplayAffinity(handle,0x11); // Best effort. Users still review every shared image.
            HwndSource.FromHwnd(handle).AddHook(Messages);
            hotkeys=Notepad.RegisterHotKey(handle,1,0x4005,88)&&Notepad.RegisterHotKey(handle,2,0x4006,32)&&
                    Notepad.RegisterHotKey(handle,3,0x4006,13)&&Notepad.RegisterHotKey(handle,4,0x4006,89)&&Notepad.RegisterHotKey(handle,5,0x4006,119);
            if(!hotkeys){
                Unregister();Voice.IsEnabled=false;
                ShowState("Shortcut conflict","Close the conflicting app and restart NOIR. Dictation and insertion disabled.");
            }
            try{
                var lang=SpeechRecognitionEngine.InstalledRecognizers().FirstOrDefault(r=>r.Culture.TwoLetterISOLanguageName=="en");
                Engine.Text=lang==null?"No Windows speech recognizer. Use typed input.":"Local Windows speech · "+lang.Culture.Name+" · default devices";
                Voice.IsEnabled=hotkeys;
            }catch{Engine.Text="Windows speech unavailable.";Voice.IsEnabled=hotkeys;}
        };
        Closed+=(_,_)=>{watch.Stop();Unregister();Cancel();speech?.Dispose();};
        watch.Tick+=(_,_)=>{
            if(capture&&Environment.TickCount64-lastLevel>6000){Abort("Microphone stopped delivering audio. Check Windows sound devices and use Find mics.");return;}
            if(capture&&Environment.TickCount64-audioStart>(live?180000:22000)){Abort("Audio time limit reached.");return;}
            if(rec!=null&&Environment.TickCount64-began>=20000){EndVoice();return;}
            if(inFlight!=0&&((inFlight!=-1&&Notepad.GetForegroundWindow()!=inFlight)||!GetCursorPos(out var currentPoint)||currentPoint!=pointer||OtherInput())){Abort("Takeover detected. Check the target before continuing.");return;}
            if(ticket is {} t && (Notepad.GetForegroundWindow()!=t.Target.Window||Environment.TickCount64-t.Time>=30000||
                !GetCursorPos(out var p)||pointer!=p||OtherInput()))Abort("Approval cleared. Review the target again.");
        };
        watch.Start();
    }
    static bool OtherInput(){
        for(int k=1;k<255;k++){
            if(k is 16 or 17 or 160 or 161 or 162 or 163 or 13 or 89)continue;
            if(GetAsyncKeyState(k)<0)return true;
        }return false;
    }
    void Unregister(){for(int i=1;i<=5;i++)Notepad.UnregisterHotKey(handle,i);}
    nint Messages(nint hwnd,int msg,nint w,nint l,ref bool handled){
        if(msg!=0x312||!hotkeys||(WindowState==WindowState.Minimized&&w!=1))return 0;
        handled=true;
        if(w==1)Abort("Stopped. Check the target if an insertion was already dispatched.");
        else if(w==2&&live)Abort("Live session ended.");
        else if(w==2&&Voice.IsEnabled)Toggle(this,new RoutedEventArgs());
        else if(w==3&&job==null&&rec==null&&!capture)Review();
        else if(w==5)Vision();
        else if(w==4&&ticket!=null)Confirm();
        return 0;
    }
    void ScreenHelp(object sender,RoutedEventArgs e)=>ShowState("Screen","Focus the target and press Ctrl + Shift + F8. Review the image before sharing.");
    void ShowState(string state,string hint){if(mini&&state is not ("Listening" or "Starting mic" or "Live" or "Speaking"))Compact(false);State.Text=state;Hint.Text=hint;}
    void ClearApproval(){ticket=null;surface=null;gate.Stop();}
    void Edited(object sender,RoutedEventArgs e){completedCommand=false;if(ticket!=null||steps!=null){steps=null;ClearApproval();ShowState("Changed","Review the edited preview again.");}}
    void MovePanel(object sender,MouseButtonEventArgs e){if(e.LeftButton==MouseButtonState.Pressed)DragMove();}
    void Minimize(object sender,RoutedEventArgs e){Cancel();WindowState=WindowState.Minimized;ShowState("Paused","Restore NOIR to continue.");}
    void Quit(object sender,RoutedEventArgs e)=>Close();
    void Clear(object sender,RoutedEventArgs e){Abort("Preview cleared.");Note.Clear();Details.Clear();Details.Visibility=Explain.Visibility=Visibility.Collapsed;}
    void StopClick(object sender,RoutedEventArgs e)=>Abort("Stopped. Check the target if an insertion was already dispatched.");
    void Cancel(){
        StopLive();steps=null;focusedStep=null;checkingAudio=false;
        inFlight=0;ClearApproval();job?.Cancel();job=null;
        try{speech?.SpeakAsyncCancelAll();}catch{}
        CloseMic();Busy(false);
    }
    void Abort(string msg){StopWatch();Cancel();ShowState("Paused",msg);}
    void Busy(bool value){
        value|=live;
        ShareNames.IsEnabled=Scan.IsEnabled=InputChoice.IsEnabled=Sensitivity.IsEnabled=SessionType.IsEnabled=Quick.IsEnabled=!value;
        Note.IsReadOnly=value; Login.IsEnabled=!value; Explain.IsEnabled=Generate.IsEnabled=!value&&Available;
        TestDevices.IsEnabled=!value;Live.IsEnabled=live||!value;Route.IsEnabled=AskButton.IsEnabled=PlanButton.IsEnabled=See.IsEnabled=ApiPanel.IsEnabled=!value;
        Models.IsEnabled=!value;Voice.IsEnabled=!value&&hotkeys;Mode.IsEnabled=Kind.IsEnabled=Instant.IsEnabled=!value;
    }
    void CloseMic(){
        EndAudio();scanning=false;var engine=rec;rec=null;
        if(engine!=null){try{engine.RecognizeAsyncCancel();engine.Dispose();}catch{}}
        Mic.Text="MIC OFF  ·  LOCAL";Mic.Foreground=Brushes.LightGreen;Voice.Content="Once";Wave(0);finishing=false;
    }
    void Toggle(object sender,RoutedEventArgs e){
        if(live){Abort("Conversation ended.");return;}
        if(capture){Post("finish");return;}
        if(rec!=null){EndVoice();return;}
        if(job!=null||WindowState==WindowState.Minimized)return;
        if(completedCommand&&Kind.SelectedIndex==0)Note.Clear();
        if(!string.IsNullOrWhiteSpace(Note.Text)){ShowState("Preview kept","Clear this preview for one-shot speech, or use Start live for continuous requests.");return;}
        Cancel();
        try{
            if(Mode.SelectedIndex!=2){BeginAudio();return;}
            var r=rec=new SpeechRecognitionEngine(SpeechRecognitionEngine.InstalledRecognizers().First(r=>r.Culture.TwoLetterISOLanguageName=="en"));
            r.LoadGrammar(new DictationGrammar());
            heard="";began=Environment.TickCount64;Busy(true);Voice.IsEnabled=true;
            Mic.Text="● MIC ON   /   LOCAL";Mic.Foreground=Brushes.Orange;
            Voice.Content="Finish";ShowState("Listening","Press Ctrl + Shift + Space or Finish to end. Maximum 20 seconds.");
            r.SpeechHypothesized+=(_,a)=>Dispatcher.InvokeAsync(()=>{if(rec==r)Note.Text=heard+a.Result.Text;});
            r.SpeechRecognized+=(_,a)=>Dispatcher.InvokeAsync(()=>{if(rec==r){heard+=a.Result.Text+" ";Note.Text=heard.Trim();}});
            r.RecognizeCompleted+=(_,a)=>Dispatcher.InvokeAsync(()=>{
                if(rec!=r)return;
                Note.Text=heard.Trim();CloseMic();Busy(false);
                ShowState(heard==""?"Try again":"Review transcript",heard==""?"No final speech. Check the microphone or type a note.":"Edit if needed. With your target focused press Ctrl + Shift + Enter.");
            });
            r.SetInputToDefaultAudioDevice();r.RecognizeAsync(RecognizeMode.Multiple);
        }catch{Abort("Speech unavailable. Check Windows speech language and desktop microphone access. You can type instead.");}
    }
    async void EndVoice(){
        if(finishing||rec==null)return;
        finishing=true;var active=rec;
        ShowState("Understanding","Finalizing local dictation.");
        try{active.RecognizeAsyncStop();await Task.Delay(2000);if(rec==active)Abort("Recognition timed out. Review the text manually.");}
        catch{Abort("Recognition stopped. Check the microphone.");}
    }
    async void Review(){
        if(WindowState==WindowState.Minimized)return;
        var pending=steps;var binding=focusedStep;
        if(live){ClearApproval();}else Cancel();
        steps=pending;focusedStep=binding;var c=job=new CancellationTokenSource(TimeSpan.FromSeconds(6));Busy(true);
        ShowState("Checking","Reading the active accessibility tree locally.");
        try{
            string text=Guard.Validate(Note.Text);
            var local=steps==null&&Kind.SelectedIndex==0?Intent.Sequence(text):null;
            if(local is {Length:>1})steps=new Steps(local);
            var intent=steps?.Next??local?.Single()??new Intent(Verb.Insert,text);
            var original=Notepad.GetForegroundWindow();
            var found=await Task.Run(()=>Surface.Observe(intent,c.Token)).WaitAsync(c.Token);
            if(live&&voiceTarget!=0&&original!=voiceTarget)throw new InvalidOperationException("Focus changed since your request. Speak again.");
            if(original!=found.Key.Window)throw new InvalidOperationException("Window changed during review.");
            if(job!=c)return;

            Explain.Visibility=Visibility.Collapsed;Details.Visibility=steps==null?Visibility.Collapsed:Visibility.Visible;
            if(intent.Verb is Verb.Inspect or Verb.Windows){
                Details.Text=found.Label[..Math.Min(1650,found.Label.Length)];Details.Visibility=Explain.Visibility=Visibility.Visible;
                if(intent.Verb==Verb.Windows)Explain.Visibility=Visibility.Collapsed;
                completedCommand=true;ShowState("Window snapshot","Local accessibility labels only. Reinspect after changes.");return;
            }
            var target=found.Key;
            if(steps!=null&&intent.Verb==Verb.Insert&&focusedStep is {} expected&&(target.Window!=expected.Window||target.Runtime!=expected.Id)){
                Abort("The field changed after focus. Plan cancelled.");return;
            }
            if(job!=c)return;
            if(!GetCursorPos(out pointer)||Notepad.GetForegroundWindow()!=target.Window)throw new InvalidOperationException("Focus changed. Review again.");
            surface=found;ticket=gate.Preview(target,intent.Verb==Verb.Insert?intent.Arg:text,Environment.TickCount64);
            if(steps!=null){Details.Text=steps.Describe();if(steps.Index>=3)Details.ScrollToEnd();else Details.ScrollToHome();}
            if(live&&directNavigation&&steps==null&&LiveCommands.FastNavigation(intent.Verb)){
                var expectedTicket=ticket;
                ShowState("Navigating",found.Label+" · Say stop or move the mouse to cancel.");
                await Task.Delay(170,c.Token);
                if(job!=c||ticket!=expectedTicket||!live)return;
                job=null;Confirm();return;
            }
            ShowState("Confirm · Ctrl + Shift + Y",$"{found.Label} · PID {target.Pid} · 30s."+(steps!=null&&intent.Verb==Verb.Insert?" Insert: "+intent.Arg:""));
        }catch(Exception ex){if(job==c){steps=null;focusedStep=null;ShowState("Blocked",Reason(ex));}}
        finally{if(job==c){inFlight=0;job=null;Busy(false);}c.Dispose();}
    }
    async void Confirm(){
        if(ticket is not {} t)return;
        if(!GetCursorPos(out var p)||p!=pointer||OtherInput()){Abort("Input changed. Review again.");return;}
        inFlight=surface!.Action.Verb is Verb.Window or Verb.Launch?-1:(nint)t.Target.Window;ticket=null;string text=Note.Text;var target=surface!;if(target.Action.Verb==Verb.Insert)text=target.Action.Arg;surface=null;var c=job=new CancellationTokenSource(TimeSpan.FromSeconds(4));Busy(true);
        ShowState("Acting","Rechecking the target and verifying the action.");
        try{
            bool verified=await Task.Run(()=>Surface.Apply(target,gate,t,text,c.Token)).WaitAsync(c.Token);
            if(job!=c)return;
            if(!verified){steps=null;ShowState("Unverified","Check the target before continuing. No retry.");return;}
            inFlight=0;job=null;Busy(false);
            if(steps!=null){
                focusedStep=target.Action.Verb==Verb.Focus?(target.Key.Window,target.Key.Runtime):null;
                steps.Complete(true);Details.Text=steps.Describe();
                if(steps.Active){
                    if(target.Action.Verb==Verb.Click){Abort("View changed after click. Check the new page before planning again.");return;}
                    ShowState("Step verified","Checking the next target.");
                    if(live)voiceTarget=Notepad.GetForegroundWindow();Review();return;
                }
                steps=null;
            }
            if(target.Action.Verb==Verb.Point){ShowState("Image changed","Check the outcome yourself. NOIR will not repeat the click.");return;}
            if(target.Action.Verb==Verb.Click){ShowState("View changed","Check the new window title and page. NOIR will not repeat the click.");return;}
            completedCommand=Kind.SelectedIndex==0;
            ShowState("Verified",target.Label+" · Confirmed by readback.");
            if(live){ShowState("Done · Listening",target.Label+" · Verified. Speak your next request.");return;}
            Say("Done. I verified the result.");
        }catch{if(job==c)steps=null;if(job==c)ShowState("Unverified","Target changed or editor unavailable. Inspect the target before continuing. No retry.");}
        finally{if(job==c){inFlight=0;job=null;Busy(false);}c.Dispose();}
    }
    static string Reason(Exception e)=>e switch{
        OperationCanceledException=>"Timed out. No automatic retry.",
        InvalidOperationException when e.Source=="Core"||e.Source=="NOIR"=>e.Message,
        _=>"Operation unavailable. Check the focused editor, connection or account permissions."};
    void Disconnect(object sender,RoutedEventArgs e){plan.Local();Cancel();ApiKey.Clear();Models.ItemsSource=null;Models.Visibility=Visibility.Collapsed;ShowState("Local","Session token cleared. Revoke access in ChatGPT settings to remove the grant.");}
    void Connect(object sender,RoutedEventArgs e)=>Cloud(true);
    void Draft(object sender,RoutedEventArgs e)=>Cloud(false);
    void ExplainClick(object sender,RoutedEventArgs e)=>Cloud(false,true);
    async void Cloud(bool login,bool explain=false){
        if(explain&&MessageBox.Show(this,Details.Text,$"Send these labels to {Selected}?",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
        Cancel();var c=job=new CancellationTokenSource(TimeSpan.FromSeconds(login?150:35));Busy(true);
        ShowState(login?"Connecting":"Drafting",login?"Finish authorization in your browser.":"Sending text to your selected provider.");
        try{
            if(login){
                var next=new Plan();var models=await next.Connect(c.Token);
                if(job!=c)return;
                plan.Local();plan=next;Models.ItemsSource=models;Models.SelectedIndex=0;Models.Visibility=Visibility.Visible;
                ShowState("Connected","Choose a model, then click Start live to speak and control apps.");
            }else if(Available){
                var text=await Ask(explain?Purpose.Explain:Purpose.Draft,explain?Details.Text:Note.Text,c.Token);
                if(explain){if(job==c){Explain.Visibility=Visibility.Collapsed;Details.Text=text;ShowState("Explanation","AI interpretation only. No action taken.");}return;}
                if(job==c){Kind.SelectedIndex=1;Note.Text=text;ShowState("Draft ready","Review before inserting. Nothing has been written.");}
            }
        }catch(Exception e){if(job==c){ShowState("Cloud paused",Reason(e));}}
        finally{if(job==c){inFlight=0;job=null;Busy(false);}c.Dispose();}
    }
}
