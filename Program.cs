using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shell;
using System.Windows.Markup;

namespace WolfBrowser;

internal static class Program
{
    [STAThread] static void Main(string[] args)
    {
        string? profile=null;
        int i=Array.IndexOf(args,"--profile");
        if(i>=0&&i+1<args.Length&&Guid.TryParseExact(args[i+1],"N",out var id))profile=id.ToString("N");
        string? url=args.FirstOrDefault(x=>Uri.TryCreate(x,UriKind.Absolute,out var u)&&(u.Scheme=="http"||u.Scheme=="https"));
        new Application().Run(new Browser(url,profile,args.Contains("--private"),args.Contains("--new-window")));
    }
}
internal sealed record SavedPage(string Title, string Url, DateTimeOffset Time);
internal sealed record Preferences(bool BlockAds = false, bool SavePasswords = true, bool Autofill = true, bool RestoreTabs = true, bool BookmarksBar = true, bool MemorySaver = false, bool StrictTracking = false, bool RecordHistory = true, string HomeSearch = "Google", string? HomeShortcuts = null);
internal sealed partial class Browser : Window
{
    static Brush B(string hex) => (Brush)new BrushConverter().ConvertFromString(hex)!;
    static readonly Brush Ink = B("#101214"), Bar = B("#181B1E"), Surface = B("#23272B"), Hover = B("#30363B"), Green = B("#53FC18"), White = B("#E7EBED"), Muted = B("#9CA5AA");
    static readonly string BaseFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PTGamingSK", "WOLF Browser");
    readonly string folder;
    readonly string? profileId;
    readonly bool privateMode;
    readonly string profileLabel;
    readonly StackPanel strip = new() { Orientation = Orientation.Horizontal };
    readonly Grid content = new();
    readonly TextBox address = new();
    readonly TextBlock site = new(), status = new();
    readonly Button back, forward, reload, maxButton, menuButton, shieldButton;
    readonly List<Tab> tabs = new();
    readonly List<SavedPage> bookmarks, history;
    Preferences preferences;
    Tab? active;
    Task<CoreWebView2Environment>? environment;
    bool started, closing;
    sealed class Tab
    {
        public WebView2 Web = new();
        public Border Header = new();
        public TextBlock Title = new();
        public bool Closed, Initialized, Pinned, IsHome=true;
        public string? PendingUrl;
        public DateTime LastSelected=DateTime.UtcNow;
        public Grid HomePanel = new();
        public Image Favicon = new();
        public Viewbox DefaultIcon = new();
        public Button CloseButton = new();
    }
    static readonly string[] AdHosts = { "doubleclick.net", "googlesyndication.com", "googleadservices.com", "adnxs.com", "adsrvr.org", "rubiconproject.com", "pubmatic.com", "openx.net", "criteo.com", "criteo.net", "advertising.com", "smartadserver.com" };
    public Browser(string? initialUrl=null,string? selectedProfile=null,bool isPrivate=false,bool newWindow=false)
    {
        privateMode=isPrivate;profileId=privateMode?null:selectedProfile;
        folder=privateMode?Path.Combine(Path.GetTempPath(),"PTGamingSK-WOLF-Private-"+Guid.NewGuid().ToString("N")):profileId==null?BaseFolder:Path.Combine(BaseFolder,"Profiles",profileId);
        Directory.CreateDirectory(folder);
        profileLabel=privateMode?"Súkromné okno":profileId==null?"Hlavný profil":Read("profile.json",new LocalProfile(profileId,"Nový profil")).Name;
        Title = "WOLF Browser 1.8.2 | PTGamingSK"; Width=1280; Height=800; MinWidth=760; MinHeight=480;
        WindowStartupLocation=WindowStartupLocation.CenterScreen; // Native window style retains DWM animations while WindowChrome keeps the custom title bar.
        WindowStyle=WindowStyle.SingleBorderWindow; ResizeMode=ResizeMode.CanResize; AllowsTransparency=false;
        Background=Ink; Foreground=White; FontFamily=new FontFamily("Segoe UI"); FontSize=13;
        WindowChrome.SetWindowChrome(this,new WindowChrome { CaptionHeight=0, ResizeBorderThickness=new Thickness(6), GlassFrameThickness=new Thickness(0), CornerRadius=new CornerRadius(0), UseAeroCaptionButtons=false });
        Directory.CreateDirectory(folder);
        bookmarks=Read("bookmarks.json",new List<SavedPage>()); history=Read("history.json",new List<SavedPage>()); preferences=privateMode?new Preferences(SavePasswords:false,Autofill:false,RestoreTabs:false,BookmarksBar:false,RecordHistory:false):Read("settings.json",new Preferences());
        var root=new Grid { Background=Ink };
        root.RowDefinitions.Add(new RowDefinition { Height=new GridLength(46) });
        root.RowDefinitions.Add(new RowDefinition { Height=new GridLength(53) });
        root.RowDefinitions.Add(new RowDefinition { Height=GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height=new GridLength(1,GridUnitType.Star) });
        Content=root;
        var top=new Grid { Background=Bar, Margin=new Thickness(6,5,6,0) };
        top.ColumnDefinitions.Add(new ColumnDefinition { Width=GridLength.Auto });
        top.ColumnDefinitions.Add(new ColumnDefinition { Width=new GridLength(1,GridUnitType.Star) });
                top.ColumnDefinitions.Add(new ColumnDefinition { Width=new GridLength(138) });
        var brand=new StackPanel { Orientation=Orientation.Horizontal, VerticalAlignment=VerticalAlignment.Center, Margin=new Thickness(12,0,14,0), Background=Brushes.Transparent }; brand.Children.Add(WolfMark(26)); brand.Children.Add(new TextBlock { Text=privateMode?"WOLF • SÚKROMNÉ":"WOLF", Foreground=Green, FontSize=15, FontWeight=FontWeights.Bold, VerticalAlignment=VerticalAlignment.Center, Margin=new Thickness(7,0,0,0) });
        brand.MouseLeftButtonDown+=Drag; top.Children.Add(brand);
        var tabLine=new StackPanel{Orientation=Orientation.Horizontal,Background=Brushes.Transparent};tabLine.Children.Add(strip);
        var plus=Btn("+","Nová karta (Ctrl+T)",()=>_ = AddTab());plus.FontSize=20;plus.Margin=new Thickness(3,0,8,0);tabLine.Children.Add(plus);
        var scroller=new ScrollViewer { Content=tabLine,Background=Brushes.Transparent, HorizontalScrollBarVisibility=ScrollBarVisibility.Hidden, VerticalScrollBarVisibility=ScrollBarVisibility.Disabled, VerticalAlignment=VerticalAlignment.Bottom, Height=37 };
        scroller.PreviewMouseWheel+=(_,e)=>{scroller.ScrollToHorizontalOffset(scroller.HorizontalOffset-e.Delta);e.Handled=true;};
        scroller.PreviewMouseLeftButtonDown+=(s,e)=>{if(IsOnElement(plus,e)||tabs.Any(t=>IsOnElement(t.Header,e)))return;Drag(s,e);e.Handled=true;};
        top.MouseLeftButtonDown+=(s,e)=>{if(e.OriginalSource==top){Drag(s,e);e.Handled=true;}};
        Grid.SetColumn(scroller,1); top.Children.Add(scroller);
        var windowButtons=new StackPanel { Orientation=Orientation.Horizontal, HorizontalAlignment=HorizontalAlignment.Right };
        windowButtons.Children.Add(Btn("−","Minimalizovať",()=>SystemCommands.MinimizeWindow(this),44));
        maxButton=Btn("□","Maximalizovať / obnoviť",ToggleMax,44);windowButtons.Children.Add(maxButton);
        var close=Btn("×","Zavrieť prehliadač",()=>Close(),44);close.MouseEnter+=(_,_)=>close.Background=B("#B52A35");close.MouseLeave+=(_,_)=>close.Background=Brushes.Transparent;windowButtons.Children.Add(close);
        Grid.SetColumn(windowButtons,2);top.Children.Add(windowButtons);root.Children.Add(top);
        StateChanged+=(_,_)=>{maxButton.Content=WindowState==WindowState.Maximized?"❐":"□";root.Margin=WindowState==WindowState.Maximized?new Thickness(7):new Thickness(0);};
        var nav=new Grid { Background=Surface, Margin=new Thickness(6,0,6,0) };
        nav.ColumnDefinitions.Add(new ColumnDefinition { Width=GridLength.Auto });
        nav.ColumnDefinitions.Add(new ColumnDefinition { Width=new GridLength(1,GridUnitType.Star) });
        nav.ColumnDefinitions.Add(new ColumnDefinition { Width=GridLength.Auto });
        var left=new StackPanel { Orientation=Orientation.Horizontal, Margin=new Thickness(8,0,6,0), VerticalAlignment=VerticalAlignment.Center };
        back=Btn("←","Späť",GoBack);
        forward=Btn("→","Vpred",()=>{if(Core?.CanGoForward==true){if(active!=null)SetHome(active,false);Core.GoForward();}});
        reload=Btn("⟳","Obnoviť (F5)",()=>Core?.Reload());
        left.Children.Add(back);left.Children.Add(forward);left.Children.Add(reload);left.Children.Add(Btn("⌂","Domov",Home));nav.Children.Add(left);
        var addressShell=new Border { Background=Ink, CornerRadius=new CornerRadius(19), BorderBrush=B("#343B40"), BorderThickness=new Thickness(1), Height=38, Padding=new Thickness(8,0,6,0), VerticalAlignment=VerticalAlignment.Center };
        var addrGrid=new Grid();addrGrid.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});addrGrid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});addrGrid.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
        site.Text="⌕";site.Foreground=Muted;site.FontSize=17;site.VerticalAlignment=VerticalAlignment.Center;site.Margin=new Thickness(8,0,10,0);addrGrid.Children.Add(site);
        address.Background=Brushes.Transparent;address.Foreground=White;address.CaretBrush=White;address.BorderThickness=new Thickness(0);address.FontSize=14;address.Padding=new Thickness(0);address.VerticalContentAlignment=VerticalAlignment.Center;
        address.ToolTip="Vyhľadaj alebo zadaj webovú adresu";address.KeyDown+=(_,e)=>{if(e.Key==Key.Enter){Go();e.Handled=true;}};
        address.GotKeyboardFocus+=(_,_)=>addressShell.BorderBrush=Green;address.LostKeyboardFocus+=(_,_)=>addressShell.BorderBrush=B("#343B40");
        Grid.SetColumn(address,1);addrGrid.Children.Add(address);var star=Btn("☆","Pridať záložku (Ctrl+D)",Bookmark,32);Grid.SetColumn(star,2);addrGrid.Children.Add(star);
        addressShell.Child=addrGrid;Grid.SetColumn(addressShell,1);nav.Children.Add(addressShell);
        var right=new StackPanel { Orientation=Orientation.Horizontal, Margin=new Thickness(6,0,8,0), VerticalAlignment=VerticalAlignment.Center };
        shieldButton=Btn("◇","Základné blokovanie reklám",ToggleAds);right.Children.Add(shieldButton);
        right.Children.Add(Btn("↓","Stiahnuté súbory",ShowDownloads));if(!privateMode)right.Children.Add(Btn("●","Profily: "+profileLabel,ShowProfiles));
        menuButton=Btn("⋮","Menu",ShowMenu);right.Children.Add(menuButton);Grid.SetColumn(right,2);nav.Children.Add(right);
        Grid.SetRow(nav,1);root.Children.Add(nav);
        content.Background=Ink;content.Margin=new Thickness(6,0,6,6);Grid.SetRow(bookmarkBar,2);root.Children.Add(bookmarkBar);RefreshBookmarksBar();Grid.SetRow(content,3);root.Children.Add(content);
        status.Foreground=Muted;status.TextWrapping=TextWrapping.Wrap;status.Margin=new Thickness(20);content.Children.Add(status);
        Loaded+=async (_,_)=>{if(!started){started=true;if(!privateMode)StartUpdateCheck();StartMemorySaver();if(newWindow)await AddTab(initialUrl);else await RestoreSession(initialUrl);}};
        PreviewKeyDown+=OnKey;
        Closing+=(_,_)=>{if(!privateMode)SaveSession();closing=true;StopUpdateCheck();memoryTimer.Stop();foreach(var t in tabs.ToArray()){t.Closed=true;if(t.Initialized)t.Web.Dispose();}};
        UpdateShield();RefreshNav();
    }
    CoreWebView2? Core=>active?.Web.CoreWebView2;
    Button Btn(string label,string tooltip,Action action,double width=36)
    {
        var b=new Button { Content=label, ToolTip=tooltip, Width=width, Height=32, Margin=new Thickness(1), Padding=new Thickness(0), Foreground=White, Background=Brushes.Transparent, BorderThickness=new Thickness(0), FontSize=17, Cursor=Cursors.Hand, Focusable=false };
        var frame=new FrameworkElementFactory(typeof(Border));frame.SetValue(Border.CornerRadiusProperty,new CornerRadius(7));frame.SetBinding(Border.BackgroundProperty,new System.Windows.Data.Binding("Background"){RelativeSource=new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent)});
        var presenter=new FrameworkElementFactory(typeof(ContentPresenter));presenter.SetValue(FrameworkElement.HorizontalAlignmentProperty,HorizontalAlignment.Center);presenter.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);frame.AppendChild(presenter);
        b.Template=new ControlTemplate(typeof(Button)){VisualTree=frame};b.MouseEnter+=(_,_)=>b.Background=Hover;b.MouseLeave+=(_,_)=>b.Background=Brushes.Transparent;b.Click+=(_,_)=>action();return b;
    }
    static Viewbox WolfMark(double size)
    {
        var canvas=new Canvas{Width=200,Height=170};
        void Shape(string path,Brush fill,Brush? stroke=null){canvas.Children.Add(new System.Windows.Shapes.Path{Data=Geometry.Parse(path),Fill=fill,Stroke=stroke,StrokeThickness=stroke==null?0:4});}
        Shape("M100 32 L25 8 39 76 20 64 44 123 100 165 156 123 180 64 161 76 175 8 Z",B("#27342F"),Green);
        Shape("M40 75 L90 97 70 109 Z M160 75 L110 97 130 109 Z",Green);
        Shape("M100 55 L78 129 100 152 122 129 Z",B("#45534D"));
        Shape("M86 126 L114 126 100 140 Z",Ink);
        return new Viewbox{Width=size,Height=size,Child=canvas,VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center};
    }
    void ToggleMax(){if(WindowState==WindowState.Maximized)SystemCommands.RestoreWindow(this);else SystemCommands.MaximizeWindow(this);}
    void Drag(object sender,MouseButtonEventArgs e){if(e.ClickCount==2){ToggleMax();return;}if(e.LeftButton==MouseButtonState.Pressed)DragNativeWindow(e);}
    async Task AddTab(string? url=null,bool pinned=false,bool foreground=true)
    {
        if(closing)return;
        var t=new Tab{Pinned=pinned,PendingUrl=Allowed(url)?url:null};
        t.Web.DefaultBackgroundColor=System.Drawing.Color.FromArgb(16,18,20);
        t.Header=new Border { Width=190,Height=36,CornerRadius=new CornerRadius(9,9,0,0),Margin=new Thickness(1,0,2,0),Padding=new Thickness(9,0,3,0),Cursor=Cursors.Hand };
        var row=new Grid();row.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(22)});row.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});row.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
        t.DefaultIcon=WolfMark(16);row.Children.Add(t.DefaultIcon);t.Favicon.Width=16;t.Favicon.Height=16;t.Favicon.VerticalAlignment=VerticalAlignment.Center;t.Favicon.Visibility=Visibility.Collapsed;row.Children.Add(t.Favicon);
        t.Title=new TextBlock{Text="Nová karta",TextTrimming=TextTrimming.CharacterEllipsis,VerticalAlignment=VerticalAlignment.Center,Foreground=White,FontSize=12};
        Grid.SetColumn(t.Title,1);row.Children.Add(t.Title);
        var x=Btn("×","Zavrieť kartu",()=>CloseTab(t),26);x.FontSize=15;t.CloseButton=x;Grid.SetColumn(x,2);row.Children.Add(x);
        t.Header.Child=row;ConfigureTab(t);
        int insert=pinned?tabs.TakeWhile(x=>x.Pinned).Count():tabs.Count;tabs.Insert(insert,t);strip.Children.Insert(insert,t.Header);content.Children.Add(t.Web);t.HomePanel=BuildHome(t);content.Children.Add(t.HomePanel);ApplyPinned(t);SetHome(t,true);if(foreground||active==null){Select(t);t.Header.BringIntoView();}else RefreshTabVisibility();
        try
        {
            environment??=CoreWebView2Environment.CreateAsync(userDataFolder:Path.Combine(folder,"WebView2"),options:new CoreWebView2EnvironmentOptions{AreBrowserExtensionsEnabled=!privateMode});
            var env=await environment;if(t.Closed||closing){t.Web.Dispose();return;}
            if(privateMode){var options=env.CreateCoreWebView2ControllerOptions();options.IsInPrivateModeEnabled=true;await t.Web.EnsureCoreWebView2Async(env,options);}else await t.Web.EnsureCoreWebView2Async(env);t.Initialized=true;
            if(t.Closed||closing){t.Web.Dispose();return;}
            var core=t.Web.CoreWebView2;
            core.Profile.IsPasswordAutosaveEnabled=!privateMode&&preferences.SavePasswords;core.Profile.IsGeneralAutofillEnabled=!privateMode&&preferences.Autofill;
            ApplyPrivacy(core);core.DownloadStarting+=(_,e)=>TrackDownload(e.DownloadOperation);
            core.Settings.IsWebMessageEnabled=false;core.Settings.AreHostObjectsAllowed=false;
            core.NavigationStarting+=(_,e)=>{if(!Allowed(e.Uri)&&e.Uri!="about:blank"){e.Cancel=true;if(active==t)Title="WOLF Browser | Nepodporovaná adresa";return;}if(Allowed(e.Uri)){t.PendingUrl=e.Uri;SetHome(t,false);}};
            core.NewWindowRequested+=(_,e)=>{e.Handled=true;var dest=e.Uri;if(Allowed(dest))Dispatcher.BeginInvoke(new Action(()=>_ = AddTab(dest,foreground:false)));};
            core.FaviconChanged+=async (_,_)=>await RefreshFavicon(t);
            core.DocumentTitleChanged+=(_,_)=>{if(!t.Closed&&!t.IsHome){t.Title.Text=string.IsNullOrWhiteSpace(core.DocumentTitle)?"Nová karta":core.DocumentTitle;t.Header.ToolTip=t.Title.Text;if(active==t)Title=t.Title.Text+" | "+profileLabel+" | WOLF Browser";}};
            core.SourceChanged+=(_,_)=>{if(Allowed(core.Source))t.PendingUrl=core.Source;if(active==t)RefreshNav();};core.HistoryChanged+=(_,_)=>{if(active==t)RefreshNav();};
            core.NavigationCompleted+=(_,e)=>{if(t.Closed)return;if(active==t){RefreshNav();if(!e.IsSuccess)Title="WOLF Browser | "+e.WebErrorStatus;}if(!privateMode&&preferences.RecordHistory&&e.IsSuccess&&Allowed(core.Source)){history.Insert(0,new SavedPage(core.DocumentTitle,core.Source,DateTimeOffset.Now));if(history.Count>2000)history.RemoveRange(2000,history.Count-2000);Save("history.json",history);}};
            core.AddWebResourceRequestedFilter("*",CoreWebView2WebResourceContext.All);
            core.WebResourceRequested+=(_,e)=>{if(!preferences.BlockAds || e.ResourceContext==CoreWebView2WebResourceContext.Document)return;if(Uri.TryCreate(e.Request.Uri,UriKind.Absolute,out var u)&&AdHosts.Any(h=>u.Host.Equals(h,StringComparison.OrdinalIgnoreCase)||u.Host.EndsWith("."+h,StringComparison.OrdinalIgnoreCase)))e.Response=env.CreateWebResourceResponse(new MemoryStream(),403,"Blocked","Content-Type: text/plain");};
            if(Allowed(t.PendingUrl))NavigateTab(t,t.PendingUrl!);else SetHome(t,true);if(active==t)RefreshNav();
        }
        catch(Exception ex){if(!t.Closed&&!closing){if(active==t){t.Web.Visibility=Visibility.Collapsed;status.Visibility=Visibility.Visible;status.Text="WebView2 sa nepodarilo spustiť. Skontroluj WebView2 Runtime.\n"+ex.Message;}MessageBox.Show(this,ex.Message,"WOLF Browser",MessageBoxButton.OK,MessageBoxImage.Error);}else if(!t.Initialized)t.Web.Dispose();}
    }
    void Select(Tab t)
    {
        if(t.Closed)return;active=t;t.LastSelected=DateTime.UtcNow;try{if(t.Initialized)t.Web.CoreWebView2.Resume();}catch{}
        RefreshTabVisibility();
        status.Visibility=Visibility.Collapsed;Title=t.Title.Text+" | WOLF Browser";RefreshNav();
    }
    void CloseTab(Tab t)
    {
        if(t.Closed)return;int i=tabs.IndexOf(t);RememberClosed(t);t.Closed=true;strip.Children.Remove(t.Header);content.Children.Remove(t.Web);content.Children.Remove(t.HomePanel);tabs.Remove(t);if(t.Initialized)t.Web.Dispose();
        if(active!=t)return;active=null;if(tabs.Count==0)_=AddTab();else Select(tabs[Math.Min(i,tabs.Count-1)]);
    }
    static bool Allowed(string? s)=>Uri.TryCreate(s,UriKind.Absolute,out var u)&&(u.Scheme=="https"||u.Scheme=="http")&&!string.IsNullOrEmpty(u.Host);
    void Go(){if(active==null)return;string input=address.Text.Trim();if(input.Length==0){Home();return;}string dest=Allowed(input)?input:!input.Any(char.IsWhiteSpace)&&(input.Contains('.')||input.StartsWith("localhost",StringComparison.OrdinalIgnoreCase))&&Allowed("https://"+input)?"https://"+input:SearchUrl(input);try{NavigateTab(active,dest);active.Web.Focus();}catch(Exception ex){MessageBox.Show(this,ex.Message,"Adresa");}}
    void Home(){if(active!=null){active.PendingUrl=null;SetHome(active,true);}}
    void RefreshNav(){var c=Core;address.Text=active?.IsHome==false&&Allowed(active.PendingUrl)?active.PendingUrl!:"";site.Text=address.Text.StartsWith("https://",StringComparison.OrdinalIgnoreCase)?"HTTPS":address.Text.StartsWith("http://",StringComparison.OrdinalIgnoreCase)?"HTTP":"⌕";site.FontSize=site.Text.Length>1?10:17;site.ToolTip="Protokol adresy (nie potvrdenie bezpečnosti stránky)";back.IsEnabled=active?.IsHome==false;forward.IsEnabled=c?.CanGoForward==true;reload.IsEnabled=c!=null;}
    T Read<T>(string name,T fallback) where T:class {try{return JsonSerializer.Deserialize<T>(File.ReadAllText(Path.Combine(folder,name)))??fallback;}catch{return fallback;}}
    void Save<T>(string name,T data){if(privateMode)return;try{string f=Path.Combine(folder,name);File.WriteAllText(f+".tmp",JsonSerializer.Serialize(data));File.Move(f+".tmp",f,true);if(name=="bookmarks.json")RefreshBookmarksBar();}catch(Exception ex){MessageBox.Show(this,"Uloženie zlyhalo: "+ex.Message,"WOLF Browser");}}
    void Bookmark(){if(privateMode)return;var c=Core;if(active?.IsHome!=false||c==null||!Allowed(c.Source))return;if(bookmarks.Any(x=>x.Url==c.Source)){MessageBox.Show(this,"Táto stránka už je v záložkách.","Záložky");return;}bookmarks.Insert(0,new SavedPage(c.DocumentTitle,c.Source,DateTimeOffset.Now));Save("bookmarks.json",bookmarks);}
    void UpdateShield(){shieldButton.Foreground=preferences.BlockAds?Green:Muted;shieldButton.ToolTip=preferences.BlockAds?"Blokovanie vybraných reklamných domén: zapnuté":"Blokovanie vybraných reklamných domén: vypnuté";}
    void ToggleAds(){preferences=preferences with{BlockAds=!preferences.BlockAds};Save("settings.json",preferences);UpdateShield();Core?.Reload();}
    void ShowMenu()
    {
        var menu=DarkMenu(menuButton);
        void Item(string text,Action action){var m=DarkItem(text);m.Click+=(_,_)=>action();menu.Items.Add(m);}
        Item("Nová karta",()=>_=AddTab());Item("Nové okno",()=>OpenWindow(null));Item("Nové súkromné okno",OpenPrivate);Item("Nájsť na stránke (Ctrl+F)",ShowFind);Item("Stíšiť / zapnúť zvuk karty",()=>{if(active!=null)ToggleMute(active);});if(privateMode){Item("Stiahnuté súbory",ShowDownloads);Item("Zavrieť súkromné okno",Close);menu.IsOpen=true;return;}Item("Prispôsobiť domov",ShowHomeSettings);Item("Súkromie a výkon",ShowPrivacySettings);Item("Obnoviť zatvorenú kartu",ReopenTab);Item("Záložky",()=>ShowPages(bookmarks,"Záložky","bookmarks.json"));Item("História",()=>ShowPages(history,"História","history.json"));Item("Stiahnuté súbory",ShowDownloads);menu.Items.Add(new Separator());
        Item("WOLF Sync",ShowWolfSync);Item("WOLF Update",()=>_ = CheckForUpdates(true));Item("Používateľské profily",ShowProfiles);Item("Import z Google Chrome",ShowChromeImport);Item("Prenos hesiel z Chrome",ShowPasswordTransfer);Item("Heslá a automatické vypĺňanie",ShowPasswordSettings);Item("Rozšírenia",()=>_ = ShowExtensions());Item("Predvolený prehliadač",RegisterDefaultBrowser);Item("Nastavenia",ShowSettings);Item("O prehliadači",()=>MessageBox.Show(this,"WOLF Browser 1.8.2 – testovacia verzia\nPTGamingSK WOLF EDITION\nMicrosoft Edge WebView2 / WPF\nptgamingsk.github.io","O prehliadači"));
        menu.IsOpen=true;
    }
    Window Dialog(string title,double width,double height)=>new(){Title=title,Owner=this,Width=width,Height=height,WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=Ink,Foreground=White,FontFamily=FontFamily,ShowInTaskbar=false};
    void ShowSettings()
    {
        var d=Dialog("Nastavenia | WOLF Browser",570,480);var stack=new StackPanel{Margin=new Thickness(25)};d.Content=new ScrollViewer{Content=stack,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        stack.Children.Add(new TextBlock{Text="Súkromie a prehliadanie",FontSize=24,FontWeight=FontWeights.SemiBold,Foreground=Green,Margin=new Thickness(0,0,0,18)});
        var check=new CheckBox{Content="Blokovať vybrané reklamné domény",IsChecked=preferences.BlockAds,Foreground=White,FontSize=15,Margin=new Thickness(0,0,0,8)};
        check.Click+=(_,_)=>{if(check.IsChecked!=preferences.BlockAds)ToggleAds();};stack.Children.Add(check);var restore=new CheckBox{Content="Obnoviť otvorené karty po spustení",Foreground=White,IsChecked=preferences.RestoreTabs,Margin=new Thickness(0,0,0,8)};restore.Click+=(_,_)=>{preferences=preferences with{RestoreTabs=restore.IsChecked==true};Save("settings.json",preferences);if(!preferences.RestoreTabs)try{File.Delete(Path.Combine(folder,"session.json"));}catch{}};stack.Children.Add(restore);
        stack.Children.Add(new TextBlock{Text="Experimentálny filter. Neblokuje všetky reklamy (napr. videoreklamy). Ak stránka nefunguje, vypni ho.",Foreground=Muted,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,22)});
        var clear=Btn("Vymazať históriu","Vymaže vlastný zoznam histórie, nie cookies ani cache",()=>{if(MessageBox.Show(d,"Vymazať vlastný zoznam navštívených stránok? Cookies a cache zostanú.","História",MessageBoxButton.YesNo)==MessageBoxResult.Yes){history.Clear();Save("history.json",history);}},210);clear.FontSize=14;clear.HorizontalAlignment=HorizontalAlignment.Left;stack.Children.Add(clear);var import=Btn("Import z Google Chrome","Preniesť záložky a históriu",()=>{d.Close();ShowChromeImport();},230);import.FontSize=14;import.HorizontalAlignment=HorizontalAlignment.Left;stack.Children.Add(import);stack.Children.Add(ActionButton("Heslá a automatické vypĺňanie",()=>{d.Close();ShowPasswordSettings();}));stack.Children.Add(ActionButton("Rozšírenia",()=>{d.Close();_=ShowExtensions();}));d.ShowDialog();
    }
    void ShowPages(List<SavedPage> pages,string title,string file)
    {
        var d=Dialog(title,780,480);var root=new DockPanel{Margin=new Thickness(18)};d.Content=root;var bar=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,8,0,0)};DockPanel.SetDock(bar,Dock.Bottom);root.Children.Add(bar);
        var list=new ListBox{Background=Surface,Foreground=White,BorderThickness=new Thickness(0)};root.Children.Add(list);
        void Fill(){list.Items.Clear();foreach(var p in pages.ToArray())list.Items.Add(new ListBoxItem{Content=p.Title+"  |  "+p.Url,Tag=p,Foreground=White,Padding=new Thickness(8)});}
        void Open(){if(list.SelectedItem is ListBoxItem item&&item.Tag is SavedPage p){d.Close();_=AddTab(p.Url);}}
        var open=Btn("Otvoriť","Otvoriť stránku",Open,100);open.FontSize=14;bar.Children.Add(open);var remove=Btn("Odstrániť","Odstrániť vybraný záznam",()=>{if(list.SelectedItem is ListBoxItem item&&item.Tag is SavedPage p){pages.Remove(p);Save(file,pages);Fill();}},115);remove.FontSize=14;bar.Children.Add(remove);list.MouseDoubleClick+=(_,_)=>Open();Fill();d.ShowDialog();
    }
    void OnKey(object sender,KeyEventArgs e){if(Keyboard.Modifiers==(ModifierKeys.Control|ModifierKeys.Shift)&&e.Key==Key.N){OpenPrivate();e.Handled=true;return;}if(Keyboard.Modifiers==(ModifierKeys.Control|ModifierKeys.Shift)&&e.Key==Key.T){ReopenTab();e.Handled=true;return;}if(Keyboard.Modifiers==ModifierKeys.Control){switch(e.Key){case Key.N:OpenWindow(null);break;case Key.F:ShowFind();break;case Key.T:_=AddTab();break;case Key.Tab:if(active!=null&&tabs.Count>1)Select(tabs[(tabs.IndexOf(active)+1)%tabs.Count]);break;case Key.W:if(active!=null)CloseTab(active);break;case Key.L:address.Focus();address.SelectAll();break;case Key.D:Bookmark();break;default:return;}e.Handled=true;}else if(e.Key==Key.F5){Core?.Reload();e.Handled=true;}}
}
