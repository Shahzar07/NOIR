using System.Windows;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Diagnostics;
namespace Noir;

public partial class Panel
{
    bool mini;
    readonly double[] levels=new double[23];
    void InitPanel(){
        for(int i=0;i<levels.Length;i++)
            Meter.Children.Add(new Rectangle{Width=2,Margin=new Thickness(1,0,1,0),RadiusX=1,RadiusY=1,VerticalAlignment=VerticalAlignment.Center,
                Fill=new SolidColorBrush(Color.FromRgb((byte)(130+i*2),(byte)(230-i*3),(byte)(205+i*2)))});
        Wave(0);
        Settings.Expanded+=(_,_)=>ClampPanel();
        SizeChanged+=(_,_)=>ClampPanel();
    }
    void ClampPanel(){
        if(!IsLoaded)return;
        var work=SystemParameters.WorkArea;
        if(Left>=work.Left&&Left<work.Right&&Top>=work.Top&&Top<work.Bottom&&Top+ActualHeight>work.Bottom)
            Top=Math.Max(work.Top,work.Bottom-ActualHeight-6);
    }
    void Wave(double rms){
        Array.Copy(levels,1,levels,0,levels.Length-1);
        levels[^1]=Math.Clamp(Math.Sqrt(Math.Max(0,rms))*2.6,0,1);
        if(!capture)Array.Clear(levels);
        for(int i=0;i<levels.Length;i++){
            var b=(Rectangle)Meter.Children[i];
            b.Opacity=capture?1:.64;
            b.Height=capture?3+levels[i]*26:3+Math.Abs(Math.Sin(i*.86)*Math.Cos(i*.29))*17;
        }
    }
    void Compact(bool value){
        mini=value;Fold.Content=value?"Expand":"Mini";
        if(mini)Settings.IsExpanded=false;
        Composer.Visibility=Tools.Visibility=Keys.Visibility=Settings.Visibility=mini?Visibility.Collapsed:Visibility.Visible;
    }
    void FoldPanel(object sender,RoutedEventArgs e){if(ticket==null)Compact(!mini);}
    void SoundDevices(object sender,RoutedEventArgs e){
        try{Process.Start(new ProcessStartInfo("ms-settings:sound"){UseShellExecute=true});}
        catch{ShowState("Sound settings","Choose your default devices in Windows Settings under Sound.");}
    }
}
