using System.Text.RegularExpressions;
namespace Noir;

public static class DeviceMetrics
{
    public static string[] Phrases=>["the blue train arrives at ten","the green book is on the table","the red door is open"];
    public static double Db(double rms)=>20*Math.Log10(Math.Clamp(rms,.00001,1));
    public static bool Match(string transcript,string reference)=>
        Regex.Replace(transcript.ToLowerInvariant(),"[^a-z0-9]+"," ").Trim().Replace(" 10"," ten")==reference;
    public static string Result(float[] samples,string heard,string expected,double room,double playback,long ms){
        double peak=samples.Select(x=>Math.Abs(x)).DefaultIfEmpty().Max();
        var quality=peak>.988?"Clipping possible":peak<.025?"Quiet input":"Signal detected";
        return $"{quality} · peak {Db(peak):F0} dBFS · decode {ms} ms\nQuiet room {Db(room):F0} dBFS · During playback {Db(playback):F0} dBFS\nExpected “{expected}” · {(Match(heard,expected)?"Matched":"Check wording")}\nPlayback levels include room noise. This does not prove echo cancellation.";
    }
}
