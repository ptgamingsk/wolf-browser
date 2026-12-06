using Microsoft.Web.WebView2.Core;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace WolfBrowser;
internal sealed partial class Browser
{
    [DllImport("user32.dll")] static extern short GetKeyState(int key);
    static ModifierKeys NativeModifiers()
    {
        ModifierKeys m=ModifierKeys.None;
        if(GetKeyState(0x11)<0)m|=ModifierKeys.Control;
        if(GetKeyState(0x10)<0)m|=ModifierKeys.Shift;
        if(GetKeyState(0x12)<0)m|=ModifierKeys.Alt;
        if(GetKeyState(0x5B)<0||GetKeyState(0x5C)<0)m|=ModifierKeys.Windows;
        return m;
    }
    void OnWebAccelerator(Tab t,CoreWebView2AcceleratorKeyPressedEventArgs e)
    {
        if(e.Handled||closing||t!=active)return;
        if(e.KeyEventKind!=CoreWebView2KeyEventKind.KeyDown&&e.KeyEventKind!=CoreWebView2KeyEventKind.SystemKeyDown)return;
        var key=KeyInterop.KeyFromVirtualKey((int)e.VirtualKey);
        var action=Shortcut(key,NativeModifiers());
        if(action==null)return;
        e.Handled=true;
        if(e.PhysicalKeyStatus.WasKeyDown)return;
        Dispatcher.BeginInvoke(new Action(()=>{if(!closing)RunShortcut(action);}));
    }
    void OnKey(object sender,KeyEventArgs e)
    {
        if(e.Handled||closing)return;
        var action=Shortcut(e.Key==Key.System?e.SystemKey:e.Key,Keyboard.Modifiers);
        if(action==null)return;
        e.Handled=true;
        if(!e.IsRepeat)Dispatcher.BeginInvoke(new Action(()=>{if(!closing)RunShortcut(action);}));
    }
    void RunShortcut(Action action)
    {
        try{action();}catch(Exception ex){MessageBox.Show(this,"Skratku sa nepodarilo vykonať: "+ex.Message,"WOLF Browser");}
    }
    Action? Shortcut(Key key,ModifierKeys mods)
    {
        if(mods==ModifierKeys.Control)
        {
            if(key>=Key.D1&&key<=Key.D9){int n=(int)key-(int)Key.D1;return ()=>SelectNumber(n);}
            if(key>=Key.NumPad1&&key<=Key.NumPad9){int n=(int)key-(int)Key.NumPad1;return ()=>SelectNumber(n);}
            return key switch{
                Key.T=>()=>_=AddTab(),
                Key.N=>()=>OpenWindow(null),
                Key.W or Key.F4=>()=>{if(active!=null)CloseTab(active);},
                Key.Tab or Key.PageDown=>()=>CycleTab(1),
                Key.PageUp=>()=>CycleTab(-1),
                Key.L or Key.K or Key.E=>FocusAddress,
                Key.R=>ReloadPage,
                Key.F5=>HardReloadPage,
                Key.D=>Bookmark,
                Key.F=>ShowFind,
                Key.H when !privateMode=>()=>ShowPages(history,"História","history.json"),
                Key.J=>ShowDownloads,
                Key.OemPlus or Key.Add=>()=>ZoomPage(1),
                Key.OemMinus or Key.Subtract=>()=>ZoomPage(-1),
                Key.D0 or Key.NumPad0=>()=>ZoomPage(0),
                _=>null
            };
        }
        if(mods==(ModifierKeys.Control|ModifierKeys.Shift))
        {
            return key switch{
                Key.T=>ReopenTab,
                Key.N=>OpenPrivate,
                Key.W=>Close,
                Key.Tab=>()=>CycleTab(-1),
                Key.B when !privateMode=>ToggleBookmarkBar,
                Key.O when !privateMode=>()=>ShowPages(bookmarks,"Záložky","bookmarks.json"),
                Key.Delete when !privateMode=>ShowPrivacySettings,
                Key.R=>HardReloadPage,
                Key.OemPlus=>()=>ZoomPage(1),
                _=>null
            };
        }
        if(mods==ModifierKeys.Alt)return key switch{
            Key.Left=>GoBack,
            Key.Right=>GoForwardShortcut,
            Key.Home=>Home,
            Key.D=>FocusAddress,
            _=>null
        };
        if(mods==ModifierKeys.Shift&&key==Key.F5)return HardReloadPage;
        if(mods==ModifierKeys.None)return key switch{
            Key.F5=>ReloadPage,
            Key.F6=>FocusAddress,
            Key.F11=>ToggleFullScreen,
            Key.Escape when fullScreen=>ToggleFullScreen,
            _=>null
        };
        return null;
    }
    void SelectNumber(int n)
    {
        if(tabs.Count==0)return;
        if(n==8)Select(tabs[^1]);else if(n<tabs.Count)Select(tabs[n]);
    }
    void CycleTab(int step)
    {
        if(active!=null&&tabs.Count>1){int i=(tabs.IndexOf(active)+step+tabs.Count)%tabs.Count;Select(tabs[i]);}
    }
    void FocusAddress(){if(fullScreen)ToggleFullScreen();address.Focus();address.SelectAll();}
    void ReloadPage(){if(active?.IsHome==false)Core?.Reload();}
    void HardReloadPage(){if(active?.IsHome==false&&Core is{} c)_=c.CallDevToolsProtocolMethodAsync("Page.reload","{\"ignoreCache\":true}");}
    void GoForwardShortcut(){if(active!=null&&Core?.CanGoForward==true){SetHome(active,false);Core.GoForward();}}
    void ZoomPage(int direction)
    {
        if(active?.IsHome!=false||!active.Initialized)return;
        double[] levels={0.25,0.33,0.5,0.67,0.75,0.8,0.9,1,1.1,1.25,1.5,1.75,2,2.5,3,4,5};
        double z=active.Web.ZoomFactor;
        active.Web.ZoomFactor=direction==0?1:direction>0?levels.FirstOrDefault(x=>x>z+0.001,5):levels.LastOrDefault(x=>x<z-0.001,0.25);
    }
    void ToggleBookmarkBar(){preferences=preferences with{BookmarksBar=!preferences.BookmarksBar};Save("settings.json",preferences);if(!fullScreen)RefreshBookmarksBar();}
    bool fullScreen;
    WindowState previousWindowState;
    void ToggleFullScreen()
    {
        if(Content is not Grid root)return;
        if(!fullScreen){
            previousWindowState=WindowState;fullScreen=true;
            foreach(UIElement el in root.Children)if(Grid.GetRow(el)<3)el.Visibility=Visibility.Collapsed;
            root.Margin=new Thickness(0);WindowState=WindowState.Maximized;root.Margin=new Thickness(0);
        }else{
            fullScreen=false;foreach(UIElement el in root.Children)if(Grid.GetRow(el)<3)el.Visibility=Visibility.Visible;
            WindowState=previousWindowState;root.Margin=WindowState==WindowState.Maximized?new Thickness(7):new Thickness(0);RefreshBookmarksBar();
        }
    }
    void ShowShortcuts()
    {
        var d=Dialog("Klávesové skratky | WOLF Browser",690,660);
        var s=new StackPanel{Margin=new Thickness(22)};d.Content=new ScrollViewer{Content=s,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        var heading=Detail("Klávesové skratky",24);heading.Foreground=Green;s.Children.Add(heading);
        s.Children.Add(Detail("Najpoužívanejšie skratky v štýle Google Chrome. Niektoré weby a rozloženia klávesnice môžu vyžadovať odlišné ovládanie.",13));
        foreach(var group in new[]{
            ("Karty a okná",new[]{("Ctrl+T","Nová karta"),("Ctrl+W / Ctrl+F4","Zavrieť kartu"),("Ctrl+Shift+T","Obnoviť zatvorenú kartu"),("Ctrl+Tab / Ctrl+Shift+Tab","Nasledujúca / predchádzajúca karta"),("Ctrl+1 až 8 / Ctrl+9","Vybrať kartu / posledná karta"),("Ctrl+PgUp / PgDn","Predchádzajúca / nasledujúca karta"),("Ctrl+N","Nové okno"),("Ctrl+Shift+N","Súkromné okno"),("Ctrl+Shift+W","Zavrieť okno")}),
            ("Navigácia",new[]{("Ctrl+L / Alt+D / F6","Adresný riadok"),("Alt+← / Alt+→","Späť / vpred"),("Alt+Home","Domov"),("F5 / Ctrl+R","Obnoviť stránku"),("Ctrl+Shift+R / Shift+F5","Obnoviť bez cache"),("Ctrl+F","Nájsť text")}),
            ("Nástroje",new[]{("Ctrl+D","Pridať záložku"),("Ctrl+Shift+B","Zobraziť / skryť lištu záložiek"),("Ctrl+Shift+O","Správca záložiek"),("Ctrl+H","História"),("Ctrl+J","Sťahovania"),("Ctrl+Shift+Del","Súkromie a výkon"),("Ctrl++ / Ctrl+- / Ctrl+0","Priblíženie / oddialenie / 100 %"),("F11 / Esc","Režim celej obrazovky / ukončenie")})
        }){
            var label=Detail(group.Item1,16);label.Foreground=Green;label.Margin=new Thickness(0,16,0,5);s.Children.Add(label);
            foreach(var pair in group.Item2){
                var row=new Grid{Margin=new Thickness(0,2,0,2)};row.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(250)});row.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
                var key=new TextBlock{Text=pair.Item1,Foreground=Green,FontFamily=new FontFamily("Consolas"),FontSize=12,Padding=new Thickness(6)};row.Children.Add(key);
                var value=new TextBlock{Text=pair.Item2,Foreground=White,TextWrapping=TextWrapping.Wrap,Padding=new Thickness(6)};Grid.SetColumn(value,1);row.Children.Add(value);s.Children.Add(row);
            }
        }
        d.ShowDialog();
    }
}
