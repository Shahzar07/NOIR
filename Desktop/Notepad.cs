using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Automation;
using System.IO;
namespace Noir;

internal static class Notepad
{
    [DllImport("user32")] internal static extern nint GetForegroundWindow();
    [DllImport("user32")] internal static extern bool RegisterHotKey(nint hwnd,int id,uint modifiers,uint key);
    [DllImport("user32")] internal static extern bool UnregisterHotKey(nint hwnd,int id);
    [DllImport("user32")] static extern uint GetWindowThreadProcessId(nint hwnd,out int pid);
    [DllImport("user32")] static extern bool IsWindowEnabled(nint hwnd);
    [DllImport("user32")] static extern nint GetAncestor(nint hwnd,int flag);
    [DllImport("user32",CharSet=CharSet.Unicode)] static extern int GetClassName(nint hwnd,StringBuilder b,int size);
    [DllImport("user32",CharSet=CharSet.Unicode)] static extern nint SendMessageTimeout(nint hwnd,uint msg,nuint w,string l,uint flags,uint timeout,out nuint result);
    [DllImport("user32",CharSet=CharSet.Unicode,EntryPoint="SendMessageTimeoutW",ExactSpelling=true)] static extern nint ReadText(nint hwnd,uint msg,nuint w,StringBuilder l,uint flags,uint timeout,out nuint result);
    static string Class(nint h){var b=new StringBuilder(128);GetClassName(h,b,128);return b.ToString();}
    static void Check(bool ok){if(!ok)throw new InvalidOperationException("Focus a blank tab in Windows Notepad. Other editors and dialogs are blocked.");}
    internal static bool IsNotepad(string path)
    {
        var win=Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        var apps=Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles)+@"\WindowsApps\Microsoft.WindowsNotepad_";
        return path.Equals(win+@"\System32\notepad.exe",StringComparison.OrdinalIgnoreCase)||
               path.Equals(win+@"\notepad.exe",StringComparison.OrdinalIgnoreCase)||
               path.StartsWith(apps,StringComparison.OrdinalIgnoreCase)&&path.EndsWith(@"__8wekyb3d8bbwe\Notepad\Notepad.exe",StringComparison.OrdinalIgnoreCase);
    }
    internal static string Text(nint h){
        Check(SendMessageTimeout(h,14,0,"",2,500,out var length)!=0 && length<4095);
        var b=new StringBuilder(4096);
        Check(ReadText(h,13,4096,b,2,500,out var count)!=0&&count<4095&&(count!=0||length==0));
        return b.ToString();
    }
    internal static (Target target,string text) Observe()
    {
        var h=GetForegroundWindow();
        Check(h!=0&&IsWindowEnabled(h)&&Class(h)=="Notepad");
        GetWindowThreadProcessId(h,out var pid);
        using var p=Process.GetProcessById(pid);
        Check(IsNotepad(p.MainModule!.FileName));
        var focus=AutomationElement.FocusedElement;
        Check(focus!=null && focus.Current.ProcessId==pid && !focus.Current.IsPassword && focus.Current.HasKeyboardFocus);
        var edit=(nint)focus!.Current.NativeWindowHandle;
        Check(edit!=0 && GetAncestor(edit,2)==h && Class(edit) is "RichEditD2DPT" or "Edit" or "RichEdit20W");
        GetWindowThreadProcessId(edit,out var owner); Check(owner==pid);
        var tab="";
        var tabs=AutomationElement.FromHandle(h).FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.TabItem));
        foreach(AutomationElement t in tabs)
            if(t.TryGetCurrentPattern(SelectionItemPattern.Pattern,out var item)&&((SelectionItemPattern)item).Current.IsSelected)
                tab+=string.Join(".",t.GetRuntimeId());
        Check(tabs.Count==0||tab!="");
        var value=Text(edit);
        Check(h==GetForegroundWindow()&&focus.Current.HasKeyboardFocus);
        return(new(h,pid,p.StartTime.ToUniversalTime().Ticks,edit,string.Join(".",focus.GetRuntimeId()),tab,value.Length==0,true),value);
    }
    internal static bool Insert(nint edit,string text)=>SendMessageTimeout(edit,0xC2,1,text,2,800,out _)!=0;
    internal static bool Apply(Guard gate,Ticket ticket,string preview,CancellationToken ct)
    {
        var current=Observe().target;
        if(!gate.Consume(ticket,current,preview,Environment.TickCount64))
            throw new InvalidOperationException("Target changed or approval expired. Nothing dispatched.");
        ct.ThrowIfCancellationRequested();
        Check(GetForegroundWindow()==current.Window&&Text((nint)current.Edit).Length==0);
        ct.ThrowIfCancellationRequested();
        // One EM_REPLACESEL, undoable. Never send keys, use the clipboard or retry.
        if(!Insert((nint)current.Edit,ticket.Text))return false;
        var after=Observe();
        return Guard.Verified(current,after.target,ticket.Text,after.text);
    }
}
