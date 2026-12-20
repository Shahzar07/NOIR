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
        w.Content=stack;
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
    async Task TrialWindow(List<string> report){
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
        }finally{
            if(!child.HasExited){child.CloseMainWindow();if(!child.WaitForExit(1500))child.Kill();}
        }
    }
}
