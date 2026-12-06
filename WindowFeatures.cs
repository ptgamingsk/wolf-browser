using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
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
    bool localTabDrop,skipSessionSave;
    string SharedTabFormat=>"WOLF-Browser-Window-"+Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(folder.ToUpperInvariant())));
    sealed record TransferTab(string? Url,bool Pinned);
    TransferTab? ReadCrossTab(IDataObject data)
    {
        if(privateMode||data.GetDataPresent(tabDragFormat)||!data.GetDataPresent(SharedTabFormat))return null;
        try{if(data.GetData(SharedTabFormat) is not string value||value.Length>40000)return null;var t=JsonSerializer.Deserialize<TransferTab>(value);return t!=null&&(t.Url==null||Allowed(t.Url))?t:null;}catch{return null;}
    }
    void CrossWindowDragOver(object sender,DragEventArgs e)
    {
        if(e.Data.GetDataPresent(tabDragFormat))return;
        e.Effects=ReadCrossTab(e.Data)!=null?DragDropEffects.Move:DragDropEffects.None;e.Handled=true;
    }
    void CrossWindowDrop(object sender,DragEventArgs e)
    {
        if(e.Data.GetDataPresent(tabDragFormat))return;
        var payload=ReadCrossTab(e.Data);e.Effects=DragDropEffects.None;e.Handled=true;
        if(payload==null||closing)return;
        int target=tabs.FindIndex(t=>IsDropOnHeader(t,e));if(target<0)target=tabs.Count;
        _=AddTab(payload.Url,payload.Pinned,true,target);e.Effects=DragDropEffects.Move;
        Activate();
    }
    static bool IsDropOnHeader(Tab t,DragEventArgs e){var pt=e.GetPosition(t.Header);return pt.X>=0&&pt.Y>=0&&pt.X<=t.Header.ActualWidth&&pt.Y<=t.Header.ActualHeight;}
    void FinishMovedTab(Tab t)
    {
        if(t.Closed||closing)return;
        if(tabs.Count==1){skipSessionSave=true;Close();}else CloseTab(t);
    }
    void DragOrDetach(Tab t,int index)
    {
        bool escaped=false,released=false;localTabDrop=false;
        QueryContinueDragEventHandler handler=(_,e)=>{if(e.EscapePressed)escaped=true;else if((e.KeyStates&DragDropKeyStates.LeftMouseButton)==0)released=true;};
        t.Header.QueryContinueDrag+=handler;
        DragDropEffects result;
        try{var data=new DataObject(tabDragFormat,index.ToString());if(!privateMode)data.SetData(SharedTabFormat,JsonSerializer.Serialize(new TransferTab(t.IsHome?null:t.PendingUrl,t.Pinned)));result=DragDrop.DoDragDrop(t.Header,data,DragDropEffects.Move);}
        finally{t.Header.QueryContinueDrag-=handler;}
        if(result==DragDropEffects.Move&&!localTabDrop&&!privateMode&&!escaped&&!t.Closed&&!closing){if(t.IsHome||MessageBox.Show(this,"Karta sa otvorila v druhom okne. Zavrieť pôvodnú kartu? Neuložený obsah pôvodnej stránky sa nemusí zachovať.","WOLF Browser",MessageBoxButton.YesNo)==MessageBoxResult.Yes)FinishMovedTab(t);return;}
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
        if(OpenWindow(t.IsHome?null:t.PendingUrl))FinishMovedTab(t);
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
