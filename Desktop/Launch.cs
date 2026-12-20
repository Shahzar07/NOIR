using System.IO;
using System.Diagnostics;
using System.Windows.Automation;
namespace Noir;
internal static class Launch
{
    internal static string Locate(string app){
        var sys=Environment.GetFolderPath(Environment.SpecialFolder.System);
        switch(app){
            case "notepad":return Path.Combine(sys,"notepad.exe");
            case "calculator":return Path.Combine(sys,"calc.exe");
            case "file explorer":return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe");
            case "paint":case "character map":{
                var file=Path.Combine(sys,app=="paint"?"mspaint.exe":"charmap.exe");
                return File.Exists(file)?file:throw new InvalidOperationException("App unavailable.");
            }
            case "word":case "excel":case "powerpoint":case "firefox":{
                var exe=app switch{"word"=>"WINWORD","excel"=>"EXCEL","powerpoint"=>"POWERPNT",_=>"firefox"};
                var sub=app=="firefox"?@"Mozilla Firefox":@"Microsoft Office\root\Office16";
                return new[]{Environment.SpecialFolder.ProgramFiles,Environment.SpecialFolder.ProgramFilesX86}
                    .Select(d=>Path.Combine(Environment.GetFolderPath(d),sub,exe+".exe")).FirstOrDefault(File.Exists)
                    ??throw new InvalidOperationException("No standard system installation found.");
            }
            case "chrome":case "edge":
                var suffix=app=="chrome"?@"Google\Chrome\Application\chrome.exe":@"Microsoft\Edge\Application\msedge.exe";
                return new[]{Environment.SpecialFolder.ProgramFiles,Environment.SpecialFolder.ProgramFilesX86}
                      .Select(d=>Path.Combine(Environment.GetFolderPath(d),suffix)).FirstOrDefault(File.Exists)
                      ??throw new InvalidOperationException("No system installation of this browser.");
            default:throw new InvalidOperationException("Unsupported app.");
        }
    }
    internal static bool Open(string app,Target from,CancellationToken token){
        var path=Locate(app);
        var info=new ProcessStartInfo(path){UseShellExecute=false};
        if(app=="file explorer")info.ArgumentList.Add(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments));
        if(Notepad.GetForegroundWindow()!=from.Window)return false;
        token.ThrowIfCancellationRequested();
        using var started=Process.Start(info);
        for(int n=0;n<34;n++){
            token.ThrowIfCancellationRequested();
            var hwnd=Notepad.GetForegroundWindow();
            if(hwnd!=0&&hwnd!=from.Window){
                using var p=Process.GetProcessById(AutomationElement.FromHandle(hwnd).Current.ProcessId);
                string name=p.ProcessName.ToLowerInvariant();
                if(app switch{
                    "calculator"=>name is "calculatorapp" or "calculator" or "calc",
                    "file explorer"=>name=="explorer"&&AutomationElement.FromHandle(hwnd).Current.ClassName=="CabinetWClass",
                    _=>name==Path.GetFileNameWithoutExtension(path).ToLowerInvariant()})return true;
            }
            Thread.Sleep(85);
        }
        return false;
    }
}
