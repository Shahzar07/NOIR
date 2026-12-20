using System.Diagnostics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Threading;
using System.Security.Cryptography;
namespace Noir;

internal sealed record Observation(nint Handle,int Pid,long Started,string App,string Caption,string Focus,string Stamp,long At,byte[] Image)
{
    public static Observation Sample(nint handle,bool all,bool detail=false){
        if(handle==0||handle!=Notepad.GetForegroundWindow())throw new InvalidOperationException("Focus changed.");
        var root=AutomationElement.FromHandle(handle);int pid=root.Current.ProcessId;
        using var process=Process.GetProcessById(pid);
        var app=process.ProcessName.ToLowerInvariant();
        if(pid==Environment.ProcessId||Surface.Protected(app))throw new InvalidOperationException("Private application.");
        var focus=AutomationElement.FocusedElement;
        if(focus==null||focus.Current.IsPassword||!Surface.Belongs(focus,root))throw new InvalidOperationException("Private focus.");
        var caption=Intent.Clean(root.Current.Name);
        var name=focus.Current.ControlType==ControlType.Edit?"Text input":Intent.Clean(focus.Current.Name);
        var image=ScreenShot.Grab(handle,all,detail?1600:480);
        if(!focus.Current.HasKeyboardFocus||focus.Current.IsPassword||handle!=Notepad.GetForegroundWindow())throw new InvalidOperationException("State changed.");
        return new(handle,pid,process.StartTime.Ticks,app,caption,name,Convert.ToHexString(SHA256.HashData(image)),Environment.TickCount64,image);
    }
    public bool SameWindow(Observation previous)=>Handle==previous.Handle&&Pid==previous.Pid&&Started==previous.Started;
}

public partial class Panel
{
    bool observing,observingAll,reading;
    int epoch,changes;
    long deadline;
    Observation? last;
    readonly DispatcherTimer sampling=new(){Interval=TimeSpan.FromMilliseconds(900)};
    void InitWatch(){
        sampling.Tick+=(_,_)=>Sample();
        StateChanged+=(_,_)=>{if(WindowState==WindowState.Minimized){StopWatch();Cancel();}};
        Closed+=(_,_)=>StopWatch();
    }
    void ToggleWatch(object sender,RoutedEventArgs e){
        if(observing){StopWatch();return;}
        if(capture||job!=null||rec!=null)return;
        bool all=AllDisplays.IsChecked==true;
        var scope=all?"all visible displays":"the foreground window rectangle";
        if(MessageBox.Show(this,$"Watch {scope} locally for 10 minutes? The target follows focus. Overlapping content may appear. Only the latest sample is held in memory. Stop or minimize to end. No automatic image upload.","Enable local screen awareness",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
        observing=true;observingAll=all;epoch++;changes=0;deadline=Environment.TickCount64+600000;
        WatchToggle.Content="End watch";Awareness.Visibility=Visibility.Visible;
        Awareness.Text="● LOCAL WATCH · Focus an application";sampling.Start();
    }
    void StopWatch(){
        observing=false;sampling.Stop();last=null;epoch++;
        WatchToggle.Content="Watch";Awareness.Text="";Awareness.Visibility=Visibility.Collapsed;
    }
    async void Sample(){
        if(!observing)return;
        if(Environment.TickCount64>=deadline){StopWatch();return;}
        var h=Notepad.GetForegroundWindow();
        if(h==0||h==handle||h!=last?.Handle)last=null;
        if(h==0||h==handle){Awareness.Text="● WATCH PAUSED · Focus another window";return;}
        if(reading)return;
        reading=true;int id=epoch;
        try{
            var all=observingAll;
            var current=await Task.Run(()=>Observation.Sample(h,all));
            if(!observing||epoch!=id||h!=Notepad.GetForegroundWindow())return;
            if(last==null||!current.SameWindow(last)||current.Stamp!=last.Stamp)changes++;
            last=current;
            Awareness.Text=$"● LOCAL {(all?"DESKTOP":"WINDOW")} · {current.App} · {changes} changes\n{current.Caption} · {current.Focus}";
        }catch{if(observing&&id==epoch){last=null;Awareness.Text="● WATCH PAUSED · Private or unavailable";}}
        finally{reading=false;}
    }
    async Task<string> ScreenQuestion(string question,CancellationToken ct){
        var original=last;
        int session=epoch;
        if(!observing||original==null||Environment.TickCount64-original.At>3000)
            throw new InvalidOperationException("No fresh watched window. Focus the target first.");
        var shot=await Task.Run(()=>Observation.Sample(original.Handle,observingAll,true),ct).WaitAsync(ct);
        if(!observing||session!=epoch||!original.SameWindow(shot)||shot.Handle!=Notepad.GetForegroundWindow())throw new InvalidOperationException("Screen changed.");
        if(!ScreenShot.Approve(this,shot.Image,$"{Selected} • Live screen question • {question[..Math.Min(question.Length,240)]}"))
            return "I didn't send the image.";
        ct.ThrowIfCancellationRequested();
        if(!observing||session!=epoch||Environment.TickCount64-shot.At>30000)throw new InvalidOperationException("Screen preview expired.");
        return await Ask(Purpose.Visual,question,ct,shot.Image);
    }
}
