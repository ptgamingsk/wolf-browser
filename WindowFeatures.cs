using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;

namespace WolfBrowser;
internal sealed partial class Browser
{
    [StructLayout(LayoutKind.Sequential)] struct NativePoint { public int X,Y; }
    [DllImport("user32.dll")] static extern bool GetCursorPos(out NativePoint point);
    [DllImport("user32.dll")] static extern bool ReleaseCapture();
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr hwnd,uint msg,IntPtr wp,IntPtr lp);
    static bool IsOnElement(FrameworkElement element,MouseEventArgs e)
    {
        if(element.Visibility!=Visibility.Visible)return false;
        var pt=e.GetPosition(element);return pt.X>=0&&pt.Y>=0&&pt.X<=element.ActualWidth&&pt.Y<=element.ActualHeight;
    }
    void DragNativeWindow(MouseButtonEventArgs e)
    {
        try{
            var hwnd=new WindowInteropHelper(this).Handle;
            var pt=PointToScreen(e.GetPosition(this));
            ReleaseCapture();
            int lp=unchecked(((int)pt.X&0xffff)|(((int)pt.Y&0xffff)<<16));
            SendMessage(hwnd,0x00A1,new IntPtr(2),new IntPtr(lp));
        }catch{try{DragMove();}catch{}}
    }
    void DragOrDetach(Tab t,int index)
    {
        bool escaped=false,released=false;
        QueryContinueDragEventHandler handler=(_,e)=>{if(e.EscapePressed)escaped=true;else if((e.KeyStates&DragDropKeyStates.LeftMouseButton)==0)released=true;};
        t.Header.QueryContinueDrag+=handler;
        DragDropEffects result;
        try{result=DragDrop.DoDragDrop(t.Header,new DataObject(tabDragFormat,index.ToString()),DragDropEffects.Move);}
        finally{t.Header.QueryContinueDrag-=handler;}
        if(result!=DragDropEffects.None||escaped||!released||t.Closed||closing||!GetCursorPos(out var cursor))return;
        var pt=PointFromScreen(new Point(cursor.X,cursor.Y));
        var origin=t.Header.TranslatePoint(new Point(0,0),this);
        if(pt.Y<origin.Y-28||pt.Y>origin.Y+t.Header.ActualHeight+28||pt.X< -20||pt.X>ActualWidth+20)DetachTab(t);
    }
    bool OpenWindow(string? url)
    {
        try{
            var info=new ProcessStartInfo(Environment.ProcessPath??throw new InvalidOperationException("Chýba cesta k prehliadaču.")){UseShellExecute=false};
            info.ArgumentList.Add("--new-window");
            if(privateMode)info.ArgumentList.Add("--private");
            else if(profileId!=null){info.ArgumentList.Add("--profile");info.ArgumentList.Add(profileId);}
            if(Allowed(url))info.ArgumentList.Add(url!);
            using var process=Process.Start(info)??throw new InvalidOperationException("Nové okno sa nepodarilo spustiť.");
            return true;
        }catch(Exception ex){MessageBox.Show(this,ex.Message,"WOLF Browser");return false;}
    }
    void DetachTab(Tab t)
    {
        if(t.Closed||closing)return;
        if(!t.IsHome&&Allowed(t.PendingUrl)&&MessageBox.Show(this,"Karta sa v novom okne načíta znova. Neuložený formulár alebo prehrávanie sa nemusí zachovať. Presunúť kartu?","WOLF Browser",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
        if(OpenWindow(t.IsHome?null:t.PendingUrl))CloseTab(t);
    }
    static string MenuGlyph(string text)
    {
        if(text.Contains("karta",StringComparison.OrdinalIgnoreCase)||text.Contains("kartu",StringComparison.OrdinalIgnoreCase))return "▤";
        if(text.Contains("okno",StringComparison.OrdinalIgnoreCase))return "▣";
        if(text.Contains("zálož",StringComparison.OrdinalIgnoreCase))return "★";
        if(text.Contains("História",StringComparison.OrdinalIgnoreCase))return "◷";
        if(text.Contains("Stiahnut",StringComparison.OrdinalIgnoreCase))return "↓";
        if(text.Contains("Update")||text.Contains("Sync"))return "⟳";
        if(text.Contains("Heslá")||text.Contains("hesiel")||text.Contains("Súkromie"))return "◈";
        if(text.Contains("Nájsť"))return "⌕";
        if(text.Contains("Nastavenia")||text.Contains("Prispôsobiť"))return "⚙";
        if(text.Contains("Rozšírenia"))return "✚";
        return "◇";
    }
}
