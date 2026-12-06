using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace WolfBrowser;
internal sealed partial class Browser
{
    static bool IsSettingsAddress(string? value)=>string.Equals(value?.Trim().TrimEnd('/'),"wolf://settings",StringComparison.OrdinalIgnoreCase);
    void RemoveSettings(Tab t){if(t.SettingsPanel==null)return;t.SettingsCleanup?.Invoke();content.Children.Remove(t.SettingsPanel);t.SettingsPanel=null;t.SettingsSelect=null;t.SettingsCleanup=null;}
    void ShowSettings()=>ShowSettingsSection("Ty a WOLF");
    void ShowSettingsSection(string initial)
    {
        if(privateMode||closing)return;
        var existing=tabs.FirstOrDefault(x=>!x.Closed&&x.SettingsPanel!=null);
        if(existing!=null){Select(existing);existing.SettingsSelect?.Invoke(initial);existing.Header.BringIntoView();return;}
        _=OpenSettingsTab(initial);
    }
    async Task OpenSettingsTab(string initial)
    {
        var creation=AddTab("wolf://settings");
        var t=active;
        if(t?.SettingsPanel!=null)t.SettingsSelect?.Invoke(initial);
        await creation;
    }
    void AttachSettings(Tab t,string initial)
    {
        var root=new Grid{Background=Ink};t.SettingsPanel=root;content.Children.Add(root);t.Title.Text="Nastavenia";t.Header.ToolTip="wolf://settings";
        root.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        root.RowDefinitions.Add(new RowDefinition{Height=new GridLength(1,GridUnitType.Star)});
        root.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(245)});
        root.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
        var header=new DockPanel{Background=Bar,LastChildFill=true,Margin=new Thickness(0,0,0,1)};
        var brand=new TextBlock{Text="🐺  Nastavenia",FontSize=22,Foreground=Green,FontWeight=FontWeights.SemiBold,Margin=new Thickness(22,16,24,16),VerticalAlignment=VerticalAlignment.Center};
        DockPanel.SetDock(brand,Dock.Left);header.Children.Add(brand);
        var search=new TextBox{Background=Surface,Foreground=White,CaretBrush=White,BorderBrush=Hover,Padding=new Thickness(12,9,12,9),Margin=new Thickness(10,12,24,12),FontSize=14,ToolTip="Vyhľadať sekciu nastavení"};header.Children.Add(search);
        Grid.SetColumnSpan(header,2);root.Children.Add(header);
        var nav=new StackPanel{Margin=new Thickness(10,12,10,12)};
        var navScroll=new ScrollViewer{Content=nav,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Background=Bar};Grid.SetRow(navScroll,1);root.Children.Add(navScroll);
        var page=new StackPanel{Margin=new Thickness(30,22,30,30),MaxWidth=820};
        var scroll=new ScrollViewer{Content=page,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};Grid.SetRow(scroll,1);Grid.SetColumn(scroll,1);root.Children.Add(scroll);
        var sections=new[]{"Ty a WOLF","Heslá a automatické vypĺňanie","Súkromie a zabezpečenie","Výkon","Vzhľad","Vyhľadávač","Predvolený prehliadač","Pri spustení","Jazyk","Stiahnuté súbory","Systém","Obnoviť nastavenia","Rozšírenia","Klávesové skratky","O prehliadači"};
        string selected=sections.Contains(initial)?initial:sections[0];
        Action? refreshAbout=null;
        void OpenTool(Action action){Dispatcher.BeginInvoke(action);}
        void Heading(string text,string description){var title=Detail(text,26);title.Foreground=White;title.Margin=new Thickness(0,0,0,8);page.Children.Add(title);var desc=Detail(description,14);desc.Foreground=Muted;desc.Margin=new Thickness(0,0,0,20);page.Children.Add(desc);}
        StackPanel Card(string title,string? desc=null){var s=new StackPanel();var h=Detail(title,17);h.Foreground=White;h.Margin=new Thickness(0,0,0,8);s.Children.Add(h);if(desc!=null){var t=Detail(desc,13);t.Foreground=Muted;s.Children.Add(t);}page.Children.Add(new Border{Background=Surface,CornerRadius=new CornerRadius(12),Padding=new Thickness(18),Margin=new Thickness(0,0,0,12),Child=s});return s;}
        void LinkButton(StackPanel s,string label,Action action){var b=ActionButton(label,action,Math.Min(360,Math.Max(220,label.Length*8+32)));b.Margin=new Thickness(0,7,0,3);s.Children.Add(b);}
        void Option(StackPanel s,string label,bool value,Action<bool> apply){var cb=new CheckBox{Content=label,IsChecked=value,Foreground=White,FontSize=14,Margin=new Thickness(0,8,0,8)};cb.Click+=(_,_)=>{apply(cb.IsChecked==true);Save("settings.json",preferences);};s.Children.Add(cb);}
        void ShowPage(string section)
        {
            refreshAbout=null;selected=section;page.Children.Clear();scroll.ScrollToTop();
            switch(section){
                case "Ty a WOLF":
                    Heading(section,"Spravuj svoj profil a prenášaj údaje medzi zariadeniami.");
                    var profile=Card(profileLabel,"Lokálny profil WOLF. Automatická cloudová synchronizácia zatiaľ nie je dostupná.");
                    LinkButton(profile,"Používateľské profily",()=>OpenTool(ShowProfiles));
                    LinkButton(profile,"WOLF Sync – šifrovaný export a import",()=>OpenTool(ShowWolfSync));
                    LinkButton(profile,"Import z Google Chrome",()=>OpenTool(ShowChromeImport));break;
                case "Heslá a automatické vypĺňanie":
                    Heading(section,"Nastavenia uložených hesiel a formulárov v aktuálnom profile.");
                    var passwords=Card("Heslá a formuláre","Spravuje ich WebView2; nejde o synchronizáciu s Google účtom.");
                    LinkButton(passwords,"Nastavenia hesiel",()=>OpenTool(ShowPasswordSettings));LinkButton(passwords,"Prenos hesiel z Chrome",()=>OpenTool(ShowPasswordTransfer));break;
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
                    Option(perf,"Zapnúť úsporu pamäte",preferences.MemorySaver,v=>{preferences=preferences with{MemorySaver=v};if(!v)foreach(var t in tabs.Where(x=>x.Initialized))try{t.Web.CoreWebView2.Resume();}catch{};});break;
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
                    Card("Slovenčina","Rozhranie WOLF je zatiaľ iba v slovenčine. Zmena jazyka webových stránok závisí od jednotlivých webov.");break;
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
                    Heading(section,"WOLF Browser • PTGamingSK WOLF EDITION");
                    var about=Card($"WOLF Browser {InstalledVersion}","Windows x64 • verejná beta • Microsoft Edge WebView2");
                    var status=Detail(updateState,15);status.Foreground=Green;status.Margin=new Thickness(0,12,0,8);about.Children.Add(status);
                    var check=ActionButton("Skontrolovať aktualizácie",()=>_=CheckForUpdates(true),260);about.Children.Add(check);
                    var restart=ActionButton("Aktualizovať a znova spustiť",()=>_=InstallStagedUpdate(this),285);about.Children.Add(restart);
                    refreshAbout=()=>{status.Text=updateState;check.IsEnabled=!checkingUpdates&&!installingUpdate;restart.Visibility=stagedInstaller!=null?Visibility.Visible:Visibility.Collapsed;restart.IsEnabled=!checkingUpdates&&!installingUpdate;};
                    refreshAbout();
                    var info=Card("Automatické aktualizácie","WOLF kontroluje nové vydania každých 30 minút a sťahuje overený inštalátor na pozadí. Po kliknutí na reštart vyžaduje potvrdenie, keďže inštalátor zatiaľ nie je digitálne podpísaný.");
                    LinkButton(info,"Poznámky k vydaniam",()=>Process.Start(new ProcessStartInfo(ReleaseRoot){UseShellExecute=true}));
                    Card("O projekte","WOLF Browser je testovací prehliadač PTGamingSK. Zatiaľ nie je bezpečnostne auditovaný.");
                    if(stagedInstaller==null&&!checkingUpdates&&!installingUpdate)_=CheckForUpdates(true);break;
            }
            FillNav();
        }
        void FillNav(){
            nav.Children.Clear();
            foreach(var section in sections.Where(x=>string.IsNullOrWhiteSpace(search.Text)||x.Contains(search.Text.Trim(),StringComparison.CurrentCultureIgnoreCase))){
                var b=new Button{Content=section,Foreground=section==selected?Green:White,Background=section==selected?Hover:Bar,BorderThickness=new Thickness(0),Padding=new Thickness(12,9,12,9),HorizontalContentAlignment=HorizontalAlignment.Left,Margin=new Thickness(0,2,0,2),FontSize=13};
                string target=section;b.Click+=(_,_)=>ShowPage(target);nav.Children.Add(b);
            }
        }
        search.TextChanged+=(_,_)=>FillNav();
        void Refresh()=>refreshAbout?.Invoke();
        UpdateStateChanged+=Refresh;t.SettingsCleanup=()=>UpdateStateChanged-=Refresh;t.SettingsSelect=ShowPage;
        ShowPage(selected);RefreshTabVisibility();
    }
}
