using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Shell;

namespace WolfBrowser;
internal sealed partial class Browser
{
    bool fullScreen,manualFullScreen;
    Tab? videoFullScreenTab;
    WindowState previousWindowState;
    Rect previousBounds;
    WindowStyle previousWindowStyle;
    ResizeMode previousResizeMode;
    WindowChrome? previousChrome;
    Thickness previousContentMargin;
    GridLength[]? previousRows;
    [StructLayout(LayoutKind.Sequential)] struct MonitorRect{public int Left,Top,Right,Bottom;}
    [StructLayout(LayoutKind.Sequential)] struct MonitorData{public int Size;public MonitorRect Monitor,Work;public int Flags;}
    [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr hwnd,uint flags);
    [DllImport("user32.dll",CharSet=CharSet.Auto)] static extern bool GetMonitorInfo(IntPtr monitor,ref MonitorData data);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hwnd,IntPtr after,int x,int y,int cx,int cy,uint flags);
    void ToggleFullScreen()
    {
        if(videoFullScreenTab!=null){manualFullScreen=false;ExitVideoFullScreen();return;}
        manualFullScreen=!manualFullScreen;ApplyFullScreen(manualFullScreen);
    }
    void SetVideoFullScreen(Tab t,bool enabled)
    {
        if(enabled){videoFullScreenTab=t;ApplyFullScreen(true);}
        else if(videoFullScreenTab==t){videoFullScreenTab=null;ApplyFullScreen(manualFullScreen);}
    }
    void ExitVideoFullScreen()
    {
        var t=videoFullScreenTab;videoFullScreenTab=null;
        if(t!=null&&!t.Closed&&t.Initialized)try{_=t.Web.CoreWebView2.ExecuteScriptAsync("if(document.fullscreenElement){document.exitFullscreen().catch(()=>{});}");}catch{}
        ApplyFullScreen(manualFullScreen);
    }
    void ApplyFullScreen(bool enabled)
    {
        if(fullScreen==enabled||Content is not Grid root)return;
        if(enabled){
            var hwnd=new WindowInteropHelper(this).Handle;
            var monitor=MonitorFromWindow(hwnd,2);
            var data=new MonitorData{Size=Marshal.SizeOf<MonitorData>()};
            if(!GetMonitorInfo(monitor,ref data))return;
            previousWindowState=WindowState;previousBounds=WindowState==WindowState.Normal?new Rect(Left,Top,ActualWidth,ActualHeight):RestoreBounds;
            previousWindowStyle=WindowStyle;previousResizeMode=ResizeMode;previousChrome=WindowChrome.GetWindowChrome(this);previousContentMargin=content.Margin;
            previousRows=root.RowDefinitions.Select(x=>x.Height).ToArray();
            fullScreen=true;WindowState=WindowState.Normal;WindowChrome.SetWindowChrome(this,null);WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;
            for(int i=0;i<3;i++)root.RowDefinitions[i].Height=new GridLength(0);
            foreach(UIElement el in root.Children)if(Grid.GetRow(el)<3)el.Visibility=Visibility.Collapsed;
            root.Margin=new Thickness(0);content.Margin=new Thickness(0);
            var r=data.Monitor;SetWindowPos(hwnd,IntPtr.Zero,r.Left,r.Top,r.Right-r.Left,r.Bottom-r.Top,0x0040);
        }else{
            fullScreen=false;WindowState=WindowState.Normal;WindowStyle=previousWindowStyle;ResizeMode=previousResizeMode;WindowChrome.SetWindowChrome(this,previousChrome);
            if(!previousBounds.IsEmpty&&previousBounds.Width>0&&previousBounds.Height>0){Left=previousBounds.Left;Top=previousBounds.Top;Width=previousBounds.Width;Height=previousBounds.Height;}
            if(previousRows!=null)for(int i=0;i<previousRows.Length;i++)root.RowDefinitions[i].Height=previousRows[i];
            foreach(UIElement el in root.Children)if(Grid.GetRow(el)<3)el.Visibility=Visibility.Visible;
            content.Margin=previousContentMargin;WindowState=previousWindowState;root.Margin=WindowState==WindowState.Maximized?new Thickness(7):new Thickness(0);RefreshBookmarksBar();
        }
    }
}
