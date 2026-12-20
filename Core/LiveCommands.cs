using System.Text.Json;
namespace Noir;

public sealed record LiveDecision(string Reply,Intent[] Steps);
public static class LiveCommands
{
    public static bool FastNavigation(Verb verb)=>verb is Verb.Up or Verb.Down or Verb.Top or Verb.Bottom or Verb.Maximize or Verb.Restore or Verb.Launch or Verb.NextTab or Verb.PreviousTab;
    public static string Plain(string speech){
        string text=speech.Trim();
        foreach(var prefix in new[]{"hey noir ","noir ","can you ","could you ","please "}){
            if(text.StartsWith(prefix,StringComparison.OrdinalIgnoreCase))text=text[prefix.Length..].TrimStart();
        }
        return text;
    }
    public static LiveDecision Decode(string json){
        using var parsed=JsonDocument.Parse(json);
        var root=parsed.RootElement;
        if(root.ValueKind!=JsonValueKind.Object||root.EnumerateObject().Count()!=2||
           !root.TryGetProperty("reply",out var reply)||reply.ValueKind!=JsonValueKind.String||
           !root.TryGetProperty("steps",out var steps)||steps.ValueKind!=JsonValueKind.Array)throw new InvalidOperationException("Unrecognized reply. No action.");
        if(steps.GetArrayLength()==0)return new(Guard.Validate(reply.GetString()!),[]);
        if(reply.GetString()!="")throw new InvalidOperationException("Ambiguous plan. No action.");
        var parsedSteps=Intelligence.ParsePlan(steps.GetRawText());
        if(parsedSteps.SkipLast(1).Any(a=>a.Verb==Verb.Click))throw new InvalidOperationException("Review navigation separately.");
        return new("",parsedSteps);
    }
}
