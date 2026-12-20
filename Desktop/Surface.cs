using System.Diagnostics;
using System.Windows.Automation;
using System.Runtime.InteropServices;
using E=System.Windows.Automation.AutomationElement;
namespace Noir;

internal record Surface(Target Key,string Label,E Node,Intent Action,double Scroll=-1,bool Native=false,string Binding="")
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
    internal static bool Belongs(E e,E root){
        for(int i=0;i<64&&e!=null;i++,e=TreeWalker.RawViewWalker.GetParent(e))
            if(Same(e,root))return true;
        return false;
    }
    static E[] Find(E root,params ControlType[] kinds){
        var terms=kinds.Select(k=>(Condition)new PropertyCondition(E.ControlTypeProperty,k)).ToArray();
        var condition=terms.Length==1?terms[0]:new OrCondition(terms);
        var found=root.FindAll(TreeScope.Descendants,condition);
        Must(found.Count<=1000,"Too many controls for a reliable match. Narrow the view.");
        return found.Cast<E>().Where(CanSee).ToArray();
    }
    static T Pattern<T>(E e,AutomationPattern p) where T:class{
        if(!e.TryGetCurrentPattern(p,out var obj))throw new InvalidOperationException("This control does not expose the required accessibility action.");
        return (T)obj;
    }
    static E Unique(IEnumerable<E> choices){
        var hits=choices.Take(2).ToArray();
        Must(hits.Length==1,"No unique accessible target. Check the name, page or focus.");return hits[0];
    }
    internal static bool Protected(string app)=>app is ("credentialuibroker" or "keepass" or "keepassxc" or "1password" or "bitwarden" or "consent" or "logonui" or "windowsterminal" or "cmd" or "powershell" or "pwsh" or "conhost");
    static bool Selected(E e)=>e.TryGetCurrentPattern(SelectionItemPattern.Pattern,out var p)&&((SelectionItemPattern)p).Current.IsSelected;
    static string Context(E root,bool browser){
        var tabs=Find(root,ControlType.TabItem).Where(Selected).Select(e=>Id(e)+":"+Name(e));
        var docs=browser?Find(root,ControlType.Document).Select(d=>Id(d)+":"+Name(d)+":"+(d.TryGetCurrentPattern(ValuePattern.Pattern,out var value)?((ValuePattern)value).Current.Value:"")):Array.Empty<string>();
        return string.Join("|",tabs.Concat(docs));
    }
    public static string[] Labels(nint h,CancellationToken ct){
        Must(h!=0&&Notepad.GetForegroundWindow()==h&&IsWindowEnabled(h));
        var root=E.FromHandle(h);using var p=Process.GetProcessById(root.Current.ProcessId);
        Must(p.Id!=Environment.ProcessId&&!Protected(p.ProcessName.ToLowerInvariant()));
        var focus=E.FocusedElement;
        Must(focus!=null&&!focus.Current.IsPassword&&Belongs(focus,root));
        var labels=new List<string>();
        foreach(var element in Find(root,ControlType.Button,ControlType.CheckBox,ControlType.TabItem,ControlType.ComboBox,ControlType.Edit,ControlType.Hyperlink,ControlType.MenuItem)){
            ct.ThrowIfCancellationRequested();string name=Name(element);
            if(name.Length is 0 or >52||name.Any(char.IsDigit)||name.Contains('@')||name.Contains('/')||name.Contains(':'))continue;
            try{Intent.SafeField(name,element.Current.AutomationId,false,true,true,true);}catch(InvalidOperationException){continue;}
            if(element.Current.ControlType==ControlType.Edit&&(!element.TryGetCurrentPattern(ValuePattern.Pattern,out var value)||((ValuePattern)value).Current.Value!=""))continue;
            labels.Add(element.Current.LocalizedControlType+" "+name);
            if(labels.Count>=28)break;
        }
        Must(h==Notepad.GetForegroundWindow()&&Same(focus!,E.FocusedElement)&&!focus!.Current.IsPassword);
        return labels.Distinct().ToArray();
    }
    public static Surface Observe(Intent action,CancellationToken ct){
        var h=Notepad.GetForegroundWindow();
        Must(h!=0&&IsWindowEnabled(h));
        var root=E.FromHandle(h);var pid=root.Current.ProcessId;
        if(pid==Environment.ProcessId&&action.Verb==Verb.Launch){
            var path=Launch.Locate(action.Arg);
            using var self=Process.GetCurrentProcess();
            Must(root.Current.Name=="NOIR"&&Notepad.GetForegroundWindow()==h);
            return new(new Target(h,pid,self.StartTime.Ticks,h,Id(root),path,true,true),"Open "+action.Arg,root,action);
        }
        Must(pid!=Environment.ProcessId,"Focus the other application before reviewing.");
        using var p=Process.GetProcessById(pid);
        string app=p.ProcessName.ToLowerInvariant();
        Must(!Protected(app),"Protected application. Use it manually.");
        bool browser=app is "chrome" or "msedge";
        var focus=E.FocusedElement;
        Must(focus!=null&&!focus.Current.IsPassword&&Belongs(focus,root),"Private or inaccessible focus. Operation blocked.");
        string title=Name(root);
        if(action.Verb==Verb.Insert&&app=="notepad"){
            var nt=Notepad.Observe().target;
            return new(nt,"Notepad · blank editor",focus!,action,-1,true);
        }
        ct.ThrowIfCancellationRequested();
        var node=focus!;double pos=-1;
        string label=app+" · "+title;string state="";
        static IEnumerable<E> OpenWindows()=>E.RootElement.FindAll(TreeScope.Children,new PropertyCondition(E.ControlTypeProperty,ControlType.Window))
            .Cast<E>().Where(e=>e.Current.ProcessId!=Environment.ProcessId&&CanSee(e)&&e.Current.NativeWindowHandle!=0);
        switch(action.Verb){
            case Verb.Windows:
                var titles=new List<string>();
                foreach(var win in OpenWindows().Take(60)){
                    ct.ThrowIfCancellationRequested();
                    using var target=Process.GetProcessById(win.Current.ProcessId);
                    if(!Protected(target.ProcessName.ToLowerInvariant())&&Name(win)!="")titles.Add(Name(win));
                }
                label="Switch window + exact title\n"+string.Join("\n",titles);break;
            case Verb.Point:
                state=PointTarget.Bind(h);break;
            case Verb.Maximize:case Verb.Restore:
                node=root;
                var frame=Pattern<WindowPattern>(node,WindowPattern.Pattern).Current;
                Must(!frame.IsModal&&frame.CanMaximize,"This window cannot be resized.");
                Must(frame.WindowVisualState==(action.Verb==Verb.Maximize?WindowVisualState.Normal:WindowVisualState.Maximized),"Window already in that state or unavailable.");
                state=frame.WindowVisualState.ToString();break;
            case Verb.Inspect:
                var controls=Find(root,ControlType.TabItem,ControlType.Button,ControlType.Hyperlink,ControlType.Edit,ControlType.Document);
                var names=controls.Select(e=>e.Current.ControlType.ProgrammaticName.Split('.').Last()+" · "+Name(e)).Distinct().Take(40);
                label+="\nFocused · "+focus!.Current.LocalizedControlType+" "+Name(focus)+"\n"+string.Join("\n",names);
                break;
            case Verb.Launch:
                state=Launch.Locate(action.Arg);
                break;
            case Verb.Expand:case Verb.Collapse:
                node=Unique(Find(root,ControlType.TreeItem,ControlType.ComboBox,ControlType.Button,ControlType.MenuItem).Where(e=>Intent.Match(e.Current.Name,action.Arg)));
                var expansion=Pattern<ExpandCollapsePattern>(node,ExpandCollapsePattern.Pattern).Current.ExpandCollapseState;
                Must(expansion==(action.Verb==Verb.Expand?ExpandCollapseState.Collapsed:ExpandCollapseState.Expanded),"Already set or tree state unknown.");
                state=expansion.ToString();break;
            case Verb.Select:
                node=Unique(Find(root,ControlType.ListItem,ControlType.TreeItem,ControlType.DataItem,ControlType.RadioButton).Where(e=>Intent.Match(e.Current.Name,action.Arg)));
                Pattern<SelectionItemPattern>(node,SelectionItemPattern.Pattern);
                Must(!Selected(node),"Item already selected.");break;
            case Verb.Toggle:
                node=Unique(Find(root,ControlType.CheckBox,ControlType.Button).Where(e=>Intent.Match(e.Current.Name,action.Arg)));
                var toggle=Pattern<TogglePattern>(node,TogglePattern.Pattern).Current.ToggleState;
                Must(toggle!=ToggleState.Indeterminate);state=toggle.ToString();break;
            case Verb.Click:
                node=Unique(Find(root,ControlType.Button,ControlType.Hyperlink,ControlType.MenuItem).Where(e=>Intent.Match(e.Current.Name,action.Arg)));
                Pattern<InvokePattern>(node,InvokePattern.Pattern);break;
            case Verb.Window:
                node=Unique(OpenWindows().Where(e=>e.Current.NativeWindowHandle!=h&&Intent.Match(e.Current.Name,action.Arg)));
                using(var dest=Process.GetProcessById(node.Current.ProcessId)){
                    Must(!Protected(dest.ProcessName.ToLowerInvariant()),"Protected destination. Focus it manually.");
                    Must(!Pattern<WindowPattern>(node,WindowPattern.Pattern).Current.IsModal);
                    Must(node.Current.NativeWindowHandle!=0);
                    title+="|"+dest.Id+"|"+dest.StartTime.Ticks;
                }
                break;
            case Verb.NextTab:case Verb.PreviousTab:
                var tabs=Find(root,ControlType.TabItem);
                var active=Unique(tabs.Where(Selected));
                var parent=TreeWalker.RawViewWalker.GetParent(active);
                var peers=tabs.Where(e=>Same(TreeWalker.RawViewWalker.GetParent(e),parent)).ToList();
                Must(peers.Count>1,"No adjacent accessible tab.");
                int step=action.Verb==Verb.NextTab?1:-1;
                node=peers[(peers.IndexOf(active)+step+peers.Count)%peers.Count];
                Pattern<SelectionItemPattern>(node,SelectionItemPattern.Pattern);break;
            case Verb.Tab:
                node=Unique(Find(root,ControlType.TabItem).Where(e=>Intent.Match(e.Current.Name,action.Arg)));
                Must(!Selected(node),"That tab is already selected.");
                Pattern<SelectionItemPattern>(node,SelectionItemPattern.Pattern);
                break;
            case Verb.Focus:
                node=Unique(Find(root,ControlType.Edit,ControlType.Hyperlink,ControlType.Button,ControlType.ComboBox,ControlType.TreeItem,ControlType.ListItem,ControlType.Document,ControlType.DataItem)
                    .Where(e=>e.Current.IsKeyboardFocusable&&Intent.Match(e.Current.Name,action.Arg)));
                break;
            case Verb.Insert:
                Must(node.Current.ControlType==ControlType.Edit&&CanSee(node)&&node.Current.HasKeyboardFocus,"Focus a labeled, empty text input.");
                var value=Pattern<ValuePattern>(node,ValuePattern.Pattern).Current;
                Intent.SafeField(Name(node),node.Current.AutomationId,false,value.Value=="",true,!value.IsReadOnly);
                if(browser)Must(Find(root,ControlType.Document).Any(doc=>Belongs(node,doc)),"Only web page fields are eligible.");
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
                Must(pos>=0&&(action.Verb is Verb.Down or Verb.Bottom?pos<100:pos>0),"No further scroll available.");
                break;
        }
        ct.ThrowIfCancellationRequested();
        string context=Context(root,browser);
        if(browser&&action.Verb==Verb.Insert)Must(context.Length>0);
        var key=new Target(h,pid,p.StartTime.ToUniversalTime().Ticks,h,Id(node), $"{title}|{context}|{Id(focus!)}|{Name(node)}|{pos}|{action.Verb}|{state}",true,true);
        Must(h==Notepad.GetForegroundWindow()&&Same(focus!,E.FocusedElement));
        return new(key,action.Verb is Verb.Inspect or Verb.Windows?label:action.Verb==Verb.Point?$"{app} · One click at {state.Split('|')[0]}. Check the pointer. No semantic verification.":action.Verb==Verb.Launch?"Open "+action.Arg:$"{app} · {action.Verb} · {Name(node)}"+(action.Verb==Verb.Toggle?" · currently "+state:""),node,action,pos,false,state);
    }
    public static bool Apply(Surface original,Guard gate,Ticket ticket,string text,CancellationToken ct){
        if(original.Native)return Notepad.Apply(gate,ticket,text,ct);
        var current=Observe(original.Action,ct);var node=current.Node;
        Must(gate.Consume(ticket,current.Key,text,Environment.TickCount64));
        var h=(nint)current.Key.Window;
        if(current.Action.Verb==Verb.Launch)return Launch.Open(current.Action.Arg,current.Key,ct);
        if(current.Action.Verb==Verb.Window){
            var dest=(nint)node.Current.NativeWindowHandle;
            Must(Notepad.GetForegroundWindow()==h&&IsWindowEnabled(dest)&&Intent.Match(node.Current.Name,current.Action.Arg));
            ct.ThrowIfCancellationRequested();
            return SetForegroundWindow(dest)&&Notepad.GetForegroundWindow()==dest&&Same(node,E.FromHandle(dest));
        }
        void Check(){ct.ThrowIfCancellationRequested();Must(Notepad.GetForegroundWindow()==h&&IsWindowEnabled(h)&&CanSee(node)&&Belongs(node,E.FromHandle(h)));ct.ThrowIfCancellationRequested();}
        Check();
        Func<bool> verify;
        switch(current.Action.Verb){
            case Verb.Point:
                Check();return PointTarget.Click(h,current.Binding,ct);
            case Verb.Maximize:case Verb.Restore:
                var frame=Pattern<WindowPattern>(node,WindowPattern.Pattern);
                var goal=current.Action.Verb==Verb.Maximize?WindowVisualState.Maximized:WindowVisualState.Normal;
                Check();frame.SetWindowVisualState(goal);
                verify=()=>frame.Current.WindowVisualState==goal;break;
            case Verb.Top:case Verb.Bottom:
                var list=Pattern<ScrollPattern>(node,ScrollPattern.Pattern);
                double end=current.Action.Verb==Verb.Top?0:100;
                Check();list.SetScrollPercent(ScrollPattern.NoScroll,end);
                verify=()=>Math.Abs(list.Current.VerticalScrollPercent-end)<.1;break;
            case Verb.Click:
                var invoke=Pattern<InvokePattern>(node,InvokePattern.Pattern);
                var before=Name(E.FromHandle(h));
                Check();invoke.Invoke();
                // An invoke acknowledgement alone cannot establish a result.
                for(int attempt=0;attempt<12;attempt++){
                    ct.ThrowIfCancellationRequested();
                    if(Notepad.GetForegroundWindow()!=h)return false;
                    if(Name(E.FromHandle(h))!=before)return true;
                    Thread.Sleep(70);
                }
                return false;
            case Verb.Expand:case Verb.Collapse:
                var group=Pattern<ExpandCollapsePattern>(node,ExpandCollapsePattern.Pattern);Check();
                bool expand=current.Action.Verb==Verb.Expand;
                if(expand)group.Expand();else group.Collapse();
                verify=()=>group.Current.ExpandCollapseState==(expand?ExpandCollapseState.Expanded:ExpandCollapseState.Collapsed);break;
            case Verb.Toggle:
                var box=Pattern<TogglePattern>(node,TogglePattern.Pattern);
                var prior=box.Current.ToggleState;Must(current.Label.EndsWith("currently "+prior,StringComparison.Ordinal));Check();box.Toggle();
                verify=()=>box.Current.ToggleState==(prior==ToggleState.On?ToggleState.Off:ToggleState.On);break;
            case Verb.Select:case Verb.NextTab:case Verb.PreviousTab:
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
