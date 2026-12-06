using Microsoft.Web.WebView2.Core;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace WolfBrowser;
internal sealed partial class Browser
{
    readonly ScrollViewer bookmarkBar=new(){HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,VerticalScrollBarVisibility=ScrollBarVisibility.Disabled,Background=Bar,Margin=new Thickness(6,0,6,0),MaxHeight=42};
    readonly DispatcherTimer memoryTimer=new(){Interval=TimeSpan.FromMinutes(1)};
    readonly List<CoreWebView2DownloadOperation> downloads=new();
    bool memoryCheck;
    ContextMenu DarkMenu(FrameworkElement target)
    {
        var menu=new ContextMenu{Background=Surface,Foreground=White,BorderBrush=Hover,PlacementTarget=target,Padding=new Thickness(7),MinWidth=248,MaxHeight=Math.Max(200,SystemParameters.WorkArea.Height-80)};
        var border=new FrameworkElementFactory(typeof(Border));border.SetValue(Border.BackgroundProperty,Surface);border.SetValue(Border.BorderBrushProperty,Hover);border.SetValue(Border.BorderThicknessProperty,new Thickness(1));border.SetValue(Border.CornerRadiusProperty,new CornerRadius(12));border.SetValue(Border.PaddingProperty,new Thickness(7));var scroll=new FrameworkElementFactory(typeof(ScrollViewer));scroll.SetValue(ScrollViewer.VerticalScrollBarVisibilityProperty,ScrollBarVisibility.Auto);scroll.SetValue(ScrollViewer.HorizontalScrollBarVisibilityProperty,ScrollBarVisibility.Disabled);scroll.AppendChild(new FrameworkElementFactory(typeof(ItemsPresenter)));border.AppendChild(scroll);
        menu.Template=new ControlTemplate(typeof(ContextMenu)){VisualTree=border};menu.Opened+=(_,_)=>{if(SystemParameters.MenuAnimation)menu.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(130)){FillBehavior=FillBehavior.Stop});};return menu;
    }
    MenuItem DarkItem(string text)
    {
        var header=new StackPanel{Orientation=Orientation.Horizontal};header.Children.Add(new TextBlock{Text=MenuGlyph(text),Foreground=Green,FontFamily=new FontFamily("Segoe UI Symbol"),FontSize=15,Width=28,VerticalAlignment=VerticalAlignment.Center});header.Children.Add(new TextBlock{Text=text,Foreground=White,FontSize=13,VerticalAlignment=VerticalAlignment.Center});
        var item=new MenuItem{Header=header,Foreground=White,Background=B("#272D30"),Padding=new Thickness(12,8,12,8),Margin=new Thickness(0,2,0,2),MinHeight=36};
        var frame=new FrameworkElementFactory(typeof(Border));frame.SetValue(Border.CornerRadiusProperty,new CornerRadius(7));frame.SetValue(Border.PaddingProperty,new Thickness(12,8,12,8));frame.SetBinding(Border.BackgroundProperty,new System.Windows.Data.Binding("Background"){RelativeSource=new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent)});
        var label=new FrameworkElementFactory(typeof(ContentPresenter));label.SetValue(ContentPresenter.ContentSourceProperty,"Header");frame.AppendChild(label);
        var template=new ControlTemplate(typeof(MenuItem)){VisualTree=frame};var hover=new Trigger{Property=MenuItem.IsHighlightedProperty,Value=true};hover.Setters.Add(new Setter(Control.BackgroundProperty,B("#394B39")));template.Triggers.Add(hover);item.Template=template;item.PreviewMouseLeftButtonDown+=(_,_)=>{if(SystemParameters.MenuAnimation)item.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(0.7,1,TimeSpan.FromMilliseconds(110)){FillBehavior=FillBehavior.Stop});};return item;
    }
    void OpenPrivate()
    {
        try{var info=new ProcessStartInfo(Environment.ProcessPath??throw new InvalidOperationException()){UseShellExecute=false};info.ArgumentList.Add("--private");Process.Start(info);}
        catch(Exception ex){MessageBox.Show(this,"Súkromné okno sa nepodarilo otvoriť: "+ex.Message,"WOLF Browser");}
    }
    void RefreshBookmarksBar()
    {
        bookmarkBar.Visibility=!privateMode&&preferences.BookmarksBar&&!fullScreen?Visibility.Visible:Visibility.Collapsed;
        bookmarkBar.HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled;
        var layout=new DockPanel{LastChildFill=true};
        var all=Btn("▰ Všetky záložky","Otvoriť všetky záložky",()=>ShowPages(bookmarks,"Záložky","bookmarks.json"),145);all.FontSize=12;DockPanel.SetDock(all,Dock.Right);layout.Children.Add(all);
        var panel=new StackPanel{Orientation=Orientation.Horizontal};
        foreach(var page in bookmarks.Take(30).Where(x=>Allowed(x.Url))){
            string title=string.IsNullOrWhiteSpace(page.Title)?page.Url:page.Title;
            var button=Btn("☆ "+(title.Length>24?title[..23]+"…":title),page.Url,()=>{if(active!=null)NavigateTab(active,page.Url);},Math.Clamp(title.Length*7+36,80,210));button.FontSize=12;
            button.PreviewMouseDown+=(_,e)=>{if(e.ChangedButton==MouseButton.Middle){_=AddTab(page.Url,foreground:false);e.Handled=true;}};
            panel.Children.Add(button);
        }
        var sc=new ScrollViewer{Content=panel,HorizontalScrollBarVisibility=ScrollBarVisibility.Hidden,VerticalScrollBarVisibility=ScrollBarVisibility.Disabled};
        sc.PreviewMouseWheel+=(_,e)=>{sc.ScrollToHorizontalOffset(sc.HorizontalOffset-e.Delta);e.Handled=true;};
        layout.Children.Add(sc);bookmarkBar.Content=layout;RefreshBookmarkStar();
    }
    void ApplyPrivacy(CoreWebView2 c)
    {
        try{c.Profile.PreferredTrackingPreventionLevel=preferences.StrictTracking?CoreWebView2TrackingPreventionLevel.Strict:CoreWebView2TrackingPreventionLevel.Balanced;}catch{}
    }
    void ShowPrivacySettings()
    {
        var d=Dialog("Súkromie a výkon | WOLF Browser",690,650);
        var s=new StackPanel{Margin=new Thickness(24)};d.Content=new ScrollViewer{Content=s,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        var head=Detail("Súkromie a výkon",24);head.Foreground=Green;s.Children.Add(head);
        void Option(string title,bool initial,Action<bool> apply){var cb=new CheckBox{Content=title,IsChecked=initial,Foreground=White,Margin=new Thickness(0,0,0,14)};cb.Click+=(_,_)=>{apply(cb.IsChecked==true);Save("settings.json",preferences);};s.Children.Add(cb);}
        Option("Zobraziť lištu záložiek",preferences.BookmarksBar,v=>{preferences=preferences with{BookmarksBar=v};RefreshBookmarksBar();});
        Option("Ukladať históriu návštev WOLF",preferences.RecordHistory,v=>preferences=preferences with{RecordHistory=v});
        Option("Prísna ochrana pred sledovaním (môže narušiť weby)",preferences.StrictTracking,v=>{preferences=preferences with{StrictTracking=v};foreach(var t in tabs.Where(x=>x.Initialized))ApplyPrivacy(t.Web.CoreWebView2);});
        Option("Úspora pamäte: neaktívne tiché karty po 5 minútach",preferences.MemorySaver,v=>{preferences=preferences with{MemorySaver=v};if(!v)foreach(var t in tabs.Where(x=>x.Initialized))try{t.Web.CoreWebView2.Resume();}catch{}});
        s.Children.Add(Detail("Úspora je predvolene vypnutá. Prehliadač sa pokúsi pozastaviť iba skryté, nepripnuté karty bez prehrávania zvuku. Tichá práca na pozadí môže byť pozastavená tiež. Po výbere karty sa obnoví.",13));
        s.Children.Add(Detail("Vymazanie údajov sa týka aktuálneho profilu a môže ťa odhlásiť. Uložené heslá ani záložky sa týmto tlačidlom nemažú.",13));
        var msg=Detail("",12);
        var clear=ActionButton("Vymazať cookies a cache",()=>{},260);s.Children.Add(clear);
        clear.Click+=async (_,_)=>{
            if(Core is not{} c){msg.Text="Najprv otvor webovú stránku.";return;}
            if(MessageBox.Show(d,"Vymazať cookies a diskovú cache aktuálneho profilu?","Súkromie",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
            clear.IsEnabled=false;try{await c.Profile.ClearBrowsingDataAsync(CoreWebView2BrowsingDataKinds.Cookies|CoreWebView2BrowsingDataKinds.DiskCache);msg.Text="Cookies a cache vymazané.";}catch(Exception ex){msg.Text=ex.Message;}finally{clear.IsEnabled=true;}
        };
        s.Children.Add(msg);d.ShowDialog();
    }
    string SearchUrl(string query)=>(preferences.HomeSearch switch{"Bing"=>"https://www.bing.com/search?q=","DuckDuckGo"=>"https://duckduckgo.com/?q=",_=>"https://www.google.com/search?q="})+Uri.EscapeDataString(query);
    (string,string)[] HomeLinks()
    {
        var defaults=new[]{("Google","https://www.google.com/"),("YouTube","https://www.youtube.com/"),("Kick","https://kick.com/ptgamingsk"),("PTGamingSK","https://ptgamingsk.github.io/")};
        if(privateMode||string.IsNullOrWhiteSpace(preferences.HomeShortcuts))return defaults;
        try{var values=JsonSerializer.Deserialize<string[][]>(preferences.HomeShortcuts);if(values!=null&&values.Length==4&&values.All(x=>x!=null&&x.Length==2&&x[0]!=null&&x[0].Length<=40&&Allowed(x[1])))return values.Select(x=>(x[0],x[1])).ToArray();}catch{}
        return defaults;
    }
    void ShowHomeSettings()
    {
        var d=Dialog("Domovská stránka | WOLF Browser",720,680);var s=new StackPanel{Margin=new Thickness(24)};d.Content=new ScrollViewer{Content=s,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        var heading=Detail("Prispôsobiť domovskú stránku",24);heading.Foreground=Green;s.Children.Add(heading);
        s.Children.Add(Detail("Vyhľadávač",13));var engine=new ComboBox{ItemsSource=new[]{"Google","Bing","DuckDuckGo"},SelectedItem=preferences.HomeSearch,Height=34,Margin=new Thickness(0,0,0,14)};s.Children.Add(engine);
        var boxes=new List<(TextBox Label,TextBox Url)>();
        foreach(var (name,url) in HomeLinks()){
            var row=new DockPanel{Margin=new Thickness(0,0,0,9)};
            var label=new TextBox{Text=name,MaxLength=40,Width=145,Height=30,Margin=new Thickness(0,0,8,0)};DockPanel.SetDock(label,Dock.Left);row.Children.Add(label);
            var addressBox=new TextBox{Text=url,MaxLength=2048,Height=30};row.Children.Add(addressBox);s.Children.Add(row);boxes.Add((label,addressBox));
        }
        var msg=Detail("",12);s.Children.Add(ActionButton("Uložiť nastavenia domovskej stránky",()=>{
            if(boxes.Any(x=>string.IsNullOrWhiteSpace(x.Label.Text)||!Allowed(x.Url.Text.Trim()))){msg.Text="Zadaj názvy a platné HTTP/HTTPS adresy.";return;}
            preferences=preferences with{HomeSearch=engine.SelectedItem as string??"Google",HomeShortcuts=JsonSerializer.Serialize(boxes.Select(x=>new[]{x.Label.Text.Trim(),x.Url.Text.Trim()}).ToArray())};
            Save("settings.json",preferences);foreach(var t in tabs){content.Children.Remove(t.HomePanel);t.HomePanel=BuildHome(t);content.Children.Add(t.HomePanel);}RefreshTabVisibility();d.Close();
        },310));s.Children.Add(msg);d.ShowDialog();
    }
    void ToggleMute(Tab t)
    {
        try{if(!t.Initialized)return;var c=t.Web.CoreWebView2;c.IsMuted=!c.IsMuted;t.Header.ToolTip=(c.IsMuted?"STÍŠENÁ • ":"")+t.Title.Text;t.Title.Foreground=c.IsMuted?Muted:White;}catch{}
    }
    void ShowFind()
    {
        if(active?.IsHome!=false||Core is not{} c)return;
        var d=Dialog("Nájsť na stránke",470,250);var s=new StackPanel{Margin=new Thickness(20)};d.Content=s;
        var input=new TextBox{Height=34,Margin=new Thickness(0,0,0,10),MaxLength=500};s.Children.Add(input);var msg=Detail("",12);
        async Task Search(){if(string.IsNullOrEmpty(input.Text))return;try{var options=c.Environment.CreateFindOptions();options.FindTerm=input.Text;await c.Find.StartAsync(options);d.Close();}catch(Exception ex){msg.Text=ex.Message;}}
        s.Children.Add(ActionButton("Nájsť text",()=>_=Search(),180));s.Children.Add(msg);input.KeyDown+=(_,e)=>{if(e.Key==Key.Enter){_=Search();e.Handled=true;}};d.Loaded+=(_,_)=>input.Focus();d.ShowDialog();
    }
    void StartMemorySaver()
    {
        memoryTimer.Tick+=async (_,_)=>{
            if(memoryCheck||closing||(!preferences.MemorySaver&&!EnergySaverActive()))return;memoryCheck=true;
            try{
                foreach(var t in tabs.ToArray()){
                    if(closing||(!preferences.MemorySaver&&!EnergySaverActive()))break;
                    if(t.Closed||!t.Initialized||t==active||t.Pinned||t.IsHome||DateTime.UtcNow-t.LastSelected<TimeSpan.FromMinutes(EnergySaverActive()?2:5))continue;
                    try{var c=t.Web.CoreWebView2;if(c.IsDocumentPlayingAudio||c.IsSuspended||downloads.Any(x=>x.State==CoreWebView2DownloadState.InProgress))continue;await c.TrySuspendAsync();if(t==active||(!preferences.MemorySaver&&!EnergySaverActive()))c.Resume();}catch{}
                }
            }finally{memoryCheck=false;}
        };memoryTimer.Start();
    }
    void TrackDownload(CoreWebView2DownloadOperation operation)
    {
        downloads.Add(operation);
        if(downloads.Count>100)downloads.RemoveAll(x=>{try{return x.State!=CoreWebView2DownloadState.InProgress&&!x.CanResume;}catch{return true;}});
    }
    void ShowDownloads()
    {
        var d=Dialog("Správca sťahovania | WOLF Browser",800,520);
        var root=new DockPanel{Margin=new Thickness(18)};d.Content=root;
        var top=new StackPanel();DockPanel.SetDock(top,Dock.Top);root.Children.Add(top);var heading=Detail("Stiahnuté súbory",24);heading.Foreground=Green;top.Children.Add(heading);
        top.Children.Add(Detail("Sťahovania z aktuálneho okna. Predvolené bezpečnostné dialógy WebView2 zostávajú zapnuté.",13));
        var controls=new WrapPanel();DockPanel.SetDock(controls,Dock.Bottom);root.Children.Add(controls);
        var list=new ListBox{Background=Surface,Foreground=White,BorderThickness=new Thickness(0)};root.Children.Add(list);
        var msg=Detail("",12);top.Children.Add(msg);
        CoreWebView2DownloadOperation? Selected()=> (list.SelectedItem as ListBoxItem)?.Tag as CoreWebView2DownloadOperation;
        void Refresh(){
            var selected=Selected();list.Items.Clear();
            foreach(var op in downloads.ToArray().Reverse()){
                try{ulong? total=op.TotalBytesToReceive;string progress=total is>0?$"{100.0*op.BytesReceived/total.Value:0}%":$"{op.BytesReceived/1048576.0:0.0} MB";
                string state=op.State switch{CoreWebView2DownloadState.Completed=>"Hotovo",CoreWebView2DownloadState.InProgress=>"Sťahuje sa",_=>"Prerušené"};
                var item=new ListBoxItem{Content=Path.GetFileName(op.ResultFilePath)+"  •  "+state+"  •  "+progress,Tag=op,Foreground=White,Padding=new Thickness(8)};list.Items.Add(item);if(ReferenceEquals(op,selected))list.SelectedItem=item;}catch{}
            }
        }
        void ActionOn(Action<CoreWebView2DownloadOperation> action){try{if(Selected() is{} op)action(op);}catch(Exception ex){msg.Text=ex.Message;}Refresh();}
        controls.Children.Add(ActionButton("Pozastaviť",()=>ActionOn(x=>x.Pause()),110));
        controls.Children.Add(ActionButton("Pokračovať",()=>ActionOn(x=>{if(x.CanResume)x.Resume();}),110));
        controls.Children.Add(ActionButton("Zrušiť",()=>ActionOn(x=>{if(x.State!=CoreWebView2DownloadState.Completed&&MessageBox.Show(d,"Zrušiť sťahovanie?","Sťahovanie",MessageBoxButton.YesNo)==MessageBoxResult.Yes)x.Cancel();}),90));
        controls.Children.Add(ActionButton("Otvoriť priečinok",()=>ActionOn(x=>{var dir=Path.GetDirectoryName(x.ResultFilePath);if(dir!=null&&Directory.Exists(dir))Process.Start(new ProcessStartInfo(dir){UseShellExecute=true});}),145));
        var timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(1)};timer.Tick+=(_,_)=>Refresh();d.Closed+=(_,_)=>timer.Stop();Refresh();timer.Start();d.ShowDialog();
    }
}
