using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
namespace Noir;

internal static class ScreenShot
{
    [DllImport("user32")] static extern nint GetDC(nint h);
    [DllImport("user32")] static extern int ReleaseDC(nint h,nint dc);
    [DllImport("user32")] static extern int GetSystemMetrics(int key);
    [DllImport("user32")] static extern bool GetWindowRect(nint h,out Rect r);
    [DllImport("gdi32")] static extern nint CreateCompatibleDC(nint dc);
    [DllImport("gdi32")] static extern nint CreateCompatibleBitmap(nint dc,int w,int h);
    [DllImport("gdi32")] static extern nint SelectObject(nint dc,nint obj);
    [DllImport("gdi32")] static extern bool DeleteObject(nint obj);
    [DllImport("gdi32")] static extern bool DeleteDC(nint dc);
    [DllImport("gdi32")] static extern bool BitBlt(nint dest,int x,int y,int w,int h,nint src,int left,int top,int flags);
    [StructLayout(LayoutKind.Sequential)]struct Rect{public int L,T,R,B;}
    public static byte[] Grab(nint active,bool all,int limit=2000){
        int x=GetSystemMetrics(76),y=GetSystemMetrics(77),w=GetSystemMetrics(78),h=GetSystemMetrics(79);
        if(!all){
            if(!GetWindowRect(active,out var r))throw new InvalidOperationException("Window unavailable.");
            int right=Math.Min(x+w,r.R),bottom=Math.Min(y+h,r.B);
            x=Math.Max(x,r.L);y=Math.Max(y,r.T);w=right-x;h=bottom-y;
        }
        if(w<20||h<20||(long)w*h>48000000||active!=Notepad.GetForegroundWindow())throw new InvalidOperationException("Screen changed or unavailable.");
        var src=GetDC(0);var dc=CreateCompatibleDC(src);var bitmap=CreateCompatibleBitmap(src,w,h);
        try{
            if(bitmap==0||dc==0||src==0)throw new InvalidOperationException("Capture unavailable.");
            var old=SelectObject(dc,bitmap);
            var ok=BitBlt(dc,0,0,w,h,src,x,y,0x00CC0020);SelectObject(dc,old);
            if(!ok||active!=Notepad.GetForegroundWindow())throw new InvalidOperationException("Capture cancelled. Check focus.");
            BitmapSource pixels=Imaging.CreateBitmapSourceFromHBitmap(bitmap,0,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());
            double scale=Math.Min(1,(double)limit/Math.Max(w,h));
            if(scale<1)pixels=new TransformedBitmap(pixels,new ScaleTransform(scale,scale));
            var encoder=new JpegBitmapEncoder{QualityLevel=87};encoder.Frames.Add(BitmapFrame.Create(pixels));
            using var ms=new MemoryStream();encoder.Save(ms);return ms.ToArray();
        }finally{DeleteObject(bitmap);DeleteDC(dc);ReleaseDC(0,src);}
    }
    internal static bool Approve(Window owner,byte[] jpeg,string title){
        var view=new BitmapImage();view.BeginInit();view.CacheOption=BitmapCacheOption.OnLoad;
        using var stream=new MemoryStream(jpeg);view.StreamSource=stream;view.EndInit();
        var dlg=new Window{Owner=owner,Title="NOIR • Review screen sharing",WindowStartupLocation=WindowStartupLocation.CenterScreen,
            Topmost=true,Width=Math.Min(SystemParameters.WorkArea.Width*.88,1050),Height=SystemParameters.WorkArea.Height*.8,Background=Brushes.Black};
        var box=new DockPanel{Margin=new Thickness(16)};
        var msg=new TextBlock{Text=title+"\nCheck for sensitive details and overlapping windows. Only this image and your question will be sent.",Foreground=Brushes.White,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(4,4,4,12)};
        var panel=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};
        var no=new Button{Content="Cancel",IsCancel=true,IsDefault=true,Padding=new Thickness(18,8,18,8)};
        var yes=new Button{Content="Send this image once",Margin=new Thickness(10,0,0,0),Padding=no.Padding};
        yes.Click+=(_,_)=>dlg.DialogResult=true;panel.Children.Add(no);panel.Children.Add(yes);
        DockPanel.SetDock(msg,Dock.Top);DockPanel.SetDock(panel,Dock.Bottom);box.Children.Add(msg);box.Children.Add(panel);
        box.Children.Add(new Image{Source=view,Stretch=Stretch.Uniform});dlg.Content=box;
        return dlg.ShowDialog()==true;
    }
}
