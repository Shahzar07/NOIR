using System.IO;
using System.Speech.Recognition;
using System.Speech.Synthesis;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Interop;
namespace Noir;
internal static class Diagnostics
{
    [DllImport("user32",CharSet=CharSet.Unicode)] internal static extern nint CreateWindowEx(int ex,string cls,string title,uint style,int x,int y,int w,int h,nint parent,nint menu,nint module,nint data);
    [DllImport("user32")] internal static extern bool DestroyWindow(nint hwnd);
    [DllImport("winmm.dll")]static extern uint waveInGetNumDevs();
    [DllImport("winmm.dll")]static extern uint waveOutGetNumDevs();
    public static int Run()
    {
        var lines=new List<string>{"NOIR 0.3 / local Windows checks",Environment.OSVersion.ToString()};
        lines.Add($"WinMM input devices {waveInGetNumDevs()}, output devices {waveOutGetNumDevs()}");
        int failures=0;
        void Check(string label,Func<bool> test){
            try{if(test()){lines.Add("PASS  "+label);return;}}catch(Exception e){label+=" ("+e.GetType().Name+")";}
            failures++;lines.Add("CHECK  "+label);
        }
        var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
        Check("Panel and global shortcuts (close other NOIR instances first)",()=>{
            var panel=new Panel();new WindowInteropHelper(panel).EnsureHandle();
            bool ok=panel.ShortcutsReady;panel.Close();return ok;
        });
        Check("Windows dictation grammar loads (no microphone opened)",()=>{
            using var rec=new SpeechRecognitionEngine(SpeechRecognitionEngine.InstalledRecognizers().First());
            rec.LoadGrammar(new DictationGrammar());return true;
        });
        Check("Speech synthesis to memory",()=>{
            using var voice=new SpeechSynthesizer();using var data=new MemoryStream();
            voice.SetOutputToWaveStream(data);voice.Speak("NOIR");return data.Length>44;
        });
        Check("UI Automation sees a private test editor",()=>{
            nint h=CreateWindowEx(0,"EDIT","",4,0,0,200,120,0,0,0,0);
            if(h==0)return false;
            try{return AutomationElement.FromHandle(h).Current.ProcessId==Environment.ProcessId;}
            finally{DestroyWindow(h);}
        });
        Check("Unicode insertion and readback in a private test editor",()=>{
            nint h=CreateWindowEx(0,"EDIT","",4,0,0,200,120,0,0,0,0);
            if(h==0)return false;
            try{
                const string s="Hello - سلام";
                return Notepad.Text(h)==""&&Notepad.Insert(h,s)&&Notepad.Text(h)==s;
            }finally{DestroyWindow(h);}
        });
        lines.Add("These checks do not test real Notepad tabs, microphone quality, OAuth or latency.");
        var path=Path.Combine(Path.GetTempPath(),"NOIR-check-"+Guid.NewGuid().ToString("N")+".txt");
        if(Environment.GetEnvironmentVariable("NOIR_CI")=="1")path=Path.Combine(Environment.CurrentDirectory,"windows-check.txt");
        File.WriteAllLines(path,lines);
        if(Environment.GetEnvironmentVariable("NOIR_CI")!="1")MessageBox.Show(string.Join("\n",lines)+"\n\n"+path,"NOIR self-test");
        app.Shutdown();return failures;
    }
}
