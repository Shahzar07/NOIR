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
    void StopLive(){
        live=false;turn?.Cancel();turn=null;partial?.Cancel();history.Clear();Live.Content="Live";
    }
    void ToggleLive(object sender,RoutedEventArgs e){
        if(live){Abort("Live session ended.");return;}
        if(!Available||!ready||Mode.SelectedIndex==2){ShowState("Setup needed","Select a local English model and connect a provider.");return;}
        if(MessageBox.Show(this,$"Listen for up to 3 minutes or 10 replies? Every detected utterance, including other voices, is transcribed locally and sent as text to {Selected} ({ModelName}) with recent conversation. Your allowance or API charges apply. Say screen followed by a question while Watch is active to review a screenshot before sharing. No desktop actions. Stop with Alt + Shift + X.","Start live conversation?",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
        Cancel();live=true;turns=0;Live.Content="End live";BeginAudio();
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
        partial?.Cancel();turn?.Cancel();turn=null;speech?.SpeakAsyncCancelAll();
        Note.Clear();ShowState("Listening","Live · speak naturally. Only final transcripts go to your provider.");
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
            if(question.Length==0){ShowState("Listening","No clear speech.");return;}
            if(question.Trim().TrimEnd('.','!','۔').ToLowerInvariant() is "stop" or "stop listening" or "خاموش" or "بس"){Abort("Live session ended.");return;}
            if(turns>=10){Abort("Live session limit reached.");return;}
            turns++;ShowState("Thinking",$"Live · {Selected} · {turns}/10");
            var context=string.Join("\n",history);
            string input=context.Length>0&&context.Length+question.Length<1850?context+"\nUser: "+question:question;
            bool vision=observing&&question.StartsWith("screen ",StringComparison.OrdinalIgnoreCase);
            var answer=vision?await ScreenQuestion(question,c.Token):await Ask(Purpose.Discuss,input,c.Token);
            if(turn!=c||!live)return;
            if(!vision)history.Enqueue("User: "+question+"\nAssistant: "+answer);while(history.Count>2)history.Dequeue();
            Details.Text=answer;Details.Visibility=Visibility.Visible;Explain.Visibility=Visibility.Collapsed;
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
        }catch(Exception e){if(turn==c)Abort(Reason(e));}
        finally{if(turn!=c)c.Dispose();}
    }
}
