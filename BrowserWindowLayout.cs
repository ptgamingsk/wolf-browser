using System.Windows;
namespace WolfBrowser;
internal sealed partial class Browser
{
    sealed record SavedWindowLayout(double Left,double Top,double Width,double Height,bool Maximized);
    void RestoreWindowLayout()
    {
        var state=Read<SavedWindowLayout>("window-layout.json",new(double.NaN,double.NaN,1280,800,false));
        if(!double.IsFinite(state.Width)||!double.IsFinite(state.Height))return;
        double maxW=Math.Max(MinWidth,SystemParameters.VirtualScreenWidth),maxH=Math.Max(MinHeight,SystemParameters.VirtualScreenHeight);
        Width=Math.Clamp(state.Width,MinWidth,maxW);Height=Math.Clamp(state.Height,MinHeight,maxH);
        if(double.IsFinite(state.Left)&&double.IsFinite(state.Top)){
            var desktop=new Rect(SystemParameters.VirtualScreenLeft,SystemParameters.VirtualScreenTop,SystemParameters.VirtualScreenWidth,SystemParameters.VirtualScreenHeight);
            var visible=Rect.Intersect(desktop,new Rect(state.Left,state.Top,Width,Height));
            if(!visible.IsEmpty&&visible.Width>=Math.Min(120,Width)&&visible.Height>=Math.Min(80,Height)){
                WindowStartupLocation=WindowStartupLocation.Manual;Left=state.Left;Top=state.Top;
            }
        }
        if(state.Maximized)WindowState=WindowState.Maximized;
        // A monitor may have been disconnected or moved. Verify the actual HWND against a monitor after creation.
        SourceInitialized+=(_,_)=>{
            if(WindowStartupLocation!=WindowStartupLocation.Manual||WindowState==WindowState.Maximized)return;
            var hwnd=new System.Windows.Interop.WindowInteropHelper(this).Handle;
            if(MonitorFromWindow(hwnd,0)!=IntPtr.Zero)return;
            var area=SystemParameters.WorkArea;Width=Math.Min(Width,Math.Max(MinWidth,area.Width));Height=Math.Min(Height,Math.Max(MinHeight,area.Height));
            Left=area.Left+Math.Max(0,(area.Width-Width)/2);Top=area.Top+Math.Max(0,(area.Height-Height)/2);
        };
    }
    void SaveWindowLayout()
    {
        if(privateMode)return;
        var state=fullScreen?previousWindowState:WindowState;
        var r=fullScreen?previousBounds:state==WindowState.Normal?new Rect(Left,Top,ActualWidth,ActualHeight):RestoreBounds;
        if(r.IsEmpty||!double.IsFinite(r.Left)||!double.IsFinite(r.Top)||!double.IsFinite(r.Width)||!double.IsFinite(r.Height)||r.Width<MinWidth||r.Height<MinHeight)return;
        Save("window-layout.json",new SavedWindowLayout(r.Left,r.Top,r.Width,r.Height,state==WindowState.Maximized));
    }
}
