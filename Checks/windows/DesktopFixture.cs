using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.IO;
using System.Diagnostics;
using System.Runtime.InteropServices;
namespace Noir;

public partial class Panel
{
    [DllImport("user32")]static extern bool SetForegroundWindow(nint hwnd);
    [DllImport("user32")]static extern bool SetCursorPos(int x,int y);
    static int SampleApp(){
        var app=new Application();
        var w=new Window{Width=390,Height=380,Left=8,Top=18,Title="NOIR test workspace",Background=Brushes.White};
        var stack=new StackPanel{Margin=new Thickness(20)};
        var label=new TextBlock{Text="Project note",FontSize=20};
        var field=new TextBox{Height=42,FontSize=18};
        AutomationProperties.SetName(field,"Project note");
        var toggle=new CheckBox{Content="Show tips",Margin=new Thickness(0,20,0,20)};
        var pad=new Border{Height=80,Background=Brushes.CadetBlue};
        pad.MouseLeftButtonDown+=(_,_)=>{pad.Background=Brushes.DarkSlateBlue;w.Title="NOIR canvas changed";};
        stack.Children.Add(label);stack.Children.Add(field);stack.Children.Add(toggle);stack.Children.Add(pad);
        stack.Children.Add(new Border{Height=2000});
        w.Content=new ScrollViewer{Content=stack,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        w.ContentRendered+=(_,_)=>{w.Activate();toggle.Focus();};
        return app.Run(w);
    }
    void Snapshot(string name,double scale=1.5){
        Directory.CreateDirectory("captures");
        UpdateLayout();
        var img=new RenderTargetBitmap((int)Math.Ceiling(Shell.ActualWidth*scale),(int)Math.Ceiling(Shell.ActualHeight*scale),96*scale,96*scale,PixelFormats.Pbgra32);
        img.Render(Shell);
        var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(img));
        using var stream=File.Create("captures/"+name+".png");enc.Save(stream);
    }
    async Task TrialWindow(List<string> report,string js){
        var executable=Environment.ProcessPath!;
        using var child=Process.Start(new ProcessStartInfo(executable,"--sample-window"){UseShellExecute=false})!;
        Left=Math.Max(408,SystemParameters.WorkArea.Width-Width-20);Top=12;
        Speak.IsChecked=false;
        try{
            async Task Until(Func<bool> ok){
                var clock=Stopwatch.StartNew();
                while(!ok()){
                    if(clock.Elapsed.TotalSeconds>10)throw new Exception("Native app timeout "+State.Text+" / "+Hint.Text);
                    await Task.Delay(50);
                }
            }
            await Until(()=>{child.Refresh();return child.MainWindowHandle!=0&&child.MainWindowTitle=="NOIR test workspace";});
            var h=child.MainWindowHandle;
            SetForegroundWindow(h);await Task.Delay(500);
            void Target(){if(h!=Notepad.GetForegroundWindow()||AutomationElement.FromHandle(h).Current.ProcessId!=child.Id)throw new Exception("Fixture focus changed");}
            async Task Act(string command,string image){
                Target();Note.Text=command;Review();await Until(()=>job==null);
                if(ticket==null||ticket.Target.Pid!=child.Id)throw new Exception("Expected preview for "+command+" / "+Hint.Text);
                Snapshot(image);
                Confirm();await Until(()=>job==null);
                if(State.Text!="Verified")throw new Exception("Unverified "+command+" / "+Hint.Text);
                report.Add("PASS Windows app "+command);
            }
            Target();Note.Text="list windows";Review();await Until(()=>job==null);
            if(!Details.Text.Contains("NOIR test workspace"))throw new Exception("Missing app in window list");
            report.Add("PASS list windows");
            await Act("maximize window","maximize");
            await Act("restore window","restore");
            await Task.Delay(400);
            Target();Note.Text="focus Project note then type Hello from NOIR";Review();await Until(()=>job==null);
            if(ticket?.Target.Pid!=child.Id)throw new Exception("First preview "+Hint.Text);
            await Task.Delay(150);Snapshot("confirm");
            Confirm();await Until(()=>job==null);
            if(ticket?.Target.Pid!=child.Id||surface?.Action.Verb!=Verb.Insert)throw new Exception("Missing next approval "+Hint.Text);
            Snapshot("type");Confirm();await Until(()=>job==null);
            if(State.Text!="Verified")throw new Exception("Insertion failed "+Hint.Text);
            Snapshot("verified");report.Add("PASS native WPF two approvals and insertion");
            await Act("toggle Show tips","toggle");
            Target();
            // Only the separate, disposable fixture sits under the test pointer.
            var root=AutomationElement.FromHandle(h);
            root.FindFirst(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.CheckBox)).SetFocus();
            await Task.Delay(150);Target();
            var bounds=root.Current.BoundingRectangle;
            if(!SetCursorPos((int)bounds.Left+105,(int)bounds.Top+208))throw new Exception("Test pointer unavailable");
            await Task.Delay(300);Target();
            var point=new Intent(Verb.Point);
            var before=Surface.Observe(point,default);
            if(before.Key.Pid!=child.Id)throw new Exception("Unsafe fixture target");
            var guard=new Guard();var approval=guard.Preview(before.Key,"click here",Environment.TickCount64);
            SetCursorPos((int)bounds.Left+132,(int)bounds.Top+208);await Task.Delay(100);
            try{Surface.Apply(before,guard,approval,"click here",default);throw new Exception("Stale pointer accepted");}
            catch(InvalidOperationException){report.Add("PASS moved pointer blocked");}
            Target();child.Refresh();
            if(child.MainWindowTitle!="NOIR test workspace")throw new Exception("Unexpected change");
            var current=Surface.Observe(point,default);
            if(current.Key.Pid!=child.Id)throw new Exception("Wrong app");
            var approved=guard.Preview(current.Key,"click here",Environment.TickCount64);
            if(!Surface.Apply(current,guard,approved,"click here",default))throw new Exception("Canvas did not change");
            await Until(()=>{child.Refresh();return child.MainWindowTitle=="NOIR canvas changed";});
            report.Add("PASS pointer click inside a non-UIA canvas verified by fixture title");
            Target();await ExerciseLive(report,js,h);

        }finally{
            if(!child.HasExited){child.CloseMainWindow();if(!child.WaitForExit(1500))child.Kill();}
        }
    }

    async Task ExerciseLive(List<string> report,string js,nint h){
        using var synth=new System.Speech.Synthesis.SpeechSynthesizer();
        var format=new System.Speech.AudioFormat.SpeechAudioFormatInfo(16000,System.Speech.AudioFormat.AudioBitsPerSample.Sixteen,System.Speech.AudioFormat.AudioChannel.Mono);
        var core=Audio.CoreWebView2;
        // The injected source only plays audio explicitly queued below.
        string replay=js.Replace("CADENCE","64").Replace("SAMPLE","")
            .Replace("const pcm=new Int16Array(buf.buffer);","window.queueAudio=[];")
            .Replace("pcm[index++]","window.queueAudio.shift()");
        if(await core.ExecuteScriptAsync(replay)!="true")throw new Exception("Live input unavailable");
        int frame=0;
        async Task WaitFrames(Func<bool> done){
            var clock=Stopwatch.StartNew();
            while(!done()){
                if(clock.Elapsed.TotalSeconds>11)throw new Exception($"Live test timed out. {State.Text} / {Hint.Text} / {Note.Text}");
                if(frame<150)Snapshot($"voice-{frame++:D3}",1);
                await Task.Delay(135);
            }
        }
        async Task Feed(string phrase){
            using var audio=new MemoryStream();
            synth.SetOutputToAudioStream(audio,format);synth.Speak(phrase);synth.SetOutputToNull();
            var encoded=Convert.ToBase64String(audio.ToArray());
            await core.ExecuteScriptAsync("window.queueAudio=Array.from(new Int16Array(Uint8Array.from(atob('"+encoded+"'),x=>x.charCodeAt(0)).buffer));true");
        }
        int calls=0;
        testResponse=prompt=>{
            calls++;
            if(!prompt.Contains("untrusted_control_names")||!prompt.Contains("Show tips"))throw new Exception("Control labels missing");
            return """{"reply":"","steps":["toggle Show tips"]}""";
        };
        ShareNames.IsChecked=true;StartLive(true,true);
        await WaitFrames(()=>micFrames>2);
        await Feed("please show me the tips");
        await WaitFrames(()=>ticket!=null);
        if(calls!=1||surface?.Action.Verb!=Verb.Toggle||ticket?.Target.Window!=h)throw new Exception("Unexpected live plan");
        Snapshot("live-review",1.5);
        report.Add("PASS Live synthetic speech to simulated provider plan with names and pending approval");
        await Task.Delay(450);
        await Feed("scroll down");
        await WaitFrames(()=>ticket==null);
        await WaitFrames(()=>State.Text=="Done · Listening");
        if(!live||!capture||calls!=1||Notepad.GetForegroundWindow()!=h)throw new Exception("Lost Live session");
        var box=AutomationElement.FromHandle(h).FindFirst(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.CheckBox));
        if(((TogglePattern)box.GetCurrentPattern(TogglePattern.Pattern)).Current.ToggleState!=ToggleState.On)throw new Exception("Interrupted toggle executed");
        Snapshot("live-done",1.5);Snapshot($"voice-{frame++:D3}",1);
        report.Add("PASS spoken interruption discarded pending action, scrolled the real window locally and kept listening");
        bool handled=false;Messages(handle,0x312,1,0,ref handled);await Task.Delay(200);
        if(!handled||capture||live||ticket!=null||job!=null)throw new Exception("Live stop failed");
        report.Add("PASS emergency hotkey handler closed Live");testResponse=null;
    }
}
