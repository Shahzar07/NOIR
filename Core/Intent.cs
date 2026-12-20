namespace Noir;
public enum Verb { Inspect, Focus, Insert, Down, Up, Tab, Window, Launch, Click, Expand, Collapse, Select, Toggle, Maximize, Restore, Top, Bottom, Windows, Point, NextTab, PreviousTab }
public record Intent(Verb Verb,string Arg="")
{
    // Explicit English conjunctions only. Once dictation begins the rest stays literal.
    public static Intent[] Sequence(string input){
        var remaining=Guard.Validate(input).Trim();
        var items=new List<Intent>();
        while(true){
            var split=System.Text.RegularExpressions.Regex.Match(remaining,@"(?i),? +(?:and +)?then +");
            if(!split.Success||remaining.StartsWith("type ",StringComparison.OrdinalIgnoreCase)){
                items.Add(Parse(remaining));break;
            }
            items.Add(Parse(remaining[..split.Index]));
            remaining=remaining[(split.Index+split.Length)..].Trim();
            if(items.Count>=6)throw new InvalidOperationException("Limit local requests to six steps.");
        }
        if(items.Count>1&&items.Any(a=>a.Verb is Verb.Inspect or Verb.Windows or Verb.Point||a.Arg.Contains('\n')||a.Arg.Length>500)
            ||items.SkipLast(1).Any(a=>a.Verb==Verb.Click))
            throw new InvalidOperationException("Use inspection alone and clicks last. Keep each step under 500 characters.");
        return items.ToArray();
    }
    public static bool CanReview(string input){
        try{Sequence(input);return true;}catch(InvalidOperationException){return false;}
    }
    public static bool TryCommand(string input,out Intent? command){
        try{command=Parse(input);return true;}catch(InvalidOperationException){command=null;return false;}
    }
    public static Intent Parse(string input){
        var s=Guard.Validate(input).Trim();var normalized=s.TrimEnd('.','۔','?').ToLowerInvariant();
        if(normalized is "next tab" or "switch to the next tab")return new(Verb.NextTab);
        if(normalized is "previous tab" or "switch to the previous tab")return new(Verb.PreviousTab);
        if(normalized is "maximize window" or "maximise window")return new(Verb.Maximize);
        if(normalized=="restore window")return new(Verb.Restore);
        if(normalized is "list windows" or "show windows")return new(Verb.Windows);
        if(normalized=="click here")return new(Verb.Point);
        if(normalized=="scroll to top")return new(Verb.Top);
        if(normalized=="scroll to bottom")return new(Verb.Bottom);
        if(normalized.StartsWith("open ")||normalized.StartsWith("launch ")){
            var name=normalized[(normalized.IndexOf(' ')+1)..].Trim() switch{"google chrome"=>"chrome","microsoft edge"=>"edge","explorer"=>"file explorer","microsoft paint"=>"paint","note pad"=>"notepad",var a=>a};
            if(name is "notepad" or "calculator" or "file explorer" or "chrome" or "edge" or "paint" or "character map" or "word" or "excel" or "powerpoint" or "firefox")return new(Verb.Launch,name);
            throw new InvalidOperationException("No approved launch target. Open it manually and use list windows.");
        }
        if(normalized is "inspect" or "inspect window" or "read window" or "what's on my screen" or "ونڈو دکھاؤ")return new(Verb.Inspect);
        if(normalized is "scroll down" or "neeche karo" or "نیچے کرو" or "نیچے سکرول کرو")return new(Verb.Down);
        if(normalized is "scroll up" or "upar karo" or "اوپر کرو")return new(Verb.Up);
        foreach(var (prefix,v) in new[]{("focus ",Verb.Focus),("click ",Verb.Click),("select ",Verb.Select),("expand ",Verb.Expand),("collapse ",Verb.Collapse),("toggle ",Verb.Toggle),("switch tab ",Verb.Tab),("switch window ",Verb.Window),("ونڈو بدلو ",Verb.Window),("فوکس ",Verb.Focus),("type ",Verb.Insert),("لکھو ",Verb.Insert)})
            if(s.StartsWith(prefix,StringComparison.OrdinalIgnoreCase)){
                var arg=Guard.Validate(s[prefix.Length..].Trim());
                if(v is Verb.Click or Verb.Toggle or Verb.Select or Verb.Expand or Verb.Collapse){
                    var allowed=arg.Length<=90&&!arg.Contains('\n')&&!System.Text.RegularExpressions.Regex.IsMatch(arg,
                        @"(?i)\b(send|delete|remove|pay|confirm|order|buy|sell|trade|grant|install|execute|publish|post|accept|submit|allow|share|transfer|purchase|checkout|save|upload|authorize|download|reset|sign|agree|unsubscribe|permission|enable|disable|run|close|dismiss|discard|approve|connect|cancel|ok|yes)\b");
                    if(!allowed)throw new InvalidOperationException("Sensitive or ambiguous control. Use it manually.");
                }
                return new(v,arg);
            }
        throw new InvalidOperationException("Use inspect, scroll down/up, focus NAME, switch tab NAME or type TEXT. For prose use Text mode.");
    }
    public static void SafeField(string label,string id,bool password,bool empty,bool enabled,bool writable){
        string[] banned={"password","passcode","otp","one-time","one time","verification","credit","card","cvc","cvv","security","pin code","secret","token","address and search","address bar","urlbar","omnibox","terminal","console","powershell","command line","authenticator","iban","account number","routing number","pin number","api key","api_key","private key","پاس ورڈ"};
        var data=label+" "+id;
        if(password||!empty||!enabled||!writable||string.IsNullOrWhiteSpace(label)||label.Trim().Equals("PIN",StringComparison.OrdinalIgnoreCase)||banned.Any(x=>data.Contains(x,StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException("Choose a labeled, empty, writable, non-sensitive text field.");
    }
    public static bool Match(string name,string arg)=>!string.IsNullOrWhiteSpace(arg)&&name.Trim().Equals(arg.Trim(),StringComparison.OrdinalIgnoreCase);
    public static string Clean(string label)=>new string(label.Where(c=>!char.IsControl(c)&&char.GetUnicodeCategory(c)!=System.Globalization.UnicodeCategory.Format).Take(90).ToArray());
}
