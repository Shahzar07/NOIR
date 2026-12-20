using System.Diagnostics;
using System.Windows.Automation;
using System.Runtime.InteropServices;
using E=System.Windows.Automation.AutomationElement;
namespace Noir;

internal record Surface(Target Key,string Label,E Node,Intent Action,double Scroll=-1,bool Native=false)
{
    [DllImport("user32")] static extern bool SetForegroundWindow(nint h);
    [DllImport("user32")] static extern bool IsWindowEnabled(nint h);
    [DllImport("user32")] static extern nint GetAncestor(nint h,int flag);
    static void Must(bool value,string reason="Target changed or unsupported. Inspect again."){
        if(!value)throw new InvalidOperationException(reason);
    }
    static string Id(E e)=>string.Join(".",e.GetRuntimeId());
    static bool Same(E a,E b)=>Id(a)==Id(b);
    static string Name(E e)=>Intent.Clean(e.Current.Name??"");
    static bool CanSee(E e)=>!e.Current.IsOffscreen&&!e.Current.IsPassword&&e.Current.IsEnabled;
    static bool Inside(E e,E root){
        for(int i=0;i<64&&e!=null;i++,e=TreeWalker.RawViewWalker.GetParent(e))
            if(Same(e,root))return true;
        return false;
    }
    static E[] Find(E root,params ControlType[] kinds){
        var terms=kinds.Select(k=>(Condition)new PropertyCondition(E.ControlTypeProperty,k)).ToArray();
        var condition=terms.Length==1?terms[0]:new OrCondition(terms);
        return root.FindAll(TreeScope.Descendants,condition).Cast<E>().Take(350).Where(CanSee).ToArray();
    }
    static T Pattern<T>(E e,AutomationPattern p) where T:class{
        if(!e.TryGetCurrentPattern(p,out var obj))throw new InvalidOperationException("This control does not expose the required accessibility action.");
        return (T)obj;
    }
    static E Unique(IEnumerable<E> choices){
        var hits=choices.Take(2).ToArray();
        Must(hits.Length==1,"No unique accessible target. Check the name, page or focus.");return hits[0];
    }
    static bool Selected(E e)=>e.TryGetCurrentPattern(SelectionItemPattern.Pattern,out var p)&&((SelectionItemPattern)p).Current.IsSelected;
    static string Context(E root,bool browser){
        var tabs=Find(root,ControlType.TabItem).Where(Selected).Select(e=>Id(e)+":"+Name(e));
        var docs=browser?Find(root,ControlType.Document).Select(d=>Id(d)+":"+Name(d)+":"+(d.TryGetCurrentPattern(ValuePattern.Pattern,out var value)?((ValuePattern)value).Current.Value:"")):Array.Empty<string>();
        return string.Join("|",tabs.Concat(docs));
    }
    public static Surface Observe(Intent action,CancellationToken ct){
        var h=Notepad.GetForegroundWindow();
        Must(h!=0&&IsWindowEnabled(h));
        var root=E.FromHandle(h);var pid=root.Current.ProcessId;
        Must(pid!=Environment.ProcessId,"Focus the other application before reviewing.");
        using var p=Process.GetProcessById(pid);
        string app=p.ProcessName.ToLowerInvariant();
        Must(app is not ("credentialuibroker" or "keepass" or "keepassxc" or "1password" or "bitwarden" or "consent" or "logonui" or "windowsterminal" or "cmd" or "powershell" or "pwsh" or "conhost"),"Protected application. Use it manually.");
        bool browser=app is "chrome" or "msedge";
        var focus=E.FocusedElement;
        Must(focus!=null&&!focus.Current.IsPassword&&Inside(focus,root),"Private or inaccessible focus. Operation blocked.");
        string title=Name(root);
        if(action.Verb==Verb.Insert&&app=="notepad"){
            var nt=Notepad.Observe().target;
            return new(nt,"Notepad · blank editor",focus!,action,-1,true);
        }
        ct.ThrowIfCancellationRequested();
        var node=focus!;double pos=-1;
        string label=app+" · "+title;
        switch(action.Verb){
            case Verb.Inspect:
                var controls=Find(root,ControlType.TabItem,ControlType.Button,ControlType.Hyperlink,ControlType.Edit,ControlType.Document);
                var names=controls.Select(e=>e.Current.ControlType.ProgrammaticName.Split('.').Last()+" · "+Name(e)).Distinct().Take(40);
                label+="\nFocused · "+focus!.Current.LocalizedControlType+" "+Name(focus)+"\n"+string.Join("\n",names);
                break;
            case Verb.Window:
                node=Unique(E.RootElement.FindAll(TreeScope.Children,new PropertyCondition(E.ControlTypeProperty,ControlType.Window))
                    .Cast<E>().Where(e=>e.Current.ProcessId!=pid&&e.Current.ProcessId!=Environment.ProcessId&&CanSee(e)&&Intent.Match(e.Current.Name,action.Arg)));
                using(var dest=Process.GetProcessById(node.Current.ProcessId)){
                    Must(dest.ProcessName.ToLowerInvariant() is "msedge" or "chrome" or "firefox" or "notepad" or "explorer" or "code" or "winword" or "excel" or "powerpnt" or "calc" or "calculatorapp","Unsupported destination. Focus it manually.");
                    Must(node.Current.NativeWindowHandle!=0);
                    title+="|"+dest.Id+"|"+dest.StartTime.Ticks;
                }
                break;
            case Verb.Tab:
                node=Unique(Find(root,ControlType.TabItem).Where(e=>Intent.Match(Name(e),action.Arg)));
                Must(!Selected(node),"That tab is already selected.");
                Pattern<SelectionItemPattern>(node,SelectionItemPattern.Pattern);
                break;
            case Verb.Focus:
                node=Unique(Find(root,ControlType.Edit,ControlType.Hyperlink,ControlType.Button,ControlType.ComboBox,ControlType.TreeItem,ControlType.ListItem,ControlType.Document,ControlType.DataItem)
                    .Where(e=>e.Current.IsKeyboardFocusable&&Intent.Match(Name(e),action.Arg)));
                break;
            case Verb.Insert:
                Must(node.Current.ControlType==ControlType.Edit&&CanSee(node)&&node.Current.HasKeyboardFocus,"Focus a labeled, empty text input.");
                var value=Pattern<ValuePattern>(node,ValuePattern.Pattern).Current;
                Intent.SafeField(Name(node),node.Current.AutomationId,false,value.Value=="",true,!value.IsReadOnly);
                if(browser)Must(Find(root,ControlType.Document).Any(doc=>Inside(node,doc)),"Only web page fields are eligible.");
                break;
            default:
                var walker=TreeWalker.RawViewWalker;
                E? candidate=focus;
                while(candidate!=null){
                    ct.ThrowIfCancellationRequested();
                    if(candidate.TryGetCurrentPattern(ScrollPattern.Pattern,out var pattern)&&((ScrollPattern)pattern).Current.VerticallyScrollable)break;
                    if(Same(candidate,root)){candidate=null;break;}
                    candidate=walker.GetParent(candidate);
                }
                node=candidate??Unique(Find(root,ControlType.Document,ControlType.List,ControlType.Pane).Where(e=>e.TryGetCurrentPattern(ScrollPattern.Pattern,out var pattern)&&((ScrollPattern)pattern).Current.VerticallyScrollable));
                pos=Pattern<ScrollPattern>(node,ScrollPattern.Pattern).Current.VerticalScrollPercent;
                Must(pos>=0&&(action.Verb==Verb.Down?pos<100:pos>0),"No further scroll available.");
                break;
        }
        ct.ThrowIfCancellationRequested();
        string context=Context(root,browser);
        if(browser&&action.Verb==Verb.Insert)Must(context.Length>0);
        var key=new Target(h,pid,p.StartTime.ToUniversalTime().Ticks,h,Id(node), $"{title}|{context}|{Id(focus!)}|{Name(node)}|{pos}|{action.Verb}",true,true);
        Must(h==Notepad.GetForegroundWindow()&&Same(focus!,E.FocusedElement));
        return new(key,action.Verb==Verb.Inspect?label:$"{app} · {action.Verb} · {Name(node)}",node,action,pos);
    }
    public static bool Apply(Surface original,Guard gate,Ticket ticket,string text,CancellationToken ct){
        if(original.Native)return Notepad.Apply(gate,ticket,text,ct);
        var current=Observe(original.Action,ct);var node=current.Node;
        Must(gate.Consume(ticket,current.Key,text,Environment.TickCount64));
        var h=(nint)current.Key.Window;
        if(current.Action.Verb==Verb.Window){
            var dest=(nint)node.Current.NativeWindowHandle;
            Must(Notepad.GetForegroundWindow()==h&&IsWindowEnabled(dest)&&Intent.Match(node.Current.Name,current.Action.Arg));
            ct.ThrowIfCancellationRequested();
            return SetForegroundWindow(dest)&&Notepad.GetForegroundWindow()==dest&&Same(node,E.FromHandle(dest));
        }
        void Check(){ct.ThrowIfCancellationRequested();Must(Notepad.GetForegroundWindow()==h&&IsWindowEnabled(h)&&CanSee(node)&&Inside(node,E.FromHandle(h)));ct.ThrowIfCancellationRequested();}
        Check();
        Func<bool> verify;
        switch(current.Action.Verb){
            case Verb.Tab:
                var tab=Pattern<SelectionItemPattern>(node,SelectionItemPattern.Pattern);Check();tab.Select();verify=()=>Selected(node);break;
            case Verb.Focus:
                Check();node.SetFocus();verify=()=>node.Current.HasKeyboardFocus;break;
            case Verb.Insert:
                var value=Pattern<ValuePattern>(node,ValuePattern.Pattern);
                Must(node.Current.HasKeyboardFocus&&value.Current.Value.Length==0&&!value.Current.IsReadOnly);Check();
                value.SetValue(current.Action.Arg);verify=()=>value.Current.Value.ReplaceLineEndings()==current.Action.Arg.ReplaceLineEndings();break;
            case Verb.Up:case Verb.Down:
                var scroll=Pattern<ScrollPattern>(node,ScrollPattern.Pattern);bool down=current.Action.Verb==Verb.Down;
                Check();scroll.Scroll(ScrollAmount.NoAmount,down?ScrollAmount.LargeIncrement:ScrollAmount.LargeDecrement);
                verify=()=>down?scroll.Current.VerticalScrollPercent>current.Scroll:scroll.Current.VerticalScrollPercent<current.Scroll;break;
            default:throw new InvalidOperationException();
        }
        for(int i=0;i<8;i++){Check();if(verify())return true;Thread.Sleep(65);}
        return false;
    }
}
