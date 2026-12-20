using System.Diagnostics;
namespace Noir;

public record Target(long Window, int Pid, long Started, long Edit, string Runtime, string Tab, bool Empty, bool Focused);
public sealed record Ticket(Target Target, string Text, long Time);
public sealed class Guard
{
    private Ticket? pending;
    public void Stop() => Interlocked.Exchange(ref pending,null);
    public static string Validate(string text)
    {
        if (string.IsNullOrWhiteSpace(text) || text.Length > 2000 ||
            text.Any(c=>char.IsControl(c) && c!='\n' && c!='\r' && c!='\t' ||
                        c is >= '\u202a' and <= '\u202e' or >= '\u2066' and <= '\u2069'))
            throw new InvalidOperationException("Use 1 to 2,000 visible characters without hidden controls.");
        return text.ReplaceLineEndings("\r\n");
    }
    public Ticket Preview(Target target,string text,long now)
    {
        Stop();
        if(!target.Empty || !target.Focused || target.Edit==0 || target.Window==0 || string.IsNullOrEmpty(target.Runtime))
            throw new InvalidOperationException("Focus a blank Notepad editing area.");
        return pending=new(target,Validate(text),now);
    }
    public bool Consume(Ticket ticket,Target current,string text,long now)
    {
        var p=Interlocked.Exchange(ref pending,null);
        return ReferenceEquals(p,ticket) && p.Target==current && p.Text==Validate(text) &&
               now>=p.Time && now-p.Time<30000;
    }
    public static bool Verified(Target before,Target after,string expected,string actual) =>
        (before with {Empty=false})==after && expected.ReplaceLineEndings()==actual.ReplaceLineEndings();
}
