using System.Windows;
using System.Windows.Controls;
using System.Speech.Synthesis;
namespace Noir;
public partial class Panel
{
    Steps? steps;
    Provider Selected=>(Provider)Route.SelectedIndex;
    string ModelName=>Selected==Provider.ChatGPT?(Models.SelectedItem as Model)?.Slug??"":ApiModel.Text.Trim();
    bool Available=>Selected==Provider.ChatGPT?plan.Ready&&Models.SelectedItem!=null:ApiKey.Password.Length>0&&ModelName.Length>0;
    void ChangeRoute(object sender,SelectionChangedEventArgs e){
        if(!IsLoaded)return;
        Cancel();history.Clear();ApiKey.Clear();ApiModel.Clear();
        var oauth=Selected==Provider.ChatGPT;
        ApiPanel.Visibility=oauth?Visibility.Collapsed:Visibility.Visible;
        Login.Visibility=oauth?Visibility.Visible:Visibility.Collapsed;
        Models.Visibility=oauth&&plan.Ready?Visibility.Visible:Visibility.Collapsed;
        ShowState("Provider",oauth?"Use your ChatGPT plan if eligible.":"Enter your API key and exact model ID. Usage is billed by this provider.");
    }
    Task<string> Ask(Purpose purpose,string input,CancellationToken ct,byte[]? image=null){
#if VOICE_FIXTURE
        if(testResponse!=null&&purpose==Purpose.Assist)return Task.FromResult(testResponse(input));
#endif
        if(!Available)throw new InvalidOperationException("Connect ChatGPT or configure a provider in settings.");
        return plan.Request(Selected,ModelName,Selected==Provider.ChatGPT?"":ApiKey.Password,purpose,input,ct,image);
    }
    void BuildPlan(object sender,RoutedEventArgs e)=>RunRequest(Purpose.Steps);
    void Chat(object sender,RoutedEventArgs e)=>RunRequest(Purpose.Discuss);
    async void RunRequest(Purpose purpose){
        if(job!=null||capture||rec!=null)return;
        Cancel();var c=job=new CancellationTokenSource(TimeSpan.FromSeconds(40));Busy(true);
        try{
            var request=Guard.Validate(Note.Text);
            ShowState(purpose==Purpose.Steps?"Planning":"Thinking",$"Sending your request to {Selected}.");
            var response=await Ask(purpose,request,c.Token);
            if(job!=c)return;
            Details.Visibility=Visibility.Visible;Explain.Visibility=Visibility.Collapsed;
            if(purpose==Purpose.Steps){
                steps=new Steps(Intelligence.ParsePlan(response));
                Details.Text=steps.Describe();
                ShowState("Plan ready","Check every step. Focus your target and press Ctrl + Shift + Enter. Each action requires approval.");
            }else{
                Details.Text=response;ShowState("Reply","No desktop actions requested.");job=null;Busy(false);Say(response);
            }
        }catch(Exception ex){if(job==c)ShowState("Request paused",Reason(ex));}
        finally{if(job==c){job=null;Busy(false);}c.Dispose();}
    }
    async void Vision(){
        if(job!=null||capture||rec!=null)return;
        Cancel();var c=job=new CancellationTokenSource(TimeSpan.FromSeconds(90));Busy(true);
        var window=Notepad.GetForegroundWindow();
        try{
            if(!Available)throw new InvalidOperationException("Configure your provider first.");
            var question=string.IsNullOrWhiteSpace(Note.Text)?"Explain what is visible.":Guard.Validate(Note.Text);
            if(window==0||window==handle)throw new InvalidOperationException("Focus the window to inspect.");
            ShowState("One screenshot","Preparing local preview. Nothing has been sent.");
            var focus=System.Windows.Automation.AutomationElement.FocusedElement;
            if(focus==null||focus.Current.IsPassword)throw new InvalidOperationException("Private or unavailable focus.");
            var all=AllDisplays.IsChecked==true;
            byte[] jpeg;
            Opacity=0;
            try{await Task.Delay(140,c.Token);jpeg=(await Task.Run(()=>Observation.Sample(window,all,true),c.Token).WaitAsync(c.Token)).Image;}
            finally{Opacity=1;}
            if(!ScreenShot.Approve(this,jpeg,$"{Selected} • {ModelName} • {(all?"All displays":"Window rectangle")}\n{question[..Math.Min(question.Length,280)]}")||job!=c){
                if(job==c)ShowState("Cancelled","Image discarded. Nothing sent.");return;
            }
            c.Token.ThrowIfCancellationRequested();
            ShowState("Analyzing",$"One snapshot shared with {Selected}.");
            var response=await Ask(Purpose.Visual,question,c.Token,jpeg);
            if(job!=c)return;
            Details.Text=response;Details.Visibility=Visibility.Visible;Explain.Visibility=Visibility.Collapsed;
            ShowState("Screen answer","Based on a still image. No actions executed.");
            job=null;Busy(false);Say(response);
        }catch(Exception ex){if(job==c)ShowState("Vision paused",Reason(ex));}
        finally{if(job==c){job=null;Busy(false);}c.Dispose();}
    }
    bool live,partialBusy;
    CancellationTokenSource? turn,partial;
    readonly Queue<string> history=new();
    int turns;
    bool control,online,directNavigation;
    nint voiceTarget;
    void StopLive(){
        live=control=online=directNavigation=false;voiceTarget=0;
        turn?.Cancel();turn=null;partial?.Cancel();history.Clear();Live.Content="Start live";
    }
    void ToggleLive(object sender,RoutedEventArgs e){
        if(live){Abort("Live session ended.");return;}
        if(!hotkeys||!ready||Mode.SelectedIndex==2){ShowState("Check voice setup","Choose Fast stream or Whisper and ensure shortcuts are available.");return;}
        bool drive=SessionType.SelectedIndex!=1;
        bool cloud=SessionType.SelectedIndex!=2&&Available;
        if(!drive&&!cloud){ShowState("Sign in first","Connect ChatGPT or select local commands.");return;}
        string mode=drive?"Spoken scrolling, next or previous tab, resize and supported app launches run after a short preview. Other changes and AI plans require Ctrl + Shift + Y for each step. Moving the pointer during approval stops the task.":"Conversation only. NOIR will not operate the desktop.";
        string sharing=cloud?$"Final requests may be sent as text to {Selected} ({ModelName}). Allowance or API charges apply. Screen images always require separate approval.":"Local commands only. No speech is sent. Connect a provider for natural language and replies.";
        if(cloud&&drive&&ShareNames.IsChecked==true)sharing+=" Up to 28 visible app control names may also be shared. They can include private details.";
        if(MessageBox.Show(this,$"Keep the microphone on for up to 3 minutes or 10 requests? Nearby voices can trigger commands. Use in a private space.\n\n{mode}\n\n{sharing}\n\nSay stop or press Alt + Shift + X to end. This replaces your preview.","Start live • "+(cloud?Selected.ToString():"local"),MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
        StartLive(drive,cloud);
    }
    void StartLive(bool drive,bool cloud){
        Cancel();Note.Clear();Details.Visibility=Explain.Visibility=Visibility.Collapsed;
        Settings.IsExpanded=false;Kind.SelectedIndex=0;live=true;control=drive;online=cloud;turns=0;Live.Content="End live";BeginAudio();
    }
    void QueueLive(string text,Intent[]? planSteps,bool direct){
        directNavigation=direct;
        Note.Text=text;steps=planSteps==null?null:new Steps(planSteps);
        turn=null;
        Review();
    }
    static float[] Decode(string data){
        byte[] b=Convert.FromBase64String(data);float[] pcm=new float[b.Length/2];
        for(int i=0;i<pcm.Length;i++)pcm[i]=BitConverter.ToInt16(b,i*2)/32768f;return pcm;
    }
    string LanguageCode=>"en";
    string SpeechFile=>System.IO.Path.Combine(audioPath,Mode.SelectedIndex==1?"base.en.bin":"tiny.en.bin");
    async void Partial(string pcm){
        if(partialBusy)return;
        partialBusy=true;int id=audioId;var lang=LanguageCode;
        using var c=partial=new CancellationTokenSource(TimeSpan.FromSeconds(6));
        var file=System.IO.Path.Combine(audioPath,"tiny.en.bin");
        try{
            var result=await Task.Run(()=>LocalSpeech.Run(file,Decode(pcm),lang,c.Token));
            if(capture&&audioId==id&&!c.IsCancellationRequested&&result.Length>0)Note.Text=result;
        }catch{ /* A provisional transcript never authorizes a request. */ }
        finally{partialBusy=false;partial=null;}
    }
    void InterruptTurn(){
        voiceTarget=Notepad.GetForegroundWindow();directNavigation=false;
        inFlight=0;job?.Cancel();job=null;ClearApproval();steps=null;focusedStep=null;
        partial?.Cancel();turn?.Cancel();turn=null;speech?.SpeakAsyncCancelAll();
        Details.Visibility=Explain.Visibility=Visibility.Collapsed;
        Note.Clear();ShowState("Listening",online?"Live · processing your next request":"Live · on-device commands");
    }
    async void Reply(string pcm,EnglishStream? stream){
        partial?.Cancel();turn?.Cancel();var c=turn=new CancellationTokenSource(TimeSpan.FromSeconds(45));
        var file=SpeechFile;var lang=LanguageCode;
        try{
            ShowState("Understanding","Live · transcribing locally");
            using var cancel=c.Token.Register(()=>stream?.Cancel());
            var question=Fast?(stream==null?"":await stream.Finish().WaitAsync(c.Token)):
                await Task.Run(()=>LocalSpeech.Run(file,Decode(pcm),lang,c.Token)).WaitAsync(c.Token);
            if(turn!=c||!live)return;
            Note.Text=question;
            if(question.Length==0){ShowState("Listening","No clear words. Try Quiet voice or switch the microphone.");return;}
            if(question.Trim().TrimEnd('.','!','۔').ToLowerInvariant() is "stop" or "stop listening" or "خاموش" or "بس"){Abort("Live session ended.");return;}
            if(turns>=10){Abort("Live session limit reached.");return;}
            turns++;
            if(control){
                var plain=LiveCommands.Plain(question);
                if(plain.TrimEnd('.','!').Equals("cancel",StringComparison.OrdinalIgnoreCase)){ShowState("Cancelled","Listening for your next request.");return;}
                if(Intent.CanReview(plain)){
                    QueueLive(plain,null,true);return;
                }
                if(Fast&&EnglishStream.NeedsSecondPass(plain)){
                    var candidate=await EnglishStream.SuggestApp(audioPath,plain,Decode(pcm),c.Token);
                    if(turn!=c||!live)return;
                    if(candidate!=null){
                        QueueLive(question,[Intent.Parse(candidate)],false);return;
                    }
                }
                if(!online){ShowState("Try a command","Say open Google Chrome, next tab or scroll down. Connect a model for other requests.");return;}
            }
            ShowState("Thinking",$"Live · {Selected} · {turns}/10");
            var context=string.Join("\n",history);
            string input=context.Length>0&&context.Length+question.Length<1850?context+"\nUser: "+question:question;
            bool vision=observing&&(question.StartsWith("screen ",StringComparison.OrdinalIgnoreCase)||question.Contains("on my screen",StringComparison.OrdinalIgnoreCase)||question.Contains("looking at",StringComparison.OrdinalIgnoreCase));
            string answer;
            if(vision)answer=await ScreenQuestion(question,c.Token);
            else if(control){
                string request=question;
                if(ShareNames.IsChecked==true&&voiceTarget!=0&&voiceTarget!=handle){
                    var h=voiceTarget;
                    var names=await Task.Run(()=>Surface.Labels(h,c.Token)).WaitAsync(TimeSpan.FromSeconds(3),c.Token);
                    if(turn!=c||!live)return;
                    if(Notepad.GetForegroundWindow()!=h)throw new InvalidOperationException("Focus changed. No control names sent.");
                    for(int count=names.Length;count>0;count--){
                        var json=System.Text.Json.JsonSerializer.Serialize(new{speech=question,untrusted_control_names=names.Take(count)});
                        if(json.Length<1900){request=json;break;}
                    }
                }
                var response=await Ask(Purpose.Assist,request,c.Token);
                if(turn!=c||!live)return;
                var decision=LiveCommands.Decode(response);
                if(decision.Steps.Length>0){QueueLive(question,decision.Steps,false);return;}
                answer=decision.Reply;
            }else answer=await Ask(Purpose.Discuss,input,c.Token);
            if(turn!=c||!live)return;
            if(!vision)history.Enqueue("User: "+question+"\nAssistant: "+answer);while(history.Count>2)history.Dequeue();
            Details.Text=answer;Details.Visibility=Visibility.Visible;Explain.Visibility=Visibility.Collapsed;
            if(!echoReady||Speak.IsChecked!=true){
                ShowState("Listening",echoReady?"Reply shown. Speak again.":"Reply shown. Voice output muted because echo cancellation is unconfirmed.");return;
            }
            ShowState("Speaking","Live · interrupt by speaking or press Stop.");
            speech??=new SpeechSynthesizer();
            var prompt=new Prompt(answer);
            EventHandler<SpeakCompletedEventArgs>? done=null;
            done=(_,args)=>{
                if(args.Prompt!=prompt)return;
                speech.SpeakCompleted-=done;
                Dispatcher.InvokeAsync(()=>{if(!live||turn!=c)return;turn=null;if(turns>=10)Abort("Turn limit reached.");else ShowState("Listening","Live · waiting for your next question.");c.Dispose();});
            };
            speech.SpeakCompleted+=done;speech.SpeakAsync(prompt);
        }catch(Exception e){
            if(turn==c&&live){
                if(e is System.Text.Json.JsonException or InvalidOperationException&&Available){
                    ShowState("Live · no action",e is System.Text.Json.JsonException?"I couldn't read the plan. Try a shorter request.":Reason(e));
                }else Abort(Reason(e));
            }
        }
        finally{if(turn==c&&State.Text!="Speaking")turn=null;if(turn!=c)c.Dispose();}
    }
}
