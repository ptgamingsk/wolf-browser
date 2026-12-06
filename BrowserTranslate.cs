using Microsoft.Web.WebView2.Core;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace WolfBrowser;
internal sealed partial class Browser
{
    Button? translateButton;
    Popup? translatePopup;
    sealed record TranslatePrefs(string Target,List<string> NeverLanguages,List<string> NeverSites);
    TranslatePrefs ReadTranslatePrefs(){
        var p=Read("translate.json",new TranslatePrefs("sk",new(),new()));
        return new TranslatePrefs(TranslateLanguages.Any(x=>x.Code==p.Target&&x.Code!="auto")?p.Target:"sk",p.NeverLanguages??new(),p.NeverSites??new());
    }
    static bool IsTranslateProxy(string? address)=>Uri.TryCreate(address,UriKind.Absolute,out var u)&&u.Scheme=="https"&&(u.Host=="translate.google.com"||u.Host.EndsWith(".translate.goog",StringComparison.OrdinalIgnoreCase));
    void AttachTranslateContextMenu(Tab tab,CoreWebView2 core)
    {
        if(privateMode)return;
        var item=core.Environment.CreateContextMenuItem("Preložiť",null,CoreWebView2ContextMenuItemKind.Command);
        string? page=null;
        item.CustomItemSelected+=(_,_)=>Dispatcher.BeginInvoke(new Action(()=>{if(!closing&&!tab.Closed&&active==tab&&tab.PendingUrl==page)TranslatePublicPage();}));
        core.ContextMenuRequested+=(_,e)=>{
            if(tab.Closed||active!=tab||!Allowed(tab.PendingUrl)||e.ContextMenuTarget.Kind!=CoreWebView2ContextMenuTargetKind.Page)return;
            page=tab.PendingUrl;e.MenuItems.Add(item);
        };
        core.NavigationStarting+=(_,e)=>{if(!IsTranslateProxy(e.Uri)){tab.TranslateOriginal=null;tab.TranslateOriginalLanguage=null;tab.TranslateResultLanguage=null;}};
    }
    void ShowTranslatePreferences()
    {
        var p=ReadTranslatePrefs();
        var d=Dialog("Nastavenia prekladu | WOLF",520,460);var stack=new StackPanel{Margin=new Thickness(22)};d.Content=new ScrollViewer{Content=stack,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        stack.Children.Add(Detail("WOLF Preklad",23));stack.Children.Add(Detail("Predvolený jazyk prekladu",13));
        var target=new ComboBox{ItemsSource=TranslateLanguages.Where(x=>x.Code!="auto").Select(x=>x.Label).ToArray(),SelectedItem=TranslateLabel(p.Target),Margin=new Thickness(0,8,0,14)};stack.Children.Add(target);
        stack.Children.Add(Detail("Blokované jazyky: "+(p.NeverLanguages.Count==0?"žiadne":string.Join(", ",p.NeverLanguages.Select(TranslateLabel))),13));
        stack.Children.Add(Detail("Blokované weby: "+(p.NeverSites.Count==0?"žiadne":string.Join(", ",p.NeverSites)),13));
        stack.Children.Add(Detail("Preklad využíva Google Translate. Odoslanie verejnej adresy vyžaduje potvrdenie; automatické odosielanie stránok nie je zapnuté.",13));
        stack.Children.Add(SettingsAction("Uložiť jazyk",()=>{var chosen=TranslateLanguages.FirstOrDefault(x=>x.Label==(target.SelectedItem as string));if(chosen.Code!=null)Save("translate.json",p with{Target=chosen.Code});d.Close();}));
        stack.Children.Add(SettingsAction("Vymazať pravidlá blokovania",()=>{Save("translate.json",p with{NeverLanguages=new(),NeverSites=new()});d.Close();}));d.ShowDialog();
    }
    static readonly (string Code,string Label)[] TranslateLanguages={
        ("auto","Rozpoznať jazyk"),("sk","slovenčina"),("cs","čeština"),("en","angličtina"),("de","nemčina"),
        ("pl","poľština"),("hu","maďarčina"),("fr","francúzština"),("es","španielčina"),("it","taliančina"),
        ("uk","ukrajinčina"),("ru","ruština"),("nl","holandčina"),("pt","portugalčina"),("ro","rumunčina"),
        ("hr","chorvátčina"),("tr","turečtina"),("ja","japončina"),("ko","kórejčina"),("zh-CN","čínština")
    };
    static string TranslateLabel(string code)=>TranslateLanguages.FirstOrDefault(x=>x.Code==code).Label??"Rozpoznať jazyk";
    async void TranslatePublicPage()
    {
        if(privateMode||closing)return;
        if(translatePopup?.IsOpen==true){translatePopup.IsOpen=false;return;}
        var tab=active;
        if(tab==null||tab.IsHome||tab.SettingsPanel!=null||!Allowed(tab.PendingUrl)||!Uri.TryCreate(tab.PendingUrl,UriKind.Absolute,out var uri)){MessageBox.Show(this,"Najprv otvor verejnú webovú stránku.","WOLF Preklad");return;}
        if(!string.IsNullOrEmpty(uri.UserInfo)||uri.IsLoopback){MessageBox.Show(this,"Lokálne adresy sa neprekladajú.","WOLF Preklad");return;}
        var prefs=ReadTranslatePrefs();
        string translateTarget=prefs.Target;
        bool translated=tab.TranslateOriginal!=null&&IsTranslateProxy(tab.PendingUrl);
        string current=tab.PendingUrl!,original=translated?tab.TranslateOriginal!:current;
        if(!Uri.TryCreate(original,UriKind.Absolute,out var originalUri))return;
        string url=originalUri.GetLeftPart(UriPartial.Path),siteHost=originalUri.IdnHost;
        string source=translated?tab.TranslateOriginalLanguage??"auto":"auto";
        if(translated&&tab.TranslateResultLanguage!=null)translateTarget=tab.TranslateResultLanguage;
        bool sourceChosen=false;
        if(fullScreen)ToggleFullScreen();
        var anchor=translateButton??menuButton;
        var popup=new Popup{PlacementTarget=anchor,Placement=PlacementMode.Bottom,HorizontalOffset=-235,VerticalOffset=3,AllowsTransparency=true,StaysOpen=false,PopupAnimation=PopupAnimation.None};
        translatePopup=popup;
        var body=new StackPanel{Width=322};
        var layers=new Grid{Width=324};
        var panel=new Border{Background=B("#202124"),BorderBrush=B("#414347"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(8),ClipToBounds=true,Child=body,VerticalAlignment=VerticalAlignment.Top};
        layers.Children.Add(panel);
        var optionsList=new StackPanel{Margin=new Thickness(0,4,0,4)};
        var optionsPanel=new Border{Width=262,Background=B("#292B2D"),BorderBrush=B("#414347"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(7),VerticalAlignment=VerticalAlignment.Top,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,35,12,0),Child=optionsList,Visibility=Visibility.Collapsed};
        layers.Children.Add(optionsPanel);popup.Child=layers;
        Button Flat(object caption,Action action,string tip="",double? width=null)
        {
            var b=new Button{Content=caption,Foreground=White,Background=Brushes.Transparent,BorderThickness=new Thickness(0),Padding=new Thickness(10,8,10,8),FontSize=13,Cursor=Cursors.Hand,ToolTip=tip,MinHeight=32,HorizontalContentAlignment=HorizontalAlignment.Center};
            if(width.HasValue)b.Width=width.Value;
            var border=new FrameworkElementFactory(typeof(Border));border.SetBinding(Border.BackgroundProperty,new System.Windows.Data.Binding("Background"){RelativeSource=new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent)});border.SetValue(Border.CornerRadiusProperty,new CornerRadius(4));border.SetBinding(Border.PaddingProperty,new System.Windows.Data.Binding("Padding"){RelativeSource=new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent)});var presenter=new FrameworkElementFactory(typeof(ContentPresenter));presenter.SetValue(FrameworkElement.HorizontalAlignmentProperty,HorizontalAlignment.Center);presenter.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);border.AppendChild(presenter);
            var template=new ControlTemplate(typeof(Button)){VisualTree=border};var hover=new Trigger{Property=UIElement.IsMouseOverProperty,Value=true};hover.Setters.Add(new Setter(Control.BackgroundProperty,Hover));template.Triggers.Add(hover);b.Template=template;b.Click+=(_,_)=>action();return b;
        }
        var header=new Grid{Margin=new Thickness(8,0,6,0)};
        header.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});header.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});header.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});header.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
        var first=new StackPanel();var second=new StackPanel();var middle=new StackPanel();
        var sourceText=new TextBlock{Text=TranslateLabel(source),TextTrimming=TextTrimming.CharacterEllipsis,FontWeight=FontWeights.SemiBold};
        var targetText=new TextBlock{Text=TranslateLabel(translateTarget),TextTrimming=TextTrimming.CharacterEllipsis,FontWeight=FontWeights.SemiBold};
        var sourceTab=Flat(sourceText,()=>{if(translated){popup.IsOpen=false;if(!closing&&!tab.Closed&&active==tab&&tab.PendingUrl==current)NavigateTab(tab,original);}else Normal();},"Pôvodný jazyk / návrat na originál");sourceTab.Foreground=translated?White:Green;first.Children.Add(sourceTab);first.Children.Add(new Border{Height=2,Background=translated?Brushes.Transparent:Green});
        var targetTab=Flat(targetText,StartTranslation,"Preložiť do zvoleného jazyka");targetTab.Foreground=translated?Green:White;second.Children.Add(targetTab);second.Children.Add(new Border{Height=2,Background=translated?Green:Brushes.Transparent});
        header.Children.Add(first);Grid.SetColumn(second,1);header.Children.Add(second);
        var more=Flat("⋮",ShowOptions,"Možnosti prekladu",36);Grid.SetColumn(more,2);header.Children.Add(more);
        var close=Flat("×",()=>popup.IsOpen=false,"Zavrieť",32);Grid.SetColumn(close,3);header.Children.Add(close);body.Children.Add(header);
        body.Children.Add(middle);
        body.Children.Add(new Border{Height=1,Background=B("#41474B")});
        var footer=new Border{Background=B("#282C30"),Padding=new Thickness(14,9,14,9),Child=new TextBlock{Text="WOLF Preklad • Google Translate",Foreground=Muted,FontSize=12}};body.Children.Add(footer);
        void Row(string caption,Action action)
        {
            var line=new DockPanel{LastChildFill=true};var chevron=new TextBlock{Text="›",Foreground=Muted,FontSize=15,Margin=new Thickness(10,0,2,0),VerticalAlignment=VerticalAlignment.Center};DockPanel.SetDock(chevron,Dock.Right);line.Children.Add(chevron);line.Children.Add(new TextBlock{Text=caption,TextWrapping=TextWrapping.Wrap,VerticalAlignment=VerticalAlignment.Center});var button=Flat(line,action);button.HorizontalContentAlignment=HorizontalAlignment.Stretch;line.Width=282;middle.Children.Add(button);
        }
        void Normal(){optionsPanel.Visibility=Visibility.Collapsed;middle.Children.Clear();Row("Vyberte jazyk, do ktorého chcete prekladať",()=>ShowChoices(false));}
        void ShowChoices(bool originalLanguage)
        {
            optionsPanel.Visibility=Visibility.Collapsed;middle.Children.Clear();Row("Späť",Normal);
            var list=new StackPanel();
            foreach(var language in TranslateLanguages.Where(x=>originalLanguage||x.Code!="auto")){
                var choice=Flat(language.Label,()=>{if(originalLanguage){source=language.Code;sourceChosen=true;sourceText.Text=language.Label;}else{translateTarget=language.Code;targetText.Text=language.Label;prefs=prefs with{Target=translateTarget};Save("translate.json",prefs);}Normal();});choice.Foreground=(originalLanguage?source:translateTarget)==language.Code?Green:White;list.Children.Add(choice);
            }
            middle.Children.Add(new ScrollViewer{Content=list,MaxHeight=280,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        }
        void ShowOptions(){
            if(optionsPanel.Visibility==Visibility.Visible){optionsPanel.Visibility=Visibility.Collapsed;return;}
            optionsList.Children.Clear();
            void Option(string caption,bool checkedValue,Action action){
                var row=new DockPanel{Width=232,LastChildFill=true};
                var check=new TextBlock{Text=checkedValue?"✓":"",Foreground=Green,Width=20,VerticalAlignment=VerticalAlignment.Center};
                DockPanel.SetDock(check,Dock.Left);row.Children.Add(check);
                row.Children.Add(new TextBlock{Text=caption,Foreground=White,FontSize=12,TextWrapping=TextWrapping.Wrap,VerticalAlignment=VerticalAlignment.Center});
                var button=Flat(row,()=>{optionsPanel.Visibility=Visibility.Collapsed;action();});button.Padding=new Thickness(10,6,10,6);button.MinHeight=29;optionsList.Children.Add(button);
            }
            if(source!="auto")Option("Jazyk "+TranslateLabel(source)+" nikdy neprekladať",prefs.NeverLanguages.Contains(source),()=>{var items=prefs.NeverLanguages.ToList();if(!items.Remove(source))items.Add(source);prefs=prefs with{NeverLanguages=items};Save("translate.json",prefs);});
            Option("Tento web nikdy neprekladať",prefs.NeverSites.Contains(siteHost),()=>{var items=prefs.NeverSites.ToList();if(!items.Remove(siteHost))items.Add(siteHost);prefs=prefs with{NeverSites=items};Save("translate.json",prefs);});
            Option("Stránka nie je v jazyku "+TranslateLabel(source),false,()=>ShowChoices(true));
            Option("Otvoriť nastavenia jazykov",false,()=>{popup.IsOpen=false;Dispatcher.BeginInvoke(new Action(ShowTranslatePreferences));});
            optionsPanel.Visibility=Visibility.Visible;
        }
        void StartTranslation()
        {
            optionsPanel.Visibility=Visibility.Collapsed;
            if(closing||tab.Closed||active!=tab||tab.PendingUrl!=current){popup.IsOpen=false;return;}
            middle.Children.Clear();
            if(prefs.NeverSites.Contains(siteHost)||prefs.NeverLanguages.Contains(source)){
                middle.Children.Add(new TextBlock{Text="Preklad je pre tento web alebo jazyk vypnutý. Zmeň pravidlo v možnostiach.",Foreground=Muted,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(14,10,14,4)});Row("Možnosti",ShowOptions);return;
            }
            if(source==translateTarget){
                middle.Children.Add(new TextBlock{Text="Vyber odlišný cieľový jazyk.",Foreground=B("#FFB0A3"),TextWrapping=TextWrapping.Wrap,Margin=new Thickness(14,10,14,4)});
                Row("Vybrať jazyk",()=>ShowChoices(false));Row("Späť",Normal);return;
            }
            // Keep the privacy confirmation inside the WOLF popup; no URL is sent before an explicit click.
            sourceChosen=true;
            string selectedSource=source,selectedTarget=translateTarget;
            middle.Children.Add(new TextBlock{Text="Preložiť do: "+TranslateLabel(selectedTarget),Foreground=Green,FontWeight=FontWeights.SemiBold,Margin=new Thickness(14,10,14,4),TextWrapping=TextWrapping.Wrap});
            middle.Children.Add(new TextBlock{Text="Google Translate dostane adresu verejnej stránky bez parametrov a fragmentu. Neprekladaj súkromné stránky ani citlivé údaje. V tejto karte sa otvorí verejná preložená verzia cez Google; na originál sa vrátiš pôvodným jazykom alebo tlačidlom Späť.",Foreground=Muted,FontSize=12,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(14,0,14,6)});
            var actions=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(8,0,8,8)};
            actions.Children.Add(Flat("Zrušiť",Normal,"Neodosielať adresu"));
            var confirm=Flat("Preložiť",()=>{
                if(closing||tab.Closed||active!=tab||tab.PendingUrl!=current){popup.IsOpen=false;return;}
                popup.IsOpen=false;
                tab.TranslateOriginal=original;tab.TranslateOriginalLanguage=selectedSource;tab.TranslateResultLanguage=selectedTarget;
                NavigateTab(tab,"https://translate.google.com/translate?sl="+Uri.EscapeDataString(selectedSource)+"&tl="+Uri.EscapeDataString(selectedTarget)+"&u="+Uri.EscapeDataString(url));
            },"Otvoriť preklad v tejto karte");
            confirm.Foreground=Green;confirm.Background=B("#283B2A");actions.Children.Add(confirm);middle.Children.Add(actions);
        }
        layers.PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Escape){if(optionsPanel.Visibility==Visibility.Visible)optionsPanel.Visibility=Visibility.Collapsed;else popup.IsOpen=false;e.Handled=true;}};
        popup.Closed+=(_,_)=>{if(translatePopup==popup)translatePopup=null;};
        Normal();popup.IsOpen=true;
        // Read only the page-declared language locally. Do not send page content to a third party.
        if(tab.Initialized&&!translated)try{
            var json=await tab.Web.CoreWebView2.ExecuteScriptAsync("document.documentElement.lang || ''");
            var lang=JsonSerializer.Deserialize<string>(json)?.Trim().ToLowerInvariant().Split('-')[0];
            var found=TranslateLanguages.FirstOrDefault(x=>x.Code==lang);
            if(!sourceChosen&&popup.IsOpen&&active==tab&&tab.PendingUrl==current&&found.Code!=null){source=found.Code;sourceText.Text=found.Label;}
        }catch{}
    }
}
