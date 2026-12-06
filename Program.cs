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
        new Application().Run(new Browser(url,profile));
    }
}
internal sealed record SavedPage(string Title, string Url, DateTimeOffset Time);
internal sealed record Preferences(bool BlockAds = false, bool SavePasswords = true, bool Autofill = true);
internal sealed partial class Browser : Window
{
    static Brush B(string hex) => (Brush)new BrushConverter().ConvertFromString(hex)!;
    static readonly Brush Ink = B("#101214"), Bar = B("#181B1E"), Surface = B("#23272B"), Hover = B("#30363B"), Green = B("#53FC18"), White = B("#E7EBED"), Muted = B("#9CA5AA");
    static readonly string BaseFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PTGamingSK", "WOLF Browser");
    readonly string folder;
    readonly string? profileId;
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
        public bool Closed, Initialized;
    }
    static readonly string[] AdHosts = { "doubleclick.net", "googlesyndication.com", "googleadservices.com", "adnxs.com", "adsrvr.org", "rubiconproject.com", "pubmatic.com", "openx.net", "criteo.com", "criteo.net", "advertising.com", "smartadserver.com" };
    public Browser(string? initialUrl=null,string? selectedProfile=null)
    {
        profileId=selectedProfile;
        folder=profileId==null?BaseFolder:Path.Combine(BaseFolder,"Profiles",profileId);
        Directory.CreateDirectory(folder);
        profileLabel=profileId==null?"Hlavný profil":Read("profile.json",new LocalProfile(profileId,"Nový profil")).Name;
        Title = "WOLF Browser 1.5.0 | PTGamingSK"; Width=1280; Height=800; MinWidth=760; MinHeight=480;
        WindowStartupLocation=WindowStartupLocation.CenterScreen; WindowStyle=WindowStyle.None; ResizeMode=ResizeMode.CanResize;
        Background=Ink; Foreground=White; FontFamily=new FontFamily("Segoe UI"); FontSize=13;
        WindowChrome.SetWindowChrome(this,new WindowChrome { CaptionHeight=0, ResizeBorderThickness=new Thickness(6), GlassFrameThickness=new Thickness(0), CornerRadius=new CornerRadius(0), UseAeroCaptionButtons=false });
        Directory.CreateDirectory(folder);
        bookmarks=Read("bookmarks.json",new List<SavedPage>()); history=Read("history.json",new List<SavedPage>()); preferences=Read("settings.json",new Preferences());
        var root=new Grid { Background=Ink };
        root.RowDefinitions.Add(new RowDefinition { Height=new GridLength(46) });
        root.RowDefinitions.Add(new RowDefinition { Height=new GridLength(53) });
        root.RowDefinitions.Add(new RowDefinition { Height=new GridLength(1,GridUnitType.Star) });
        Content=root;
        var top=new Grid { Background=Bar, Margin=new Thickness(6,5,6,0) };
        top.ColumnDefinitions.Add(new ColumnDefinition { Width=GridLength.Auto });
        top.ColumnDefinitions.Add(new ColumnDefinition { Width=new GridLength(1,GridUnitType.Star) });
        top.ColumnDefinitions.Add(new ColumnDefinition { Width=new GridLength(36) });
        top.ColumnDefinitions.Add(new ColumnDefinition { Width=new GridLength(138) });
        var brand=new StackPanel { Orientation=Orientation.Horizontal, VerticalAlignment=VerticalAlignment.Center, Margin=new Thickness(12,0,14,0), Background=Brushes.Transparent }; brand.Children.Add(WolfMark(26)); brand.Children.Add(new TextBlock { Text="WOLF", Foreground=Green, FontSize=15, FontWeight=FontWeights.Bold, VerticalAlignment=VerticalAlignment.Center, Margin=new Thickness(7,0,0,0) });
        brand.MouseLeftButtonDown+=Drag; top.Children.Add(brand);
        var scroller=new ScrollViewer { Content=strip, HorizontalScrollBarVisibility=ScrollBarVisibility.Hidden, VerticalScrollBarVisibility=ScrollBarVisibility.Disabled, VerticalAlignment=VerticalAlignment.Bottom, Height=37 };
        scroller.PreviewMouseWheel+=(_,e)=>{scroller.ScrollToHorizontalOffset(scroller.HorizontalOffset-e.Delta);e.Handled=true;};
        scroller.MouseLeftButtonDown+=(s,e)=>{if(e.OriginalSource==scroller || e.OriginalSource==strip) Drag(s,e);};
        Grid.SetColumn(scroller,1); top.Children.Add(scroller);
        var plus=Btn("+","Nová karta (Ctrl+T)",()=>_ = AddTab()); Grid.SetColumn(plus,2); top.Children.Add(plus);
        var windowButtons=new StackPanel { Orientation=Orientation.Horizontal, HorizontalAlignment=HorizontalAlignment.Right };
        windowButtons.Children.Add(Btn("−","Minimalizovať",()=>SystemCommands.MinimizeWindow(this),44));
        maxButton=Btn("□","Maximalizovať / obnoviť",ToggleMax,44);windowButtons.Children.Add(maxButton);
        var close=Btn("×","Zavrieť prehliadač",()=>Close(),44);close.MouseEnter+=(_,_)=>close.Background=B("#B52A35");close.MouseLeave+=(_,_)=>close.Background=Brushes.Transparent;windowButtons.Children.Add(close);
        Grid.SetColumn(windowButtons,3);top.Children.Add(windowButtons);root.Children.Add(top);
        StateChanged+=(_,_)=>{maxButton.Content=WindowState==WindowState.Maximized?"❐":"□";root.Margin=WindowState==WindowState.Maximized?new Thickness(7):new Thickness(0);};
        var nav=new Grid { Background=Surface, Margin=new Thickness(6,0,6,0) };
        nav.ColumnDefinitions.Add(new ColumnDefinition { Width=GridLength.Auto });
        nav.ColumnDefinitions.Add(new ColumnDefinition { Width=new GridLength(1,GridUnitType.Star) });
        nav.ColumnDefinitions.Add(new ColumnDefinition { Width=GridLength.Auto });
        var left=new StackPanel { Orientation=Orientation.Horizontal, Margin=new Thickness(8,0,6,0), VerticalAlignment=VerticalAlignment.Center };
        back=Btn("←","Späť",()=>{if(Core?.CanGoBack==true)Core.GoBack();});
        forward=Btn("→","Vpred",()=>{if(Core?.CanGoForward==true)Core.GoForward();});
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
        right.Children.Add(Btn("↓","Stiahnuté súbory",()=>Core?.OpenDefaultDownloadDialog()));right.Children.Add(Btn("●","Profily: "+profileLabel,ShowProfiles));
        menuButton=Btn("⋮","Menu",ShowMenu);right.Children.Add(menuButton);Grid.SetColumn(right,2);nav.Children.Add(right);
        Grid.SetRow(nav,1);root.Children.Add(nav);
        content.Background=Ink;content.Margin=new Thickness(6,0,6,6);Grid.SetRow(content,2);root.Children.Add(content);
        status.Foreground=Muted;status.TextWrapping=TextWrapping.Wrap;status.Margin=new Thickness(20);content.Children.Add(status);
        Loaded+=async (_,_)=>{if(!started){started=true;StartUpdateCheck();await AddTab(initialUrl);}};
        PreviewKeyDown+=OnKey;
        Closing+=(_,_)=>{closing=true;StopUpdateCheck();foreach(var t in tabs.ToArray()){t.Closed=true;if(t.Initialized)t.Web.Dispose();}};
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
    void Drag(object sender,MouseButtonEventArgs e){if(e.ClickCount==2){ToggleMax();return;}if(e.LeftButton==MouseButtonState.Pressed){try{DragMove();}catch(InvalidOperationException){}}}
    async Task AddTab(string? url=null)
    {
        if(closing)return;
        var t=new Tab();
        t.Web.DefaultBackgroundColor=System.Drawing.Color.FromArgb(16,18,20);
        t.Header=new Border { Width=190,Height=36,CornerRadius=new CornerRadius(9,9,0,0),Margin=new Thickness(1,0,2,0),Padding=new Thickness(9,0,3,0),Cursor=Cursors.Hand };
        var row=new Grid();row.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(22)});row.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});row.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
        row.Children.Add(WolfMark(16));
        t.Title=new TextBlock{Text="Nová karta",TextTrimming=TextTrimming.CharacterEllipsis,VerticalAlignment=VerticalAlignment.Center,Foreground=White,FontSize=12};
        Grid.SetColumn(t.Title,1);row.Children.Add(t.Title);
        var x=Btn("×","Zavrieť kartu",()=>CloseTab(t),26);x.FontSize=15;Grid.SetColumn(x,2);row.Children.Add(x);
        t.Header.Child=row;t.Header.MouseLeftButtonDown+=(_,_)=>Select(t);t.Header.MouseDown+=(_,e)=>{if(e.ChangedButton==MouseButton.Middle){CloseTab(t);e.Handled=true;}};
        tabs.Add(t);strip.Children.Add(t.Header);content.Children.Add(t.Web);Select(t);t.Header.BringIntoView();
        try
        {
            environment??=CoreWebView2Environment.CreateAsync(userDataFolder:Path.Combine(folder,"WebView2"),options:new CoreWebView2EnvironmentOptions{AreBrowserExtensionsEnabled=true});
            var env=await environment;if(t.Closed||closing){t.Web.Dispose();return;}
            await t.Web.EnsureCoreWebView2Async(env);t.Initialized=true;
            if(t.Closed||closing){t.Web.Dispose();return;}
            var core=t.Web.CoreWebView2;
            core.Profile.IsPasswordAutosaveEnabled=preferences.SavePasswords;core.Profile.IsGeneralAutofillEnabled=preferences.Autofill;
            core.Settings.IsWebMessageEnabled=false;core.Settings.AreHostObjectsAllowed=false;
            core.NavigationStarting+=(_,e)=>{if(!Allowed(e.Uri)&&e.Uri!="about:blank"){e.Cancel=true;if(active==t)Title="WOLF Browser | Nepodporovaná adresa";}};
            core.NewWindowRequested+=(_,e)=>{e.Handled=true;var dest=e.Uri;if(Allowed(dest))Dispatcher.BeginInvoke(new Action(()=>_ = AddTab(dest)));};
            core.DocumentTitleChanged+=(_,_)=>{if(!t.Closed){t.Title.Text=string.IsNullOrWhiteSpace(core.DocumentTitle)?"Nová karta":core.DocumentTitle;t.Header.ToolTip=t.Title.Text;if(active==t)Title=t.Title.Text+" | "+profileLabel+" | WOLF Browser";}};
            core.SourceChanged+=(_,_)=>{if(active==t)RefreshNav();};core.HistoryChanged+=(_,_)=>{if(active==t)RefreshNav();};
            core.NavigationCompleted+=(_,e)=>{if(t.Closed)return;if(active==t){RefreshNav();if(!e.IsSuccess)Title="WOLF Browser | "+e.WebErrorStatus;}if(e.IsSuccess&&Allowed(core.Source)){history.Insert(0,new SavedPage(core.DocumentTitle,core.Source,DateTimeOffset.Now));if(history.Count>2000)history.RemoveRange(2000,history.Count-2000);Save("history.json",history);}};
            core.AddWebResourceRequestedFilter("*",CoreWebView2WebResourceContext.All);
            core.WebResourceRequested+=(_,e)=>{if(!preferences.BlockAds || e.ResourceContext==CoreWebView2WebResourceContext.Document)return;if(Uri.TryCreate(e.Request.Uri,UriKind.Absolute,out var u)&&AdHosts.Any(h=>u.Host.Equals(h,StringComparison.OrdinalIgnoreCase)||u.Host.EndsWith("."+h,StringComparison.OrdinalIgnoreCase)))e.Response=env.CreateWebResourceResponse(new MemoryStream(),403,"Blocked","Content-Type: text/plain");};
            if(Allowed(url))core.Navigate(url!);else ShowHome(t.Web);if(active==t)RefreshNav();
        }
        catch(Exception ex){if(!t.Closed&&!closing){if(active==t){t.Web.Visibility=Visibility.Collapsed;status.Visibility=Visibility.Visible;status.Text="WebView2 sa nepodarilo spustiť. Skontroluj WebView2 Runtime.\n"+ex.Message;}MessageBox.Show(this,ex.Message,"WOLF Browser",MessageBoxButton.OK,MessageBoxImage.Error);}else if(!t.Initialized)t.Web.Dispose();}
    }
    void Select(Tab t)
    {
        if(t.Closed)return;active=t;
        foreach(var item in tabs){item.Web.Visibility=item==t?Visibility.Visible:Visibility.Collapsed;item.Header.Background=item==t?Surface:Bar;item.Title.Foreground=item==t?White:Muted;}
        status.Visibility=Visibility.Collapsed;Title=t.Title.Text+" | WOLF Browser";RefreshNav();
    }
    void CloseTab(Tab t)
    {
        if(t.Closed)return;int i=tabs.IndexOf(t);t.Closed=true;strip.Children.Remove(t.Header);content.Children.Remove(t.Web);tabs.Remove(t);if(t.Initialized)t.Web.Dispose();
        if(active!=t)return;active=null;if(tabs.Count==0)_=AddTab();else Select(tabs[Math.Min(i,tabs.Count-1)]);
    }
    static bool Allowed(string? s)=>Uri.TryCreate(s,UriKind.Absolute,out var u)&&(u.Scheme=="https"||u.Scheme=="http")&&!string.IsNullOrEmpty(u.Host);
    void Go(){var core=Core;if(core==null)return;string input=address.Text.Trim();if(input.Length==0){Home();return;}string dest=Allowed(input)?input:!input.Any(char.IsWhiteSpace)&&(input.Contains('.')||input.StartsWith("localhost",StringComparison.OrdinalIgnoreCase))&&Allowed("https://"+input)?"https://"+input:"https://www.google.com/search?q="+Uri.EscapeDataString(input);try{core.Navigate(dest);active?.Web.Focus();}catch(Exception ex){MessageBox.Show(this,ex.Message,"Adresa");}}
    void Home(){if(active?.Web.CoreWebView2!=null)ShowHome(active.Web);}
    void RefreshNav(){var c=Core;address.Text=Allowed(c?.Source)?c!.Source:"";site.Text=address.Text.StartsWith("https://",StringComparison.OrdinalIgnoreCase)?"HTTPS":address.Text.StartsWith("http://",StringComparison.OrdinalIgnoreCase)?"HTTP":"⌕";site.FontSize=site.Text.Length>1?10:17;site.ToolTip="Protokol adresy (nie potvrdenie bezpečnosti stránky)";back.IsEnabled=c?.CanGoBack==true;forward.IsEnabled=c?.CanGoForward==true;reload.IsEnabled=c!=null;}
    T Read<T>(string name,T fallback) where T:class {try{return JsonSerializer.Deserialize<T>(File.ReadAllText(Path.Combine(folder,name)))??fallback;}catch{return fallback;}}
    void Save<T>(string name,T data){try{string f=Path.Combine(folder,name);File.WriteAllText(f+".tmp",JsonSerializer.Serialize(data));File.Move(f+".tmp",f,true);}catch(Exception ex){MessageBox.Show(this,"Uloženie zlyhalo: "+ex.Message,"WOLF Browser");}}
    void Bookmark(){var c=Core;if(c==null||!Allowed(c.Source))return;if(bookmarks.Any(x=>x.Url==c.Source)){MessageBox.Show(this,"Táto stránka už je v záložkách.","Záložky");return;}bookmarks.Insert(0,new SavedPage(c.DocumentTitle,c.Source,DateTimeOffset.Now));Save("bookmarks.json",bookmarks);}
    void UpdateShield(){shieldButton.Foreground=preferences.BlockAds?Green:Muted;shieldButton.ToolTip=preferences.BlockAds?"Blokovanie vybraných reklamných domén: zapnuté":"Blokovanie vybraných reklamných domén: vypnuté";}
    void ToggleAds(){preferences=preferences with{BlockAds=!preferences.BlockAds};Save("settings.json",preferences);UpdateShield();Core?.Reload();}
    void ShowMenu()
    {
        var menu=new ContextMenu{Background=Surface,Foreground=White,BorderBrush=Hover,Padding=new Thickness(5),PlacementTarget=menuButton,Placement=PlacementMode.Bottom};
        void Item(string text,Action action){var m=new MenuItem{Header=text,Foreground=White,Padding=new Thickness(12,7,12,7)};m.Click+=(_,_)=>action();menu.Items.Add(m);}
        Item("Nová karta",()=>_=AddTab());Item("Záložky",()=>ShowPages(bookmarks,"Záložky","bookmarks.json"));Item("História",()=>ShowPages(history,"História","history.json"));Item("Stiahnuté súbory",()=>Core?.OpenDefaultDownloadDialog());menu.Items.Add(new Separator());
        Item("WOLF Sync",ShowWolfSync);Item("WOLF Update",()=>_ = CheckForUpdates(true));Item("Používateľské profily",ShowProfiles);Item("Import z Google Chrome",ShowChromeImport);Item("Prenos hesiel z Chrome",ShowPasswordTransfer);Item("Heslá a automatické vypĺňanie",ShowPasswordSettings);Item("Rozšírenia",()=>_ = ShowExtensions());Item("Predvolený prehliadač",RegisterDefaultBrowser);Item("Nastavenia",ShowSettings);Item("O prehliadači",()=>MessageBox.Show(this,"WOLF Browser 1.5.0 – testovacia verzia\nPTGamingSK WOLF EDITION\nMicrosoft Edge WebView2 / WPF\nptgamingsk.github.io","O prehliadači"));
        menu.IsOpen=true;
    }
    Window Dialog(string title,double width,double height)=>new(){Title=title,Owner=this,Width=width,Height=height,WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=Ink,Foreground=White,FontFamily=FontFamily,ShowInTaskbar=false};
    void ShowSettings()
    {
        var d=Dialog("Nastavenia | WOLF Browser",570,480);var stack=new StackPanel{Margin=new Thickness(25)};d.Content=stack;
        stack.Children.Add(new TextBlock{Text="Súkromie a prehliadanie",FontSize=24,FontWeight=FontWeights.SemiBold,Foreground=Green,Margin=new Thickness(0,0,0,18)});
        var check=new CheckBox{Content="Blokovať vybrané reklamné domény",IsChecked=preferences.BlockAds,Foreground=White,FontSize=15,Margin=new Thickness(0,0,0,8)};
        check.Click+=(_,_)=>{if(check.IsChecked!=preferences.BlockAds)ToggleAds();};stack.Children.Add(check);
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
    void OnKey(object sender,KeyEventArgs e){if(Keyboard.Modifiers==ModifierKeys.Control){switch(e.Key){case Key.T:_=AddTab();break;case Key.W:if(active!=null)CloseTab(active);break;case Key.L:address.Focus();address.SelectAll();break;case Key.D:Bookmark();break;default:return;}e.Handled=true;}else if(e.Key==Key.F5){Core?.Reload();e.Handled=true;}}
    static void ShowHome(WebView2 web)=>web.CoreWebView2.NavigateToString("""
<!doctype html><html lang="sk"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1"><meta http-equiv="Content-Security-Policy" content="default-src 'none'; style-src 'unsafe-inline'; form-action https://www.google.com; base-uri 'none'"><title>Nová karta</title><style>
*{box-sizing:border-box}body{margin:0;min-height:100vh;display:grid;place-items:center;background:radial-gradient(ellipse at 50% 25%,#263b30 0,#171d1c 32%,#101214 75%);color:#e7ebed;font:15px 'Segoe UI',sans-serif}main{width:min(720px,94vw);padding:36px 24px;text-align:center}.brand{display:flex;align-items:center;justify-content:center;gap:22px;text-align:left}.brand svg{width:105px;filter:drop-shadow(0 0 18px #53fc1833)}h1{font-size:clamp(28px,5vw,51px);font-weight:750;letter-spacing:1px;margin:0}h1 span{color:#53fc18}p{color:#a7b3af;margin:7px 0;letter-spacing:3px;font-size:12px}form{display:flex;align-items:center;max-width:620px;margin:40px auto 28px;background:#23272b;border:1px solid #414a46;border-radius:30px;padding:7px 8px 7px 20px;box-shadow:0 12px 30px #0003}form:focus-within{border-color:#53fc18}input{flex:1;min-width:0;background:transparent;color:#fff;border:0;outline:none;font:inherit;padding:12px 10px}button{background:#53fc18;color:#10200c;border:0;border-radius:25px;padding:12px 20px;font-weight:bold;cursor:pointer}.links{display:grid;grid-template-columns:repeat(auto-fit,minmax(120px,1fr));gap:14px}a{display:flex;flex-direction:column;align-items:center;gap:10px;border:1px solid #303a37;border-radius:15px;background:#202529;color:#e7ebed;text-decoration:none;padding:17px 9px}a:hover{border-color:#53fc18;background:#29352b}.icon{width:40px;height:40px;border-radius:13px;background:#353d3c;display:grid;place-items:center;font-size:21px;font-weight:bold}small{display:block;color:#9ca5aa;font-size:11px;letter-spacing:2px;margin-top:54px}.hint{color:#9ca5aa;letter-spacing:0;font-size:12px;margin:20px auto}
</style></head><body><main><div class="brand"><svg viewBox="0 0 200 170" aria-label="Vlčí znak"><path d="M100 32 25 8 39 76 20 64 44 123 100 165 156 123 180 64 161 76 175 8Z" fill="#27342f" stroke="#53fc18" stroke-width="3"/><path d="M40 75 90 97 70 109ZM160 75 110 97 130 109Z" fill="#53fc18"/><path d="M100 55 78 129 100 152 122 129Z" fill="#45534d"/><path d="M86 126 114 126 100 140Z" fill="#101416"/></svg><div><h1>WOLF <span>BROWSER</span></h1><p>PTGAMINGSK • WOLF EDITION</p></div></div><form action="https://www.google.com/search" method="get"><span aria-hidden="true">⌕</span><input name="q" placeholder="Čo dnes hľadáš?" aria-label="Vyhľadávanie Google" required><button>Hľadať →</button></form><div class="links"><a href="https://www.google.com/"><span class="icon" style="color:#8ab4f8">G</span>Google</a><a href="https://www.youtube.com/"><span class="icon" style="color:#ff4848">▶</span>YouTube</a><a href="https://kick.com/ptgamingsk"><span class="icon" style="color:#53fc18">K</span>Kick</a><a href="https://ptgamingsk.github.io/"><span class="icon" style="color:#53fc18">W</span>PTGamingSK</a></div><small>WOLF BROWSER 1.5.0 • TESTOVACIA VERZIA</small></main></body></html>
""");
}
