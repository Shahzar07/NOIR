using System.Text.Json;
using System.Threading.Channels;

namespace Noir;

// One decoder per turn, fed concurrently with capture. No partial is an action.
public sealed class EnglishStream
{
    public const string DirectoryName="vosk-model-small-en-us-0.15";
    static readonly object sync=new();
    static Vosk.Model? english;
    static Vosk.Model Load(string root){
        lock(sync){
            if(english==null){
                Vosk.Vosk.SetLogLevel(-1);
                english=new Vosk.Model(Path.Combine(root,DirectoryName));
            }
            return english;
        }
    }
    // Re-decode only unresolved short app requests. Never use fuzzy aliases or act on the correction.
    public static bool NeedsSecondPass(string first){
        var line=first.Trim().ToLowerInvariant();
        return (line.StartsWith("open ")||line.StartsWith("launch "))&&line.Split(' ').Length<=4
            &&!line.Contains(" then ")&&!Intent.CanReview(line);
    }
    public static async Task<string?> SuggestApp(string root,string first,float[] pcm,CancellationToken ct){
        if(!NeedsSecondPass(first)||pcm.Length<3200||pcm.Length>16000*5||pcm.All(x=>Math.Abs(x)<.003f))return null;
        try{
            var candidate=await Task.Run(()=>{
                // A constrained vocabulary can force a match. This is a suggestion only.
                string[] names={"notepad","note pad","calculator","file explorer","chrome","google chrome","edge","microsoft edge"};
                var grammar=JsonSerializer.Serialize(names.SelectMany(n=>new[]{"open "+n,"launch "+n}).Append("[unk]"));
                using var recognizer=new Vosk.VoskRecognizer(Load(root),16000f,grammar);
                var samples=pcm.Select(f=>(short)Math.Clamp(f*32768f,-32768f,32767f)).ToArray();
                var bytes=new byte[samples.Length*2];Buffer.BlockCopy(samples,0,bytes,0,bytes.Length);
                ct.ThrowIfCancellationRequested();
                var done=recognizer.AcceptWaveform(bytes,bytes.Length);
                ct.ThrowIfCancellationRequested();
                return Field(done?recognizer.Result():recognizer.FinalResult(),"text");
            },ct).ConfigureAwait(false);
            if(Intent.TryCommand(candidate,out var command)&&command?.Verb==Verb.Launch)
                return "open "+command.Arg;
        }catch(OperationCanceledException){throw;}catch{ /* Preserve the first transcript if the local model is unavailable. */ }
        return null;
    }
    public static void Warm(string root)=>Load(root);
    readonly Channel<byte[]> queue=Channel.CreateBounded<byte[]>(new BoundedChannelOptions(330){SingleReader=true});
    readonly Task<string> result;
    volatile bool stopped;
    public EnglishStream(string root,Action<string> partial){
        result=Task.Run(async ()=>{
            var completed=new List<string>();
            string previous="";
            using var engine=new Vosk.VoskRecognizer(Load(root),16000f);
            int bytes=0;
            await foreach(var block in queue.Reader.ReadAllAsync()){
                if(stopped)throw new OperationCanceledException();
                bytes+=block.Length;
                if(bytes>16000*2*22)throw new InvalidDataException();
                bool end=engine.AcceptWaveform(block,block.Length);
                string piece=Field(end?engine.Result():engine.PartialResult(),end?"text":"partial");
                string line=string.Join(" ",completed.Append(piece)).Trim();
                if(end&&piece.Length>0)completed.Add(piece);
                if(!stopped&&line.Length>0&&previous!=line){previous=line;partial(line);}
            }
            if(stopped)throw new OperationCanceledException();
            return string.Join(" ",completed.Append(Field(engine.FinalResult(),"text"))).Trim();
        });
        _=result.ContinueWith(t=>{_=t.Exception;},TaskContinuationOptions.OnlyOnFaulted);
    }
    static string Field(string json,string name){
        using var root=JsonDocument.Parse(json);
        return root.RootElement.GetProperty(name).GetString()??"";
    }
    public void Push(byte[] block){
        if(stopped||block.Length%2!=0||!queue.Writer.TryWrite(block))throw new InvalidOperationException("Voice buffer closed.");
    }
    public Task<string> Finish(){queue.Writer.TryComplete();return result;}
    public void Cancel(){stopped=true;queue.Writer.TryComplete();}
}
