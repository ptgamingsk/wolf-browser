using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace WolfBrowser;
internal sealed partial class Browser
{
    static bool IsSettingsAddress(string? value)=>string.Equals(value?.Trim().TrimEnd('/'),"wolf://settings",StringComparison.OrdinalIgnoreCase);
    void RemoveSettings(Tab t){if(t.SettingsPanel==null)return;t.SettingsCleanup?.Invoke();content.Children.Remove(t.SettingsPanel);t.SettingsPanel=null;t.InternalAddress=null;t.SettingsSelect=null;t.SettingsCleanup=null;}
    void ShowSettings()=>ShowSettingsSection("Ty a WOLF");
    void ShowSettingsSection(string initial)
    {
        if(privateMode||closing)return;
        var existing=tabs.FirstOrDefault(x=>!x.Closed&&IsSettingsAddress(x.InternalAddress));
        if(existing!=null){Select(existing);existing.SettingsSelect?.Invoke(initial);existing.Header.BringIntoView();return;}
        _=OpenSettingsTab(initial);
    }
    async Task OpenSettingsTab(string initial)
    {
        var creation=AddTab("wolf://settings");
        var t=active;
        if(t!=null&&IsSettingsAddress(t.InternalAddress))t.SettingsSelect?.Invoke(initial);
        await creation;
    }
    static ControlTemplate SettingsButtonTemplate(bool selected=false)
    {
        var frame=new FrameworkElementFactory(typeof(Border));frame.SetValue(Border.CornerRadiusProperty,new CornerRadius(8));frame.SetBinding(Border.BackgroundProperty,new System.Windows.Data.Binding("Background"){RelativeSource=new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent)});frame.SetBinding(Border.PaddingProperty,new System.Windows.Data.Binding("Padding"){RelativeSource=new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent)});
        var label=new FrameworkElementFactory(typeof(ContentPresenter));label.SetValue(ContentPresenter.VerticalAlignmentProperty,VerticalAlignment.Center);label.SetValue(ContentPresenter.HorizontalAlignmentProperty,HorizontalAlignment.Stretch);frame.AppendChild(label);
        var template=new ControlTemplate(typeof(Button)){VisualTree=frame};
        var hover=new Trigger{Property=UIElement.IsMouseOverProperty,Value=true};hover.Setters.Add(new Setter(Control.BackgroundProperty,B(selected?"#344F30":"#363D41")));template.Triggers.Add(hover);
        var focus=new Trigger{Property=UIElement.IsKeyboardFocusedProperty,Value=true};focus.Setters.Add(new Setter(Control.BackgroundProperty,B("#36453B")));template.Triggers.Add(focus);
        var disabled=new Trigger{Property=UIElement.IsEnabledProperty,Value=false};disabled.Setters.Add(new Setter(UIElement.OpacityProperty,0.5));template.Triggers.Add(disabled);return template;
    }
    Button SettingsAction(string label,Action action)
    {
        var b=new Button{Content=new TextBlock{Text=label,TextWrapping=TextWrapping.Wrap},Foreground=White,Background=B("#30363B"),FontSize=16,MinHeight=44,Padding=new Thickness(14,10,14,10),Margin=new Thickness(0,8,0,0),HorizontalAlignment=HorizontalAlignment.Stretch,HorizontalContentAlignment=HorizontalAlignment.Left,Cursor=System.Windows.Input.Cursors.Hand,Template=SettingsButtonTemplate()};b.Click+=(_,_)=>action();return b;
    }
    void AttachSettings(Tab t,string initial)
    {
        var root=new Grid{Background=Ink};t.SettingsPanel=root;t.InternalAddress="wolf://settings";content.Children.Add(root);t.Title.Text="Nastavenia";t.Header.ToolTip="wolf://settings";
        root.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        root.RowDefinitions.Add(new RowDefinition{Height=new GridLength(1,GridUnitType.Star)});
        root.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(285)});
        root.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
        var header=new DockPanel{Background=Bar,LastChildFill=true,Margin=new Thickness(0,0,0,1)};
        var brand=new TextBlock{Text="🐺  Nastavenia",FontSize=25,Foreground=Green,FontWeight=FontWeights.SemiBold,Margin=new Thickness(22,16,24,16),VerticalAlignment=VerticalAlignment.Center};
        DockPanel.SetDock(brand,Dock.Left);header.Children.Add(brand);
        var search=new TextBox{Background=Surface,Foreground=White,CaretBrush=White,BorderBrush=Hover,Padding=new Thickness(12,9,12,9),Margin=new Thickness(10,12,24,12),FontSize=17,ToolTip="Vyhľadať sekciu nastavení"};
        var searchWrap=new Grid{MaxWidth=710,HorizontalAlignment=HorizontalAlignment.Stretch};searchWrap.Children.Add(search);var hint=new TextBlock{Text="Vyhľadať nastavenia",Foreground=B("#B9C2C7"),FontSize=17,Margin=new Thickness(23,0,30,0),VerticalAlignment=VerticalAlignment.Center,IsHitTestVisible=false};searchWrap.Children.Add(hint);search.TextChanged+=(_,_)=>hint.Visibility=search.Text.Length==0?Visibility.Visible:Visibility.Collapsed;header.Children.Add(searchWrap);
        Grid.SetColumnSpan(header,2);root.Children.Add(header);
        var nav=new StackPanel{Margin=new Thickness(10,12,10,12)};
        var navScroll=new ScrollViewer{Content=nav,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Background=Bar};Grid.SetRow(navScroll,1);root.Children.Add(navScroll);
        var page=new StackPanel{Margin=new Thickness(30,28,30,30),MaxWidth=1000};
        var scroll=new ScrollViewer{Content=page,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};Grid.SetRow(scroll,1);Grid.SetColumn(scroll,1);root.Children.Add(scroll);
        var sections=new[]{"Ty a WOLF","Heslá a automatické vypĺňanie","Súkromie a zabezpečenie","Výkon","Vzhľad","Vyhľadávač","Predvolený prehliadač","Pri spustení","Jazyk","Stiahnuté súbory","Systém","Obnoviť nastavenia","Rozšírenia","Klávesové skratky","O prehliadači"};
        string selected=sections.Contains(initial)?initial:sections[0];
        Action? refreshAbout=null;
        void OpenTool(Action action){Dispatcher.BeginInvoke(action);}
        void Heading(string text,string description){var title=Detail(text,30);title.Foreground=White;title.Margin=new Thickness(0,0,0,8);page.Children.Add(title);var desc=Detail(description,17);desc.Foreground=B("#C2CACF");desc.Margin=new Thickness(0,0,0,20);page.Children.Add(desc);}
        StackPanel Card(string title,string? desc=null){var s=new StackPanel();var h=Detail(title,21);h.Foreground=White;h.Margin=new Thickness(0,0,0,8);s.Children.Add(h);if(desc!=null){var t=Detail(desc,16);t.Foreground=B("#C2CACF");s.Children.Add(t);}page.Children.Add(new Border{Background=Surface,CornerRadius=new CornerRadius(12),Padding=new Thickness(22),Margin=new Thickness(0,0,0,16),Child=s});return s;}
        void LinkButton(StackPanel s,string label,Action action){s.Children.Add(SettingsAction(label,action));}
        void Option(StackPanel s,string label,bool value,Action<bool> apply){var cb=new CheckBox{Content=new TextBlock{Text=label,TextWrapping=TextWrapping.Wrap,FontSize=16,Foreground=White},IsChecked=value,Foreground=White,FontSize=16,Margin=new Thickness(0,11,0,11),VerticalContentAlignment=VerticalAlignment.Center};cb.LayoutTransform=new ScaleTransform(1.05,1.05);cb.Click+=(_,_)=>{apply(cb.IsChecked==true);Save("settings.json",preferences);};s.Children.Add(cb);}
        void ShowPage(string section)
        {
            refreshAbout=null;selected=section;page.Children.Clear();scroll.ScrollToTop();page.MaxWidth=section=="O prehliadači"?710:1000;
            switch(section){
                case "Ty a WOLF":
                    Heading(section,"Spravuj svoj profil a prenášaj údaje medzi zariadeniami.");
                    var profile=Card(profileLabel,"Lokálny profil WOLF. Voliteľná synchronizácia záložiek cez cloudový priečinok.");
                    LinkButton(profile,"Používateľské profily",()=>OpenTool(ShowProfiles));
                    LinkButton(profile,"WOLF Sync – šifrovaný export a import",()=>OpenTool(ShowWolfSync));LinkButton(profile,"Automatická synchronizácia záložiek",()=>OpenTool(ShowAutoSync));
                    LinkButton(profile,"Import z Google Chrome",()=>OpenTool(ShowChromeImport));break;
                case "Heslá a automatické vypĺňanie":
                    Heading(section,"Nastavenia uložených hesiel a formulárov v aktuálnom profile.");
                    var passwords=Card("Heslá a formuláre","Spravuje ich WebView2; nejde o synchronizáciu s Google účtom.");
                    LinkButton(passwords,"Správca hesiel WOLF (beta)",()=>OpenTool(ShowPasswordVault));LinkButton(passwords,"Nastavenia hesiel",()=>OpenTool(ShowPasswordSettings));LinkButton(passwords,"Prenos hesiel z Chrome",()=>OpenTool(ShowPasswordTransfer));break;
                case "Súkromie a zabezpečenie":
                    Heading(section,"Ochrana pred sledovaním, história a údaje stránok.");
                    var privacy=Card("Ochrana súkromia");
                    Option(privacy,"Ukladať históriu návštev",preferences.RecordHistory,v=>preferences=preferences with{RecordHistory=v});
                    Option(privacy,"Prísna ochrana pred sledovaním",preferences.StrictTracking,v=>{preferences=preferences with{StrictTracking=v};foreach(var t in tabs.Where(x=>x.Initialized))ApplyPrivacy(t.Web.CoreWebView2);});
                    Option(privacy,"Experimentálny filter reklamných domén",preferences.BlockAds,v=>{if(v!=preferences.BlockAds)ToggleAds();});
                    LinkButton(privacy,"Vymazať históriu",()=>{if(MessageBox.Show(this,"Vymazať históriu WOLF? Cookies a cache zostanú.","História",MessageBoxButton.YesNo)==MessageBoxResult.Yes){history.Clear();Save("history.json",history);}});
                    LinkButton(privacy,"Cookies, cache a ďalšie nastavenia",()=>OpenTool(ShowPrivacySettings));break;
                case "Výkon":
                    Heading(section,"Správa pamäte pri neaktívnych kartách.");
                    var perf=Card("Úspora pamäte","Pozastaví vhodné skryté tiché karty po 5 minútach. Môže ovplyvniť prácu na pozadí.");
                    Option(perf,"Zapnúť úsporu pamäte",preferences.MemorySaver,v=>{preferences=preferences with{MemorySaver=v};if(!v&&!EnergySaverActive())foreach(var t in tabs.Where(x=>x.Initialized))try{t.Web.CoreWebView2.Resume();}catch{};});Option(perf,"Úspora energie pri napájaní z batérie",preferences.EnergySaver,SetEnergySaver);break;
                case "Vzhľad":
                    Heading(section,"WOLF EDITION – čierna, antracitová a neónová zelená.");
                    var appearance=Card("Panel nástrojov");
                    Option(appearance,"Zobraziť lištu záložiek",preferences.BookmarksBar,v=>{preferences=preferences with{BookmarksBar=v};RefreshBookmarksBar();});
                    LinkButton(appearance,"Prispôsobiť domovskú stránku",()=>OpenTool(ShowHomeSettings));break;
                case "Vyhľadávač":
                    Heading(section,"Vyber vyhľadávač používaný v adresnom riadku.");
                    var engine=Card("Predvolený vyhľadávač");
                    var combo=new ComboBox{ItemsSource=new[]{"Google","Bing","DuckDuckGo"},SelectedItem=preferences.HomeSearch,Width=220,HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(0,12,0,0)};
                    combo.SelectionChanged+=(_,_)=>{if(combo.SelectedItem is string value){preferences=preferences with{HomeSearch=value};Save("settings.json",preferences);}};engine.Children.Add(combo);break;
                case "Predvolený prehliadač":
                    Heading(section,"Nastav WOLF ako predvolený prehliadač vo Windows.");
                    LinkButton(Card("Predvolený prehliadač"),"Nastaviť vo Windows",()=>OpenTool(RegisterDefaultBrowser));break;
                case "Pri spustení":
                    Heading(section,"Vyber, čo WOLF otvorí po spustení.");
                    Option(Card("Obnovenie relácie"),"Obnoviť naposledy otvorené karty",preferences.RestoreTabs,v=>{preferences=preferences with{RestoreTabs=v};if(!v)try{File.Delete(Path.Combine(folder,"session.json"));}catch{};});break;
                case "Jazyk":
                    Heading(section,"Jazyk rozhrania prehliadača.");
                    Card("Slovenčina","Rozhranie WOLF je zatiaľ iba v slovenčine. Zmena jazyka webových stránok závisí od jednotlivých webov.");
                    LinkButton(Card("WOLF Preklad","Predvolený cieľový jazyk a pravidlá pre verejné stránky."),"Nastavenia prekladu",()=>OpenTool(ShowTranslatePreferences));break;
                case "Stiahnuté súbory":
                    Heading(section,"Prehľad sťahovaní aktuálneho okna.");
                    LinkButton(Card("Správca sťahovaní"),"Zobraziť stiahnuté súbory",()=>OpenTool(ShowDownloads));break;
                case "Systém":
                    Heading(section,"Informácie o technológii prehliadača.");
                    Card("Microsoft Edge WebView2","WOLF používa WPF a WebView2. Nastavenia grafického zrýchlenia zatiaľ nie sú samostatne dostupné.");break;
                case "Obnoviť nastavenia":
                    Heading(section,"Obnov základné nastavenia WOLF bez odstránenia záložiek, hesiel alebo cookies.");
                    LinkButton(Card("Obnoviť predvolené nastavenia"),"Obnoviť nastavenia",()=>{if(MessageBox.Show(this,"Obnoviť predvolené nastavenia aktuálneho profilu?","WOLF",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;preferences=new Preferences();Save("settings.json",preferences);foreach(var t in tabs.Where(x=>x.Initialized)){var c=t.Web.CoreWebView2;c.Profile.IsPasswordAutosaveEnabled=preferences.SavePasswords;c.Profile.IsGeneralAutofillEnabled=preferences.Autofill;ApplyPrivacy(c);try{c.Resume();}catch{}}RefreshBookmarksBar();ShowPage(section);});break;
                case "Rozšírenia":
                    Heading(section,"Správa lokálnych rozšírení WebView2.");
                    LinkButton(Card("Rozšírenia","Podpora Chrome Web Store nie je plne implementovaná."),"Spravovať rozšírenia",()=>OpenTool(()=>_=ShowExtensions()));break;
                case "Klávesové skratky":
                    Heading(section,"Ovládanie v štýle Chrome.");
                    LinkButton(Card("Prehľad skratiek"),"Zobraziť klávesové skratky",()=>OpenTool(ShowShortcuts));break;
                case "O prehliadači":
                    var aboutTitle=Detail("O prehliadači WOLF",17);aboutTitle.Foreground=White;aboutTitle.Margin=new Thickness(0,0,0,16);page.Children.Add(aboutTitle);
                    var about=new StackPanel();
                    page.Children.Add(new Border{Background=Surface,CornerRadius=new CornerRadius(10),Margin=new Thickness(0,0,0,30),Child=about});
                    void Rule(){about.Children.Add(new Border{Height=1,Background=B("#353B3F")});}
                    var identity=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(20,16,20,16)};
                    identity.Children.Add(WolfMark(32));var name=Detail("WOLF Browser",22);name.Foreground=White;name.VerticalAlignment=VerticalAlignment.Center;name.Margin=new Thickness(12,0,0,0);identity.Children.Add(name);about.Children.Add(identity);Rule();
                    var updatePanel=new DockPanel{LastChildFill=true,Margin=new Thickness(20,14,20,14)};
                    var stateIcon=new ContentControl{Width=24,VerticalAlignment=VerticalAlignment.Top,Margin=new Thickness(0,3,12,0)};
                    DockPanel.SetDock(stateIcon,Dock.Left);updatePanel.Children.Add(stateIcon);
                    var updateText=new StackPanel();updatePanel.Children.Add(updateText);
                    var status=Detail(updateState,15);status.Foreground=White;status.Margin=new Thickness(0,0,0,4);updateText.Children.Add(status);
                    var ver=Detail($"Verzia {InstalledVersion} (verejná beta) (64-bitová)",13);ver.Foreground=Muted;updateText.Children.Add(ver);
                    var check=SettingsAction("Skontrolovať aktualizácie",()=>_=CheckForUpdates(true));check.FontSize=13;check.MinHeight=32;check.Padding=new Thickness(12,5,12,5);check.HorizontalAlignment=HorizontalAlignment.Left;updateText.Children.Add(check);
                    var restart=SettingsAction("Aktualizovať a znova spustiť",()=>_=InstallStagedUpdate(this));restart.FontSize=13;restart.MinHeight=34;restart.Padding=new Thickness(12,5,12,5);restart.HorizontalAlignment=HorizontalAlignment.Left;updateText.Children.Add(restart);
                    var automatic=new CheckBox{Content=new TextBlock{Text="Automaticky inštalovať pri zatvorení",TextWrapping=TextWrapping.Wrap},Foreground=White,FontSize=14,IsChecked=AutoInstallEnabled(),Margin=new Thickness(0,12,0,6)};automatic.Click+=(_,_)=>{SetAutoInstallEnabled(automatic.IsChecked==true);automatic.IsChecked=AutoInstallEnabled();};updateText.Children.Add(automatic);
                    var atExit=SettingsAction("Aktualizovať pri zatvorení (iba raz)",ScheduleUpdateOnExit);atExit.MinHeight=32;atExit.FontSize=13;atExit.HorizontalAlignment=HorizontalAlignment.Left;updateText.Children.Add(atExit);
                    var progress=new ProgressBar{Height=3,IsIndeterminate=true,Foreground=Green,Background=Hover,Margin=new Thickness(0,10,0,0)};updateText.Children.Add(progress);
                    about.Children.Add(updatePanel);Rule();
                    refreshAbout=()=>{
                        status.Text=updateState;
                        bool busy=checkingUpdates||installingUpdate;
                        bool error=updateState.Contains("nepodarila",StringComparison.OrdinalIgnoreCase);
                        bool current=updateState=="WOLF Browser je aktuálny."||updateState==updateCompletion;
                        stateIcon.Content=MenuIcon(busy?"sync":error?"info":current?"shield":stagedInstaller!=null?"download":"info",error?B("#FFAD80"):current||stagedInstaller!=null?Green:Muted,21);
                        check.IsEnabled=!busy;restart.Visibility=stagedInstaller!=null?Visibility.Visible:Visibility.Collapsed;restart.IsEnabled=!busy;automatic.IsChecked=AutoInstallEnabled();automatic.IsEnabled=!installingUpdate;atExit.Visibility=stagedInstaller!=null&&!ShouldInstallOnExit()?Visibility.Visible:Visibility.Collapsed;atExit.IsEnabled=!busy;progress.Visibility=busy?Visibility.Visible:Visibility.Collapsed;
                    };
                    refreshAbout();
                    void AboutLink(string label,Action action,bool external=false){
                        var line=new DockPanel{LastChildFill=true};var arrow=MenuIcon(external?"globe":"info",Muted,16);DockPanel.SetDock(arrow,Dock.Right);line.Children.Add(arrow);
                        line.Children.Add(new TextBlock{Text=label,Foreground=White,FontSize=14,VerticalAlignment=VerticalAlignment.Center});
                        var button=new Button{Content=line,Background=Brushes.Transparent,Foreground=White,BorderThickness=new Thickness(0),Padding=new Thickness(20,12,20,12),HorizontalContentAlignment=HorizontalAlignment.Stretch,Template=SettingsButtonTemplate(),Cursor=System.Windows.Input.Cursors.Hand};button.Click+=(_,_)=>action();about.Children.Add(button);
                    }
                    AboutLink("Pomoc s prehliadačom WOLF",()=>_=AddTab("https://github.com/ptgamingsk/wolf-browser#readme"),true);Rule();
                    AboutLink("Nahlásiť problém",()=>_=AddTab("https://github.com/ptgamingsk/wolf-browser/issues"),true);Rule();
                    AboutLink("Nastavenia ochrany súkromia",()=>ShowPage("Súkromie a zabezpečenie"));Rule();
                    AboutLink("Poznámky k vydaniam",()=>_=AddTab(ReleaseRoot),true);
                    var copyright=new StackPanel();
                    copyright.Children.Add(Detail("WOLF Browser • PTGamingSK WOLF EDITION",15));
                    copyright.Children.Add(Detail("© 2026 PTGamingSK. Verejná testovacia verzia.",13));
                    var technology=Detail("WOLF Browser používa Microsoft Edge WebView2 a WPF. Prehliadač zatiaľ neprešiel bezpečnostným auditom.",13);technology.Foreground=Muted;technology.Margin=new Thickness(0,9,0,0);copyright.Children.Add(technology);
                    var updateNote=Detail("WOLF kontroluje a sťahuje aktualizácie na pozadí. Po jednorazovom povolení automatickej inštalácie sa pripravené vydanie nainštaluje pri zatvorení posledného bežného okna, ak neprebieha sťahovanie. Inštalátor zatiaľ nie je digitálne podpísaný; Windows môže vyžiadať potvrdenie.",13);updateNote.Foreground=Muted;updateNote.Margin=new Thickness(0,8,0,0);copyright.Children.Add(updateNote);
                    page.Children.Add(new Border{Background=Surface,CornerRadius=new CornerRadius(10),Padding=new Thickness(20,16,20,16),Child=copyright});
                    if(stagedInstaller==null&&!checkingUpdates&&!installingUpdate)_=CheckForUpdates(true);break;
            }
            FillNav();
        }
        void FillNav(){
            nav.Children.Clear();
            foreach(var section in sections.Where(x=>string.IsNullOrWhiteSpace(search.Text)||x.Contains(search.Text.Trim(),StringComparison.CurrentCultureIgnoreCase))){
                bool current=section==selected;
                var label=new DockPanel{LastChildFill=true};var icon=MenuIcon(SettingsIcon(section),current?B("#A2FF80"):Muted,20);icon.Margin=new Thickness(0,0,12,0);DockPanel.SetDock(icon,Dock.Left);label.Children.Add(icon);label.Children.Add(new TextBlock{Text=section,TextWrapping=TextWrapping.Wrap,FontWeight=current?FontWeights.SemiBold:FontWeights.Normal,VerticalAlignment=VerticalAlignment.Center});
                var b=new Button{Content=label,Foreground=current?B("#A2FF80"):White,Background=current?B("#293E2B"):Bar,BorderThickness=new Thickness(0),Padding=new Thickness(12,10,12,10),MinHeight=44,HorizontalContentAlignment=HorizontalAlignment.Left,Margin=new Thickness(0,2,0,2),FontSize=16,Cursor=System.Windows.Input.Cursors.Hand,Template=SettingsButtonTemplate(current)};
                string target=section;b.Click+=(_,_)=>ShowPage(target);nav.Children.Add(b);
            }
        }
        search.TextChanged+=(_,_)=>FillNav();
        void Refresh()=>refreshAbout?.Invoke();
        UpdateStateChanged+=Refresh;t.SettingsCleanup=()=>UpdateStateChanged-=Refresh;t.SettingsSelect=ShowPage;
        ShowPage(selected);RefreshTabVisibility();
    }
}
