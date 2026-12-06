using System.Runtime.InteropServices;
namespace WolfBrowser;
internal sealed partial class Browser
{
    [StructLayout(LayoutKind.Sequential)] struct PowerStatus{public byte ACLineStatus,BatteryFlag,BatteryLifePercent,SystemStatusFlag;public uint BatteryLifeTime,BatteryFullLifeTime;}
    [DllImport("kernel32.dll")] static extern bool GetSystemPowerStatus(out PowerStatus status);
    bool EnergySaverActive()=>preferences.EnergySaver&&GetSystemPowerStatus(out var power)&&power.ACLineStatus==0;
    void SetEnergySaver(bool value)
    {
        preferences=preferences with{EnergySaver=value};
        if(!value&&!preferences.MemorySaver)foreach(var t in tabs.Where(x=>x.Initialized&&!x.Closed))try{t.Web.CoreWebView2.Resume();}catch{}
    }
}
