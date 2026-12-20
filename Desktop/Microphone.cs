using System.Text.Json;
using System.Windows;
using System.Windows.Media;
namespace Noir;
public partial class Panel
{
    sealed record InputDevice(string Key,string Name);
    bool scanning,echoReady;
    int micFrames;
    double strongest;
    long lastLevel;
    static InputDevice DefaultInput=>new("","Windows default microphone");
    string InputId=>(InputChoice.SelectedItem as InputDevice)?.Key??"";
    void ScanMics(object sender,RoutedEventArgs e){
        if(capture||job!=null||rec!=null||!ready)return;
        if(MessageBox.Show(this,"Open the default microphone briefly to list device names? No audio will be decoded, saved or sent.","Choose an input",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
        Cancel();scanning=true;BeginAudio();Voice.IsEnabled=false;ShowState("Finding microphones","Checking local audio devices.");
    }
    void ListInputs(JsonElement data){
        var current=InputId;
        var devices=new List<InputDevice>{DefaultInput};
        foreach(var item in data.GetProperty("list").EnumerateArray().Take(40)){
            string key=item.GetProperty("key").GetString()??"";
            if(key!="")devices.Add(new(key,Intent.Clean(item.GetProperty("name").GetString()??"Microphone")));
        }
        if(current!=""&&!devices.Any(d=>d.Key==current)){Abort("The selected microphone disappeared. Choose another input.");return;}
        InputChoice.ItemsSource=devices;
        InputChoice.SelectedItem=devices.First(d=>d.Key==current);
    }
    void Level(double level){
        lastLevel=Environment.TickCount64;micFrames++;strongest=Math.Max(strongest,level);
        Wave(level);
        if(checkingAudio&&levelsTest.Count<360)levelsTest.Add(level);
        if(micFrames==50&&strongest<.0001&&!checkingAudio&&!barge)
            ShowState("No microphone signal","Check mute. Press Stop, then Voice, apps and privacy → Find mics.");
        if(micFrames>50&&level>.0001&&State.Text=="No microphone signal")ShowState("Listening","Signal detected. Speak now.");
    }
    static string DeviceFailure(string? reason)=>reason switch{
        "NotAllowedError"=>"Microphone access denied. Check Windows Privacy & security → Microphone → desktop apps.",
        "NotFoundError" or "OverconstrainedError" or "Ended"=>"The selected microphone is missing or disconnected. Use Find mics.",
        "NotReadableError"=>"Microphone is busy or unavailable. Close other recording software and retry.",
        _=>"Cannot start the selected microphone. Check WebView2 and Windows sound settings."
    };
    static async Task<string> Recover(string path,byte[] bytes,CancellationToken ct){
        if(bytes.Length<3200)return "";
        var input=new short[bytes.Length/2];Buffer.BlockCopy(bytes,0,input,0,bytes.Length);
        int peak=input.Max(x=>Math.Abs((int)x));
        if(peak<24)return "";
        double gain=Math.Clamp(8000.0/peak,1,16);
        if(gain>1){
            for(int i=0;i<input.Length;i++)input[i]=(short)(input[i]*gain);
            Buffer.BlockCopy(input,0,bytes,0,bytes.Length);
        }
        var rec=new EnglishStream(path,_=>{});
        using var reg=ct.Register(rec.Cancel);
        for(int i=0;i<bytes.Length;i+=4096)rec.Push(bytes[i..Math.Min(bytes.Length,i+4096)]);
        return await rec.Finish().WaitAsync(ct);
    }
}
