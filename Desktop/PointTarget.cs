using System.Windows.Automation;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Diagnostics;
namespace Noir;

// Only explicit, local "click here". No model-provided coordinates or pointer motion.
internal static class PointTarget
{
    [StructLayout(LayoutKind.Sequential)]struct Point{public int X,Y;}
    [StructLayout(LayoutKind.Sequential)]struct Mouse{public int X,Y;public uint Data,Flags,Time;public nuint Extra;}
    [StructLayout(LayoutKind.Sequential)]struct Input{public uint Type;public Mouse Motion;}
    [DllImport("user32")]static extern bool GetCursorPos(out Point pt);
    [DllImport("user32")]static extern nint WindowFromPoint(Point pt);
    [DllImport("user32")]static extern nint GetAncestor(nint h,int flags);
    [DllImport("user32")]static extern uint SendInput(uint count,Input[] data,int size);
    [DllImport("user32")]static extern short GetAsyncKeyState(int key);
    static Point Read(nint h){
        if(!GetCursorPos(out var pt)||Notepad.GetForegroundWindow()!=h||GetAncestor(WindowFromPoint(pt),2)!=h)
            throw new InvalidOperationException("Point inside the focused app. Keep the mouse still.");
        var element=AutomationElement.FromPoint(new System.Windows.Point(pt.X,pt.Y));
        if(element==null||element.Current.IsPassword||!element.Current.IsEnabled||!Surface.Belongs(element,AutomationElement.FromHandle(h)))
            throw new InvalidOperationException("Private or inaccessible target.");
        var label=element.Current.Name;
        if(!string.IsNullOrWhiteSpace(label)){
            if(!Intent.TryCommand("click "+label,out _))throw new InvalidOperationException("Unsupported control. Use it manually.");
            if(element.TryGetCurrentPattern(InvokePattern.Pattern,out _))
                throw new InvalidOperationException("Use click followed by the accessible name instead.");
        }
        return pt;
    }
    public static string Bind(nint h){
        var p=Read(h);
        // Bind the whole foreground image. Even unrelated animations may invalidate approval.
        var stamp=Convert.ToHexString(SHA256.HashData(ScreenShot.Grab(h,false,2400)));
        if(!p.Equals(Read(h)))throw new InvalidOperationException("Pointer changed.");
        return $"{p.X}, {p.Y}|{stamp}";
    }
    public static bool Click(nint h,string binding,CancellationToken ct){
        var timer=Stopwatch.StartNew();
        while(GetAsyncKeyState(16)<0||GetAsyncKeyState(17)<0||GetAsyncKeyState(89)<0){
            ct.ThrowIfCancellationRequested();if(timer.ElapsedMilliseconds>850)return false;Thread.Sleep(12);
        }
        if(Bind(h)!=binding)return false;
        for(int k=1;k<255;k++)if(GetAsyncKeyState(k)<0)return false;
        if(!GetCursorPos(out var p)||!binding.StartsWith($"{p.X}, {p.Y}|")||GetAncestor(WindowFromPoint(p),2)!=h||Notepad.GetForegroundWindow()!=h)return false;
        ct.ThrowIfCancellationRequested();
        Input Event(uint f)=>new(){Motion=new(){Flags=f}};
        var sent=SendInput(2,new[]{Event(2),Event(4)},Marshal.SizeOf<Input>());
        if(sent==1)SendInput(1,new[]{Event(4)},Marshal.SizeOf<Input>());
        if(sent!=2)return false;
        for(int i=0;i<4;i++){
            Thread.Sleep(120);ct.ThrowIfCancellationRequested();
            if(Notepad.GetForegroundWindow()!=h)return false;
            var after=Convert.ToHexString(SHA256.HashData(ScreenShot.Grab(h,false,2400)));
            if(!binding.EndsWith("|"+after,StringComparison.Ordinal))return true;
        }
        return false;
    }
}
