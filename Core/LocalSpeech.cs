using Whisper.net;
using System.Security.Cryptography;
namespace Noir;
public sealed class LocalSpeech
{
    public const string Hash="422F1AE452ADE6F30A004D7E5C6A43195E4433BC370BF23FAC9CC591F01A8898";
    static readonly SemaphoreSlim mutex=new(1,1);
    static readonly Dictionary<string,WhisperFactory> loaded=new();
    const string Tiny="818710568DA3CA15689E31A743197B520007872FF9576237BDA97BD1B469C3D7";
    public static async Task<string> Run(string file,float[] samples,string lang,CancellationToken ct)
    {
        if(samples.Length<3200||samples.Length>16000*31||samples.All(f=>Math.Abs(f)<.003f))return "";
        await mutex.WaitAsync(ct);
        try{
            if(!loaded.TryGetValue(file,out var factory)){
                using var fs=File.OpenRead(file);
                if(Convert.ToHexString(await SHA256.HashDataAsync(fs,ct))!=(Path.GetFileName(file) switch{"tiny.en.bin"=>"C77C5766F1CEF09B6B7D47F21B546CBDDD4157886B3B5D6D4F709E91E66C7C2B","base.en.bin"=>"4BAF70DD0D7C4247BA2B81FAFD9C01005AC77C2F9EF064E00DCF195D0E2FDD2F","tiny.bin"=>Tiny,"small.bin"=>"AE85E4A935D7A567BD102FE55AFC16BB595BDB618E11B2FC7591BC08120411BB",_=>Hash}))throw new InvalidDataException("Invalid model");
                factory=loaded[file]=WhisperFactory.FromPath(file);
            }
            var builder=factory.CreateBuilder().WithThreads(Math.Clamp(Environment.ProcessorCount-1,1,6)).WithNoContext().WithLanguage(lang=="mix"?"ur":lang);
            if(lang=="mix")builder.WithPrompt("اردو اور English میں بات کریں۔ Chrome, Edge, Windows, email, project, NOIR.");
            using var processor=builder.Build();
            var lines=new List<string>();
            await foreach(var segment in processor.ProcessAsync(samples,ct))lines.Add(segment.Text.Trim());
            return string.Join(" ",lines).Trim();
        }finally{mutex.Release();}
    }
}
