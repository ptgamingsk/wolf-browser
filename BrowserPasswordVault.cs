using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;
using Microsoft.Win32;
using Microsoft.VisualBasic.FileIO;

namespace WolfBrowser;
internal sealed partial class Browser
{
    sealed record VaultEntry(string Site,string User,string Secret,long Revision=0,string ChangeId="",bool Deleted=false);
    sealed record VaultListItem(string Name,string User,VaultEntry Entry);
    static string VaultSiteLabel(string value)=>Uri.TryCreate(value,UriKind.Absolute,out var uri)&&(uri.Scheme=="https"||uri.Scheme=="http")&&!string.IsNullOrEmpty(uri.Host)?uri.Host:value;
    static bool IsPasswordManagerAddress(string? value)=>string.Equals(value?.Trim().TrimEnd('/'),"wolf://password-manager",StringComparison.OrdinalIgnoreCase);
    void ShowPasswordVault()=>ShowPasswordManagerSection("Heslá");
    void ShowPasswordManagerSection(string section)
    {
        if(privateMode||closing)return;
        var existing=tabs.FirstOrDefault(x=>!x.Closed&&IsPasswordManagerAddress(x.InternalAddress));
        if(existing!=null){Select(existing);existing.SettingsSelect?.Invoke(section);return;}
        _=AddTab("wolf://password-manager");
        if(active!=null&&IsPasswordManagerAddress(active.InternalAddress))active.SettingsSelect?.Invoke(section);
    }
    List<VaultEntry> ReadVault()=>ReadVaultRecords().Where(x=>!x.Deleted).ToList();
    List<VaultEntry> ReadVaultRecords()
    {
        string path=Path.Combine(folder,"vault.json");
        if(!File.Exists(path))return new();
        if(new FileInfo(path).Length>32*1024*1024)throw new IOException("Trezor je príliš veľký.");
        var result=JsonSerializer.Deserialize<List<VaultEntry>>(File.ReadAllText(path))??throw new IOException("Neplatný trezor.");
        if(result.Count>20000||result.Any(x=>x==null||x.Site==null||x.User==null||x.Secret==null||x.Revision<0||x.Revision>=long.MaxValue-1)||result.GroupBy(x=>(x.Site,x.User)).Any(g=>g.Count()>1))throw new IOException("Neplatný trezor.");
        return result;
    }
    void WithVaultLock(Action action)
    {
        using var mutex=new System.Threading.Mutex(false,"Local\\WOLF-Vault-"+Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(folder.ToUpperInvariant()))));
        bool held=false;
        try{try{held=mutex.WaitOne(TimeSpan.FromSeconds(10));}catch(System.Threading.AbandonedMutexException){held=true;}
            if(!held)throw new IOException("Trezor práve používa iné okno.");
            action();
        }finally{if(held)mutex.ReleaseMutex();}
    }
    void WriteVaultRecords(List<VaultEntry> records)
    {
        if(records.Count>20000||records.Count(x=>!x.Deleted)>10000)throw new IOException("Limit trezora bol prekročený.");
        var bytes=JsonSerializer.SerializeToUtf8Bytes(records);
        if(bytes.Length>32*1024*1024)throw new IOException("Trezor je príliš veľký.");
        string path=Path.Combine(folder,"vault.json"),temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{File.WriteAllBytes(temp,bytes);File.Move(temp,path,true);}finally{try{File.Delete(temp);}catch{}}
    }
    void ChangeVault(Action<List<VaultEntry>> change)
    {
        WithVaultLock(()=>{
            var previous=ReadVaultRecords().ToDictionary(x=>(x.Site,x.User));
            var active=previous.Values.Where(x=>!x.Deleted).ToList();
            change(active);
            var next=active.ToDictionary(x=>(x.Site,x.User));
            foreach(var pair in previous.ToArray()){
                var old=pair.Value;
                if(old.Deleted||next.ContainsKey(pair.Key))continue;
                previous[pair.Key]=old with{Secret="",Deleted=true,Revision=checked(old.Revision+1),ChangeId=Guid.NewGuid().ToString("N")};
            }
            foreach(var pair in next){
                var item=pair.Value;
                previous.TryGetValue(pair.Key,out var old);
                if(old!=null&&!old.Deleted&&old.Secret==item.Secret)continue;
                previous[pair.Key]=item with{Deleted=false,Revision=checked((old?.Revision??0)+1),ChangeId=Guid.NewGuid().ToString("N")};
            }
            WriteVaultRecords(previous.Values.ToList());
        });
    }
    void AttachPasswordManager(Tab t,string initial)
    {
        var root=new Grid{Background=Ink};t.SettingsPanel=root;t.InternalAddress="wolf://password-manager";content.Children.Add(root);
        t.Title.Text="Správca hesiel WOLF";t.Header.ToolTip=t.InternalAddress;t.DefaultIcon.Child=MenuIcon("key",Green,16);
        root.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(250)});root.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
        root.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});root.RowDefinitions.Add(new RowDefinition{Height=new GridLength(1,GridUnitType.Star)});
        var header=new DockPanel{Background=Bar,LastChildFill=true,Margin=new Thickness(0,0,0,1)};
        var brand=new StackPanel{Orientation=Orientation.Horizontal,Width=250,Margin=new Thickness(18,0,0,0)};brand.Children.Add(MenuIcon("key",Green,22));brand.Children.Add(new TextBlock{Text="Správca hesiel WOLF",Foreground=White,FontSize=20,FontWeight=FontWeights.SemiBold,Margin=new Thickness(12,0,0,0),VerticalAlignment=VerticalAlignment.Center});DockPanel.SetDock(brand,Dock.Left);header.Children.Add(brand);
        var search=new TextBox{Background=Brushes.Transparent,Foreground=White,CaretBrush=White,BorderThickness=new Thickness(0),Padding=new Thickness(34,7,12,7),FontSize=14,ToolTip="Vyhľadať heslá podľa služby alebo mena"};
        var searchWrap=new Grid();searchWrap.Children.Add(search);var magnifier=MenuIcon("search",Muted,17);magnifier.HorizontalAlignment=HorizontalAlignment.Left;magnifier.Margin=new Thickness(12,0,0,0);magnifier.IsHitTestVisible=false;searchWrap.Children.Add(magnifier);
        var hint=new TextBlock{Text="Vyhľadať heslá",Foreground=Muted,Margin=new Thickness(35,0,0,0),VerticalAlignment=VerticalAlignment.Center,IsHitTestVisible=false};searchWrap.Children.Add(hint);header.Children.Add(new Border{Background=Hover,CornerRadius=new CornerRadius(18),Child=searchWrap,MaxWidth=710,Margin=new Thickness(14,10,24,10)});
        Grid.SetColumnSpan(header,2);root.Children.Add(header);
        var nav=new StackPanel{Margin=new Thickness(0,12,8,12)};var navBorder=new Border{Background=Bar,Child=nav};Grid.SetRow(navBorder,1);root.Children.Add(navBorder);
        var page=new StackPanel{Margin=new Thickness(24,22,24,30),MaxWidth=690};
        var scroll=new ScrollViewer{Content=page,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};Grid.SetRow(scroll,1);Grid.SetColumn(scroll,1);root.Children.Add(scroll);
        string selected=initial;var sections=new[]{"Heslá","Skontrolovať","Nastavenia"};
        var buttons=new Dictionary<string,Button>();
        void Label(string text,double size=14,Brush? color=null){var el=Detail(text,size);el.Foreground=color??White;page.Children.Add(el);}
        StackPanel Card(){var panel=new StackPanel();page.Children.Add(new Border{Background=Surface,CornerRadius=new CornerRadius(10),Padding=new Thickness(18),Margin=new Thickness(0,0,0,12),Child=panel});return panel;}
        void TextLine(StackPanel target,string title,string? desc=null){var label=Detail(title,15);label.Margin=new Thickness(0,0,0,5);target.Children.Add(label);if(desc!=null){var detail=Detail(desc,13);detail.Foreground=Muted;target.Children.Add(detail);}}
        void Separator(StackPanel target)=>target.Children.Add(new Border{Height=1,Background=B("#353B3F")});
        DockPanel CompactRow(StackPanel target,string title,string? description,FrameworkElement? right)
        {
            var row=new DockPanel{LastChildFill=true,Margin=new Thickness(0),MinHeight=48};
            var frame=new Border{Padding=new Thickness(19,13,19,13),Child=row};
            if(right!=null){right.VerticalAlignment=VerticalAlignment.Center;right.Margin=new Thickness(18,0,0,0);DockPanel.SetDock(right,Dock.Right);row.Children.Add(right);}
            var labels=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
            labels.Children.Add(new TextBlock{Text=title,Foreground=White,FontSize=14,TextWrapping=TextWrapping.Wrap});
            if(description!=null)labels.Children.Add(new TextBlock{Text=description,Foreground=B("#BAC2C7"),FontSize=12.5,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,4,0,0)});
            row.Children.Add(labels);target.Children.Add(frame);Separator(target);return row;
        }
        Button CompactAction(string label,Action action,bool danger=false)
        {
            var button=new Button{Content=label,FontSize=12.5,Foreground=danger?B("#FFB0A3"):B("#A2FF80"),Background=Brushes.Transparent,BorderBrush=danger?B("#A35C55"):B("#598C4D"),BorderThickness=new Thickness(1),Padding=new Thickness(12,6,12,6),MinHeight=32,Cursor=System.Windows.Input.Cursors.Hand};
            var frame=new FrameworkElementFactory(typeof(Border));frame.SetValue(Border.CornerRadiusProperty,new CornerRadius(17));frame.SetBinding(Border.BorderBrushProperty,new Binding("BorderBrush"){RelativeSource=new RelativeSource(RelativeSourceMode.TemplatedParent)});frame.SetBinding(Border.BorderThicknessProperty,new Binding("BorderThickness"){RelativeSource=new RelativeSource(RelativeSourceMode.TemplatedParent)});frame.SetBinding(Border.PaddingProperty,new Binding("Padding"){RelativeSource=new RelativeSource(RelativeSourceMode.TemplatedParent)});frame.SetBinding(Border.BackgroundProperty,new Binding("Background"){RelativeSource=new RelativeSource(RelativeSourceMode.TemplatedParent)});var presenter=new FrameworkElementFactory(typeof(ContentPresenter));presenter.SetValue(ContentPresenter.HorizontalAlignmentProperty,HorizontalAlignment.Center);frame.AppendChild(presenter);
            var template=new ControlTemplate(typeof(Button)){VisualTree=frame};var hover=new Trigger{Property=UIElement.IsMouseOverProperty,Value=true};hover.Setters.Add(new Setter(Control.BackgroundProperty,B("#303C32")));template.Triggers.Add(hover);button.Template=template;button.Click+=(_,_)=>action();return button;
        }
        ToggleButton CompactToggle(bool value)
        {
            var button=new ToggleButton{IsChecked=value,Width=40,Height=24,Cursor=System.Windows.Input.Cursors.Hand};
            var track=new FrameworkElementFactory(typeof(Border));track.Name="Track";track.SetValue(Border.BackgroundProperty,B("#454B50"));track.SetValue(Border.BorderBrushProperty,B("#6C7378"));track.SetValue(Border.BorderThicknessProperty,new Thickness(1));track.SetValue(Border.CornerRadiusProperty,new CornerRadius(12));track.SetValue(Border.PaddingProperty,new Thickness(3));
            var knob=new FrameworkElementFactory(typeof(Border));knob.Name="Knob";knob.SetValue(Border.BackgroundProperty,B("#C2C9CD"));knob.SetValue(Border.CornerRadiusProperty,new CornerRadius(9));knob.SetValue(FrameworkElement.WidthProperty,16d);knob.SetValue(FrameworkElement.HeightProperty,16d);knob.SetValue(FrameworkElement.HorizontalAlignmentProperty,HorizontalAlignment.Left);knob.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);track.AppendChild(knob);
            var template=new ControlTemplate(typeof(ToggleButton)){VisualTree=track};var on=new Trigger{Property=ToggleButton.IsCheckedProperty,Value=true};on.Setters.Add(new Setter(Border.BackgroundProperty,B("#38662B"),"Track"));on.Setters.Add(new Setter(Border.BorderBrushProperty,Green,"Track"));on.Setters.Add(new Setter(Border.BackgroundProperty,Green,"Knob"));on.Setters.Add(new Setter(FrameworkElement.HorizontalAlignmentProperty,HorizontalAlignment.Right,"Knob"));template.Triggers.Add(on);
            button.Template=template;return button;
        }
        void ActionLine(StackPanel target,string title,string description,string button,Action action,bool danger=false)=>CompactRow(target,title,description,CompactAction(button,action,danger));
        void Option(StackPanel target,string title,string description,bool value,Action<bool> apply){
            var cb=CompactToggle(value);cb.ToolTip=title;
            System.Windows.Automation.AutomationProperties.SetName(cb,title);
            cb.Click+=(_,_)=>{apply(cb.IsChecked==true);Save("settings.json",preferences);foreach(var tab in tabs.Where(x=>x.Initialized&&!x.Closed))try{tab.Web.CoreWebView2.Profile.IsPasswordAutosaveEnabled=preferences.SavePasswords;tab.Web.CoreWebView2.Profile.IsGeneralAutofillEnabled=preferences.Autofill;}catch{}};
            CompactRow(target,title,description,cb);
        }
        void Notice(string message)=>MessageBox.Show(this,message,"Správca hesiel WOLF");
        void Run(Action action){try{action();}catch(Exception ex){Notice("Operácia sa nepodarila: "+ex.Message);}}
        void ShowPage(string section)
        {
            if(t.Closed)return;
            selected=sections.Contains(section)?section:"Heslá";page.Children.Clear();scroll.ScrollToTop();
            foreach(var pair in buttons){pair.Value.Background=pair.Key==selected?B("#283B2A"):Brushes.Transparent;pair.Value.Foreground=pair.Key==selected?Green:White;}
            search.IsEnabled=true;Label(selected,21);
            if(selected=="Heslá"){
                var heading=new DockPanel{LastChildFill=true,Margin=new Thickness(0,0,0,12)};
                var add=CompactAction("Pridať",()=>EditVaultEntry(null,()=>ShowPage("Heslá")));DockPanel.SetDock(add,Dock.Right);heading.Children.Add(add);
                var explanation=Detail("Lokálny trezor WOLF • beta. Zobrazuje ručne uložené a importované heslá; nie heslá automaticky uložené vo WebView2.",13);explanation.Foreground=Muted;heading.Children.Add(explanation);page.Children.Add(heading);
                List<VaultEntry> all;try{all=ReadVault();}catch(Exception ex){Label("Trezor sa nepodarilo načítať: "+ex.Message,14);return;}
                var q=search.Text.Trim();var matches=all.Where(x=>x.Site.Contains(q,StringComparison.OrdinalIgnoreCase)||x.User.Contains(q,StringComparison.OrdinalIgnoreCase)).OrderBy(x=>VaultSiteLabel(x.Site),StringComparer.CurrentCultureIgnoreCase).ThenBy(x=>x.User,StringComparer.CurrentCultureIgnoreCase).Select(x=>new VaultListItem(VaultSiteLabel(x.Site),x.User,x)).ToArray();
                Label($"Uložené heslá ({matches.Length} z {all.Count})",14,Muted);
                if(matches.Length==0){var empty=Card();TextLine(empty,"Žiadne záznamy.",all.Count==0?"Import CSV nájdeš v Nastaveniach.":"Skús iný vyhľadávací výraz.");return;}
                var list=new ListBox{ItemsSource=matches,Background=Surface,Foreground=White,BorderThickness=new Thickness(0),MaxHeight=Math.Max(180,root.ActualHeight>0?root.ActualHeight-190:620),SelectionMode=SelectionMode.Single};
                ScrollViewer.SetVerticalScrollBarVisibility(list,ScrollBarVisibility.Auto);ScrollViewer.SetHorizontalScrollBarVisibility(list,ScrollBarVisibility.Disabled);ScrollViewer.SetCanContentScroll(list,true);
                VirtualizingPanel.SetIsVirtualizing(list,true);VirtualizingPanel.SetVirtualizationMode(list,VirtualizationMode.Recycling);
                list.ItemsPanel=new ItemsPanelTemplate(new FrameworkElementFactory(typeof(VirtualizingStackPanel)));
                var style=new Style(typeof(ListBoxItem));style.Setters.Add(new Setter(Control.HorizontalContentAlignmentProperty,HorizontalAlignment.Stretch));style.Setters.Add(new Setter(Control.PaddingProperty,new Thickness(0)));style.Setters.Add(new Setter(FrameworkElement.MinHeightProperty,44d));style.Setters.Add(new Setter(Control.BackgroundProperty,Surface));style.Setters.Add(new Setter(Control.ForegroundProperty,White));style.Setters.Add(new Setter(FrameworkElement.CursorProperty,System.Windows.Input.Cursors.Hand));
                var itemBorder=new FrameworkElementFactory(typeof(Border));itemBorder.SetBinding(Border.BackgroundProperty,new Binding("Background"){RelativeSource=new RelativeSource(RelativeSourceMode.TemplatedParent)});itemBorder.SetValue(Border.BorderBrushProperty,Hover);itemBorder.SetValue(Border.BorderThicknessProperty,new Thickness(0,0,0,1));var itemPresenter=new FrameworkElementFactory(typeof(ContentPresenter));itemPresenter.SetValue(FrameworkElement.HorizontalAlignmentProperty,HorizontalAlignment.Stretch);itemBorder.AppendChild(itemPresenter);var itemTemplate=new ControlTemplate(typeof(ListBoxItem)){VisualTree=itemBorder};var hoverItem=new Trigger{Property=UIElement.IsMouseOverProperty,Value=true};hoverItem.Setters.Add(new Setter(Control.BackgroundProperty,Hover));itemTemplate.Triggers.Add(hoverItem);var focusedItem=new Trigger{Property=UIElement.IsKeyboardFocusWithinProperty,Value=true};focusedItem.Setters.Add(new Setter(Control.BackgroundProperty,B("#283B2A")));itemTemplate.Triggers.Add(focusedItem);style.Setters.Add(new Setter(Control.TemplateProperty,itemTemplate));list.ItemContainerStyle=style;
                var row=new FrameworkElementFactory(typeof(DockPanel));row.SetValue(FrameworkElement.MarginProperty,new Thickness(16,10,16,10));
                var arrow=new FrameworkElementFactory(typeof(TextBlock));arrow.SetValue(DockPanel.DockProperty,Dock.Right);arrow.SetValue(TextBlock.TextProperty,"›");arrow.SetValue(TextBlock.ForegroundProperty,Muted);arrow.SetValue(TextBlock.FontSizeProperty,20d);arrow.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);row.AppendChild(arrow);
                var mark=new FrameworkElementFactory(typeof(TextBlock));mark.SetValue(DockPanel.DockProperty,Dock.Left);mark.SetValue(TextBlock.TextProperty,"●");mark.SetValue(TextBlock.ForegroundProperty,Green);mark.SetValue(FrameworkElement.MarginProperty,new Thickness(0,0,15,0));mark.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);row.AppendChild(mark);
                var labels=new FrameworkElementFactory(typeof(StackPanel));var site=new FrameworkElementFactory(typeof(TextBlock));site.SetBinding(TextBlock.TextProperty,new Binding("Name"));site.SetValue(TextBlock.ForegroundProperty,White);site.SetValue(TextBlock.FontSizeProperty,14d);site.SetValue(TextBlock.TextTrimmingProperty,TextTrimming.CharacterEllipsis);labels.AppendChild(site);var user=new FrameworkElementFactory(typeof(TextBlock));user.SetBinding(TextBlock.TextProperty,new Binding("User"));user.SetValue(TextBlock.ForegroundProperty,Muted);user.SetValue(TextBlock.FontSizeProperty,12d);user.SetValue(TextBlock.TextTrimmingProperty,TextTrimming.CharacterEllipsis);labels.AppendChild(user);row.AppendChild(labels);
                list.ItemTemplate=new DataTemplate(typeof(VaultListItem)){VisualTree=row};
                list.MouseLeftButtonUp+=(_,e)=>{if(list.SelectedItem is VaultListItem item && ItemsControl.ContainerFromElement(list,e.OriginalSource as DependencyObject) is ListBoxItem){list.SelectedIndex=-1;EditVaultEntry(item.Entry,()=>ShowPage("Heslá"));}};
                list.KeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Enter&&list.SelectedItem is VaultListItem item){e.Handled=true;list.SelectedIndex=-1;EditVaultEntry(item.Entry,()=>ShowPage("Heslá"));}};
                page.Children.Add(new Border{Background=Surface,CornerRadius=new CornerRadius(10),ClipToBounds=true,Child=list,Margin=new Thickness(0,8,0,0)});
            }else if(selected=="Skontrolovať"){
                Label("Lokálna kontrola dĺžky a opakovaného použitia hesiel. Nekontroluje databázy únikov ani WebView2.",13,Muted);
                var card=Card();TextLine(card,"Kontrola hesiel","Heslá sa nikam neposielajú. Kontrolu spustíš ručne.");
                var result=Detail("",14);card.Children.Add(SettingsAction("Skontrolovať heslá",()=>Run(()=>{
                    var all=ReadVault();var seen=new Dictionary<string,int>(StringComparer.Ordinal);int shortCount=0,unreadable=0;
                    foreach(var e in all){
                        try{var secret=UnprotectLocal(e.Secret);if(secret.Length<12)shortCount++;var hash=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(secret)));seen[hash]=seen.GetValueOrDefault(hash)+1;}
                        catch{unreadable++;}
                    }
                    result.Text=$"Skontrolovaných: {all.Count-unreadable}\nKratších než 12 znakov: {shortCount}\nOpakovane použitých: {seen.Values.Where(x=>x>1).Sum()}\nNečitateľných: {unreadable}\nNejde o kontrolu úniku hesiel.";
                })));card.Children.Add(result);
            }else{
                var card=new StackPanel();page.Children.Add(new Border{Background=Surface,CornerRadius=new CornerRadius(9),ClipToBounds=true,Child=card,Margin=new Thickness(0,0,0,12)});
                Option(card,"Ponúkať ukladanie hesiel","WebView2 ponúka uloženie alebo aktualizáciu hesla na podporovaných stránkach. Tieto heslá sa nezobrazujú v lokálnom trezore WOLF.",preferences.SavePasswords,v=>preferences=preferences with{SavePasswords=v});
                Option(card,"Automaticky ponúkať uložené účty WOLF (beta)","Pri rozpoznanom prihlasovacom formulári na zodpovedajúcej HTTPS adrese ponúkne výber účtu. Údaje sa vyplnia až po výbere; prihlásenie potvrdíš ručne.",preferences.OfferVaultAccounts,v=>preferences=preferences with{OfferVaultAccounts=v});
                CompactRow(card,"Prihlasovať sa automaticky","Samostatné automatické prihlásenie bez potvrdenia nie je v súčasnom jadre WOLF podporované.",null);
                Option(card,"Automaticky vypĺňať bežné údaje formulárov","Nastavenie WebView2. Heslá z trezora vyplníš ručne ikonou kľúča pri adresnom riadku.",preferences.Autofill,v=>preferences=preferences with{Autofill=v});
                CompactRow(card,"Šifrovanie v zariadení","Trezor používa Windows DPAPI. Iné programy rovnakého používateľa môžu mať prístup. Bez nezávislého bezpečnostného auditu.",MenuIcon("shield",Muted,18));
                ActionLine(card,"Šifrovaný prenos hesiel","Voliteľný export a import lokálneho trezora cez WOLF Sync.","WOLF Sync",ShowWolfSync);
                ActionLine(card,"Importovať heslá","Ručný import CSV z Chrome do lokálneho trezora; súbor sa neposiela na internet.","Vybrať súbor",()=>Run(()=>ImportVaultCsv()));
                ActionLine(card,"Export hesiel","CSV nie je šifrovaný. Ulož ho iba do bezpečného lokálneho priečinka a po prenose ho vymaž.","Exportovať CSV",()=>Run(()=>ExportVaultCsv()));
                CompactRow(card,"Windows Hello a prístupové kľúče","Zatiaľ nepodporované. Automatické prihlasovanie, automatické zachytávanie hesiel do trezora, zmena uniknutého hesla a kontrola únikov nie sú implementované.",null);
                ActionLine(card,"Vymazať všetky údaje trezora","Odstráni ručne uložené záznamy WOLF; nemení heslá WebView2 ani heslá na iných zariadeniach.","Vymazať údaje",()=>Run(()=>{if(MessageBox.Show(this,"Natrvalo vymazať všetky záznamy lokálneho trezora?","WOLF",MessageBoxButton.YesNo,MessageBoxImage.Warning)==MessageBoxResult.Yes){ChangeVault(v=>v.Clear());Notice("Lokálny trezor bol vymazaný.");}}),true);
            }
        }
        foreach(var section in sections){var b=SettingsAction(section,()=>ShowPage(section));b.Background=Brushes.Transparent;b.MinHeight=42;b.Margin=new Thickness(0,2,0,2);b.Padding=new Thickness(18,9,12,9);var line=new DockPanel();var glyph=MenuIcon(section=="Heslá"?"key":section=="Skontrolovať"?"shield":"settings",Muted,18);glyph.Margin=new Thickness(0,0,16,0);DockPanel.SetDock(glyph,Dock.Left);line.Children.Add(glyph);line.Children.Add(new TextBlock{Text=section,FontSize=14,VerticalAlignment=VerticalAlignment.Center});b.Content=line;buttons[section]=b;nav.Children.Add(b);}
        search.TextChanged+=(_,_)=>{hint.Visibility=search.Text.Length==0?Visibility.Visible:Visibility.Collapsed;if(search.Text.Length>0||selected=="Heslá")ShowPage("Heslá");};
        t.SettingsSelect=ShowPage;ShowPage(initial);
    }
    void EditVaultEntry(VaultEntry? existing,Action refresh,string? defaultSite=null)
    {
        var d=Dialog(existing==null?"Pridať heslo":"Upraviť heslo",560,500);var s=new StackPanel{Margin=new Thickness(22)};d.Content=new ScrollViewer{Content=s,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        var title=Detail(existing==null?"Pridať heslo":"Upraviť heslo",23);title.Foreground=Green;s.Children.Add(title);
        s.Children.Add(Detail("Web alebo názov služby",13));var siteBox=new TextBox{Text=existing?.Site??defaultSite??"",MaxLength=512,Margin=new Thickness(0,0,0,12)};s.Children.Add(siteBox);
        s.Children.Add(Detail("Používateľské meno",13));var userBox=new TextBox{Text=existing?.User??"",MaxLength=512,Margin=new Thickness(0,0,0,12)};s.Children.Add(userBox);
        s.Children.Add(Detail(existing==null?"Heslo":"Nové heslo (prázdne = bez zmeny)",13));var pass=new PasswordBox{MaxLength=4096,Margin=new Thickness(0,0,0,12)};s.Children.Add(pass);
        var msg=Detail("",12);msg.Foreground=Muted;
        s.Children.Add(SettingsAction("Vygenerovať náhodné heslo",()=>pass.Password=Convert.ToBase64String(RandomNumberGenerator.GetBytes(24))));
        if(existing!=null)s.Children.Add(SettingsAction("Zobraziť uložené heslo",()=>{
            if(MessageBox.Show(d,"Zobraziť heslo na obrazovke? Uisti sa, že obrazovku nikto nesleduje ani nenahráva.","WOLF",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
            try{MessageBox.Show(d,UnprotectLocal(existing.Secret),"Uložené heslo");}catch{msg.Text="Heslo sa nepodarilo odomknúť.";}
        }));
        if(existing!=null)s.Children.Add(SettingsAction("Odstrániť záznam",()=>{
            if(MessageBox.Show(d,"Natrvalo odstrániť vybraný záznam z lokálneho trezora?","WOLF",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;
            try{ChangeVault(v=>{if(!v.Remove(existing))throw new IOException("Záznam sa medzičasom zmenil.");});pass.Clear();d.Close();refresh();}catch(Exception ex){msg.Text=ex.Message;}
        }));
        s.Children.Add(SettingsAction("Uložiť",()=>{
            if(string.IsNullOrWhiteSpace(siteBox.Text)||(existing==null&&pass.Password.Length==0)){msg.Text="Zadaj službu a heslo.";return;}
            try{
                var next=new VaultEntry(siteBox.Text.Trim(),userBox.Text.Trim(),pass.Password.Length==0?existing!.Secret:ProtectLocal(pass.Password));
                ChangeVault(v=>{if(existing!=null&&!v.Remove(existing))throw new IOException("Záznam sa medzičasom zmenil.");if(v.Any(e=>e.Site==next.Site&&e.User==next.User))throw new IOException("Takýto záznam už existuje.");v.Add(next);});
                pass.Clear();d.Close();refresh();
            }catch(Exception ex){msg.Text=ex.Message;}
        }));s.Children.Add(msg);d.ShowDialog();pass.Clear();
    }
    void ImportVaultCsv()
    {
        var picker=new OpenFileDialog{Filter="CSV (*.csv)|*.csv",CheckFileExists=true};if(picker.ShowDialog(this)!=true)return;
        if(new FileInfo(picker.FileName).Length>16*1024*1024)throw new IOException("CSV je príliš veľký.");
        if(MessageBox.Show(this,"Importovať heslá z vybraného lokálneho CSV? Súbor je nezašifrovaný; po prenose ho odstráň. Existujúce záznamy sa neprepíšu.","WOLF",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;
        using var parser=new TextFieldParser(picker.FileName,Encoding.UTF8,true){TextFieldType=FieldType.Delimited,HasFieldsEnclosedInQuotes=true,TrimWhiteSpace=false};parser.SetDelimiters(",");
        var header=parser.ReadFields()??throw new IOException("CSV je prázdny.");
        int Col(string name)=>Array.FindIndex(header,x=>string.Equals(x.Trim(),name,StringComparison.OrdinalIgnoreCase));
        int url=Col("url"),user=Col("username"),pw=Col("password");if(url<0||user<0||pw<0)throw new IOException("CSV musí obsahovať stĺpce url, username, password.");
        int max=Math.Max(url,Math.Max(user,pw));var imported=new List<VaultEntry>();
        while(!parser.EndOfData){
            var row=parser.ReadFields();if(row==null||row.Length<=max)continue;
            if(imported.Count>=10000)throw new IOException("Príliš veľa záznamov.");
            if(row[url].Length>512||row[user].Length>512||row[pw].Length>4096||string.IsNullOrWhiteSpace(row[url])||row[pw].Length==0)continue;
            imported.Add(new VaultEntry(row[url].Trim(),row[user].Trim(),ProtectLocal(row[pw])));
        }
        int count=0;ChangeVault(v=>{var seen=v.Select(e=>(e.Site,e.User)).ToHashSet();foreach(var entry in imported)if(seen.Add((entry.Site,entry.User))){v.Add(entry);count++;}});
        MessageBox.Show(this,$"Importované záznamy: {count}. CSV zostáva na disku; po prenose ho bezpečne odstráň.","WOLF");
    }
    void ExportVaultCsv()
    {
        if(MessageBox.Show(this,"Export vytvorí nezašifrovaný súbor so všetkými heslami z lokálneho trezora. Každý, kto k nemu získa prístup, ich môže prečítať. Nahrávaj ho iba do dôveryhodného správcu hesiel a potom ho vymaž. Pokračovať?","WOLF",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;
        var picker=new SaveFileDialog{FileName="WOLF-passwords.csv",Filter="CSV (*.csv)|*.csv",AddExtension=true,OverwritePrompt=true};if(picker.ShowDialog(this)!=true)return;
        var all=ReadVault();
        static string Csv(string value)=>"\""+value.Replace("\"","\"\"")+"\"";
        var lines=new List<string>{"url,username,password"};
        foreach(var e in all)lines.Add(Csv(e.Site)+","+Csv(e.User)+","+Csv(UnprotectLocal(e.Secret)));
        File.WriteAllLines(picker.FileName,lines,new UTF8Encoding(false));
        MessageBox.Show(this,"CSV uložený. Neotváraj ho v tabuľkovom editore, neposielaj ho a po prenose ho odstráň.","WOLF");
    }
}
