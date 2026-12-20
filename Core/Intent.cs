namespace Noir;
public enum Verb { Inspect, Focus, Insert, Down, Up, Tab, Window }
public record Intent(Verb Verb,string Arg="")
{
    public static Intent Parse(string input){
        var s=Guard.Validate(input).Trim();var normalized=s.TrimEnd('.','۔','?').ToLowerInvariant();
        if(normalized is "inspect" or "inspect window" or "read window" or "what's on my screen" or "ونڈو دکھاؤ")return new(Verb.Inspect);
        if(normalized is "scroll down" or "neeche karo" or "نیچے کرو" or "نیچے سکرول کرو")return new(Verb.Down);
        if(normalized is "scroll up" or "upar karo" or "اوپر کرو")return new(Verb.Up);
        foreach(var (prefix,v) in new[]{("focus ",Verb.Focus),("switch tab ",Verb.Tab),("switch window ",Verb.Window),("ونڈو بدلو ",Verb.Window),("فوکس ",Verb.Focus),("type ",Verb.Insert),("لکھو ",Verb.Insert)})
            if(s.StartsWith(prefix,StringComparison.OrdinalIgnoreCase))return new(v,Guard.Validate(s[prefix.Length..].Trim()));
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
