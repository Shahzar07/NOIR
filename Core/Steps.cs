namespace Noir;
public sealed class Steps
{
    public IReadOnlyList<Intent> Items {get;}
    public int Index {get;private set;}
    public bool Active=>Index<Items.Count;
    public Intent Next=>Active?Items[Index]:throw new InvalidOperationException("No pending action.");
    public Steps(Intent[] actions){if(actions.Length is <1 or >6)throw new InvalidOperationException("Plan size invalid.");Items=Array.AsReadOnly(actions.ToArray());}
    public string Describe()=>string.Join("\n",Items.Select((a,i)=>$"{(i==Index?"►":i<Index?"✓":"·")} {i+1}  {a.Verb} {a.Arg}"));
    public void Complete(bool verified){if(!Active||!verified){Stop();return;}Index++;}
    public void Stop()=>Index=Items.Count;
}
