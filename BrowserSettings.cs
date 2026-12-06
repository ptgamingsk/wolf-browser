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
        var settingsBackground=B("#202124");var settingsSurface=B("#28292B");var settingsRule=B("#3B3C3E");
        var root=new Grid{Background=settingsBackground};t.SettingsPanel=root;t.InternalAddress="wolf://settings";content.Children.Add(root);t.Title.Text="Nastavenia";t.Header.ToolTip="wolf://settings";
        root.RowDefinitions.Add(new RowDefinition{Height=new GridLength(56)});
        root.RowDefinitions.Add(new RowDefinition{Height=new GridLength(1,GridUnitType.Star)});
        root.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(265)});
        root.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
        var balance=new ColumnDefinition{Width=new GridLength(265)};root.ColumnDefinitions.Add(balance);
        root.SizeChanged+=(_,e)=>balance.Width=new GridLength(Math.Clamp(e.NewSize.Width-265-720,0,265));
        var brand=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(20,0,0,0)};
        brand.Children.Add(WolfMark(26));brand.Children.Add(new TextBlock{Text="Nastavenia",FontSize=22,Foreground=White,FontWeight=FontWeights.SemiBold,Margin=new Thickness(14,0,0,0),VerticalAlignment=VerticalAlignment.Center});root.Children.Add(brand);
        var search=new TextBox{Background=Brushes.Transparent,Foreground=White,CaretBrush=White,BorderThickness=new Thickness(0),Padding=new Thickness(34,5,12,5),FontSize=13,VerticalContentAlignment=VerticalAlignment.Center,ToolTip="Vyhľadať sekciu nastavení"};
        var searchInner=new Grid();searchInner.Children.Add(search);
        var glyph=MenuIcon("search",Muted,16);glyph.HorizontalAlignment=HorizontalAlignment.Left;glyph.Margin=new Thickness(12,0,0,0);glyph.IsHitTestVisible=false;searchInner.Children.Add(glyph);
        var hint=new TextBlock{Text="Vyhľadať nastavenia",Foreground=B("#C3C4C6"),FontSize=13,Margin=new Thickness(34,0,12,0),VerticalAlignment=VerticalAlignment.Center,IsHitTestVisible=false};searchInner.Children.Add(hint);search.TextChanged+=(_,_)=>hint.Visibility=search.Text.Length==0?Visibility.Visible:Visibility.Collapsed;
        var searchWrap=new Border{Background=B("#353638"),CornerRadius=new CornerRadius(20),Height=36,MaxWidth=680,Margin=new Thickness(18,0,18,0),VerticalAlignment=VerticalAlignment.Center,Child=searchInner};Grid.SetColumn(searchWrap,1);root.Children.Add(searchWrap);
        var nav=new StackPanel{Margin=new Thickness(0,4,0,12)};
        var navScroll=new ScrollViewer{Content=nav,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Background=settingsBackground};Grid.SetRow(navScroll,1);root.Children.Add(navScroll);
        var page=new StackPanel{Margin=new Thickness(18,24,18,30),MaxWidth=680};
        var scroll=new ScrollViewer{Content=page,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};Grid.SetRow(scroll,1);Grid.SetColumn(scroll,1);root.Children.Add(scroll);
        var sections=new[]{"Ty a WOLF","Heslá a automatické vypĺňanie","Súkromie a zabezpečenie","Výkon","Vzhľad","Vyhľadávač","Predvolený prehliadač","Pri spustení","Jazyk","Stiahnuté súbory","Systém","Obnoviť nastavenia","Rozšírenia","Klávesové skratky","O prehliadači"};
        string selected=sections.Contains(initial)||(initial=="Používateľské profily"||initial=="Váš profil")?initial:sections[0];
        Action? refreshAbout=null;
        void OpenTool(Action action){Dispatcher.BeginInvoke(action);}
        void Heading(string text,string description){var title=Detail(text,15);title.Foreground=White;title.Margin=new Thickness(0,0,0,12);page.Children.Add(title);if(!string.IsNullOrEmpty(description)){var desc=Detail(description,13);desc.Foreground=B("#C2CACF");desc.Margin=new Thickness(0,0,0,14);page.Children.Add(desc);}}
        StackPanel Card(string title,string? desc=null){var s=new StackPanel();var h=Detail(title,15);h.Foreground=White;h.Margin=new Thickness(0,0,0,6);s.Children.Add(h);if(desc!=null){var t=Detail(desc,13);t.Foreground=B("#C2CACF");s.Children.Add(t);}page.Children.Add(new Border{Background=settingsSurface,CornerRadius=new CornerRadius(9),Padding=new Thickness(18),Margin=new Thickness(0,0,0,14),Child=s});return s;}
        Button SettingRow(FrameworkElement label,Action action,double height=48)
        {
            var line=new DockPanel{LastChildFill=true};
            var arrow=new TextBlock{Text="›",FontSize=23,Foreground=Muted,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(14,0,0,0)};DockPanel.SetDock(arrow,Dock.Right);line.Children.Add(arrow);line.Children.Add(label);
            var button=new Button{Content=line,Foreground=White,Background=Brushes.Transparent,BorderThickness=new Thickness(0),MinHeight=height,Padding=new Thickness(20,8,24,8),HorizontalContentAlignment=HorizontalAlignment.Stretch,Cursor=System.Windows.Input.Cursors.Hand};
            var frame=new FrameworkElementFactory(typeof(Border));frame.SetBinding(Border.BackgroundProperty,new System.Windows.Data.Binding("Background"){RelativeSource=new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent)});frame.SetBinding(Border.PaddingProperty,new System.Windows.Data.Binding("Padding"){RelativeSource=new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent)});var presenter=new FrameworkElementFactory(typeof(ContentPresenter));presenter.SetValue(ContentPresenter.HorizontalAlignmentProperty,HorizontalAlignment.Stretch);presenter.SetValue(ContentPresenter.VerticalAlignmentProperty,VerticalAlignment.Center);frame.AppendChild(presenter);
            var template=new ControlTemplate(typeof(Button)){VisualTree=frame};foreach(var property in new[]{UIElement.IsMouseOverProperty,UIElement.IsKeyboardFocusedProperty}){var trigger=new Trigger{Property=property,Value=true};trigger.Setters.Add(new Setter(Control.BackgroundProperty,B("#333537")));template.Triggers.Add(trigger);}button.Template=template;button.Click+=(_,_)=>action();return button;
        }
        TextBlock SettingLabel(string label)=>new(){Text=label,FontSize=14,Foreground=White,TextWrapping=TextWrapping.Wrap,VerticalAlignment=VerticalAlignment.Center};
        void LinkButton(StackPanel s,string label,Action action){s.Children.Add(SettingRow(SettingLabel(label),action));}
        void ProfileRule(StackPanel s)=>s.Children.Add(new Border{Height=1,Background=settingsRule});
        StackPanel ProfileCard(){var s=new StackPanel();page.Children.Add(new Border{Background=settingsSurface,CornerRadius=new CornerRadius(9),ClipToBounds=true,Margin=new Thickness(0,0,0,14),Child=s});return s;}
        void ShowWolfServices(){
            page.Children.Clear();scroll.ScrollToTop();Heading("Služby WOLF","");var services=ProfileCard();
            LinkButton(services,"WOLF Sync – šifrovaný export a import",()=>OpenTool(ShowWolfSync));ProfileRule(services);
            LinkButton(services,"Automatická synchronizácia",()=>OpenTool(ShowAutoSync));ProfileRule(services);
            LinkButton(services,"Späť na Ty a WOLF",()=>ShowPage("Ty a WOLF"));
        }
        void Option(StackPanel s,string label,bool value,Action<bool> apply){var cb=new CheckBox{Content=new TextBlock{Text=label,TextWrapping=TextWrapping.Wrap,FontSize=14,Foreground=White},IsChecked=value,Foreground=White,FontSize=14,Margin=new Thickness(0,9,0,9),VerticalContentAlignment=VerticalAlignment.Center};cb.LayoutTransform=new ScaleTransform(1.05,1.05);cb.Click+=(_,_)=>{apply(cb.IsChecked==true);Save("settings.json",preferences);};s.Children.Add(cb);}
        void ShowPage(string section)
        {
            refreshAbout=null;selected=section;page.Children.Clear();scroll.ScrollToTop();page.MaxWidth=680;
            switch(section){
                case "Ty a WOLF":
                    Heading(section,"");
                    var profile=ProfileCard();
                    var identityRow=new DockPanel{LastChildFill=true};
                    var avatar=new Border{Width=46,Height=46,CornerRadius=new CornerRadius(23),Background=B("#314238"),Child=WolfMark(30),Margin=new Thickness(0,0,16,0),VerticalAlignment=VerticalAlignment.Center};DockPanel.SetDock(avatar,Dock.Left);identityRow.Children.Add(avatar);
                    var profileText=new StackPanel{VerticalAlignment=VerticalAlignment.Center};profileText.Children.Add(SettingLabel(profileLabel));profileText.Children.Add(new TextBlock{Text="Lokálny profil WOLF",Foreground=Muted,FontSize=13,Margin=new Thickness(0,4,0,0)});identityRow.Children.Add(profileText);
                    profile.Children.Add(SettingRow(identityRow,()=>ShowPage("Váš profil"),74));ProfileRule(profile);
                    LinkButton(profile,"Služby WOLF",ShowWolfServices);ProfileRule(profile);
                    LinkButton(profile,"Upraviť profil",()=>{EditActiveProfile();ShowPage("Ty a WOLF");});ProfileRule(profile);
                    LinkButton(profile,"Importovať záložky a nastavenia",()=>OpenTool(ShowChromeImport));break;
                case "Váš profil":
                    var account=ProfileCard();
                    var accountHeader=new StackPanel{Margin=new Thickness(20,16,20,12)};
                    var backAccount=new Button{Content="‹   Váš profil",Foreground=White,Background=Brushes.Transparent,BorderThickness=new Thickness(0),FontSize=15,HorizontalAlignment=HorizontalAlignment.Left,Padding=new Thickness(0,4,10,4),Template=SettingsButtonTemplate(),Cursor=System.Windows.Input.Cursors.Hand};backAccount.Click+=(_,_)=>ShowPage("Ty a WOLF");accountHeader.Children.Add(backAccount);
                    var currentConfig=AutoSyncRead();
                    var accountIdentity=new DockPanel{LastChildFill=true,Margin=new Thickness(0,24,0,22)};
                    var accountAvatar=new Border{Width=46,Height=46,CornerRadius=new CornerRadius(23),Background=B("#314238"),Child=WolfMark(30),Margin=new Thickness(0,0,16,0),VerticalAlignment=VerticalAlignment.Center};DockPanel.SetDock(accountAvatar,Dock.Left);accountIdentity.Children.Add(accountAvatar);
                    var configButton=new Button{Content=currentConfig==null?"Nastaviť WOLF Sync":"Spravovať WOLF Sync",Foreground=Green,Background=Brushes.Transparent,BorderBrush=B("#598C4D"),BorderThickness=new Thickness(1),Padding=new Thickness(12,7,12,7),FontSize=12,VerticalAlignment=VerticalAlignment.Center,Cursor=System.Windows.Input.Cursors.Hand};
                    DockPanel.SetDock(configButton,Dock.Right);accountIdentity.Children.Add(configButton);configButton.Click+=(_,_)=>{ShowAutoSync();ShowPage("Váš profil");};
                    var accountName=new StackPanel{VerticalAlignment=VerticalAlignment.Center};accountName.Children.Add(SettingLabel(profileLabel));accountName.Children.Add(new TextBlock{Text="Lokálny profil WOLF",Foreground=Muted,FontSize=12,Margin=new Thickness(0,4,0,0)});accountIdentity.Children.Add(accountName);accountHeader.Children.Add(accountIdentity);
                    var syncTitle=SettingLabel("Vo WOLF Sync");syncTitle.FontWeight=FontWeights.SemiBold;accountHeader.Children.Add(syncTitle);
                    var syncDescription=Detail("Vybrané údaje sa šifrovane prenášajú cez tvoj cloudový priečinok. Vypnuté položky zostávajú v zariadení; existujúce cloudové kópie sa automaticky neodstránia.",13);syncDescription.Foreground=Muted;accountHeader.Children.Add(syncDescription);account.Children.Add(accountHeader);
                    void ChangeAccountSync(bool isPassword,bool turnOn){
                        if(autoSyncBusy){ShowPage("Váš profil");return;}
                        var config=AutoSyncRead();
                        if(turnOn){ShowAutoSyncOptions(isPassword?config?.Bookmarks??false:true,isPassword?true:config?.Passwords??false);}
                        else if(config!=null){
                            var next=isPassword?config with{Passwords=false}:config with{Bookmarks=false};
                            if(!next.Bookmarks&&!next.Passwords){
                                try{File.Delete(Path.Combine(folder,"auto-sync.json"));autoSyncFingerprint=null;autoSyncState="Synchronizácia je vypnutá.";}catch(Exception ex){MessageBox.Show(this,ex.Message,"WOLF Sync");}
                            }else{Save("auto-sync.json",next);autoSyncFingerprint=null;}
                        }
                        ShowPage("Váš profil");
                    }
                    void SyncSwitch(string label,bool supported,bool enabled,Action<bool>? apply=null){
                        var line=new DockPanel{LastChildFill=true,MinHeight=48,Margin=new Thickness(64,0,22,0)};
                        var sw=new System.Windows.Controls.Primitives.ToggleButton{Width=32,Height=20,IsChecked=enabled,IsEnabled=supported&&!autoSyncBusy,VerticalAlignment=VerticalAlignment.Center,Cursor=System.Windows.Input.Cursors.Hand,Margin=new Thickness(12,0,0,0)};
                        var track=new FrameworkElementFactory(typeof(Border));track.Name="Track";track.SetValue(Border.CornerRadiusProperty,new CornerRadius(10));track.SetValue(Border.BackgroundProperty,B("#5B5D60"));track.SetValue(Border.PaddingProperty,new Thickness(3));
                        var thumb=new FrameworkElementFactory(typeof(Border));thumb.Name="Thumb";thumb.SetValue(Border.CornerRadiusProperty,new CornerRadius(7));thumb.SetValue(Border.BackgroundProperty,B("#D0D1D2"));thumb.SetValue(FrameworkElement.WidthProperty,14d);thumb.SetValue(FrameworkElement.HeightProperty,14d);thumb.SetValue(FrameworkElement.HorizontalAlignmentProperty,HorizontalAlignment.Left);thumb.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);track.AppendChild(thumb);
                        var template=new ControlTemplate(typeof(System.Windows.Controls.Primitives.ToggleButton)){VisualTree=track};var on=new Trigger{Property=System.Windows.Controls.Primitives.ToggleButton.IsCheckedProperty,Value=true};on.Setters.Add(new Setter(Border.BackgroundProperty,B("#3C752E"),"Track"));on.Setters.Add(new Setter(Border.BackgroundProperty,Green,"Thumb"));on.Setters.Add(new Setter(FrameworkElement.HorizontalAlignmentProperty,HorizontalAlignment.Right,"Thumb"));template.Triggers.Add(on);var disabled=new Trigger{Property=UIElement.IsEnabledProperty,Value=false};disabled.Setters.Add(new Setter(UIElement.OpacityProperty,0.42));template.Triggers.Add(disabled);sw.Template=template;
                        System.Windows.Automation.AutomationProperties.SetName(sw,label);sw.ToolTip=supported?(autoSyncBusy?"Synchronizácia prebieha":"Zapnúť alebo vypnúť synchronizáciu"):"Zatiaľ nepodporované";sw.Click+=(_,_)=>apply?.Invoke(sw.IsChecked==true);
                        DockPanel.SetDock(sw,Dock.Right);line.Children.Add(sw);var labelPanel=new StackPanel{VerticalAlignment=VerticalAlignment.Center};labelPanel.Children.Add(SettingLabel(label));if(!supported)labelPanel.Children.Add(new TextBlock{Text="Zatiaľ nepodporované",FontSize=11,Foreground=Muted,Margin=new Thickness(0,2,0,0)});line.Children.Add(labelPanel);account.Children.Add(line);account.Children.Add(new Border{Height=1,Background=settingsRule,Margin=new Thickness(64,0,22,0)});
                    }
                    SyncSwitch("História a karty",false,false);
                    SyncSwitch("Záložky",true,currentConfig?.Bookmarks==true,v=>ChangeAccountSync(false,v));
                    SyncSwitch("Zoznam na čítanie",false,false);
                    SyncSwitch("Adresy a ďalšie údaje",false,false);
                    SyncSwitch("Platobné metódy",false,false);
                    SyncSwitch("Heslá WOLF (beta)",true,currentConfig?.Passwords==true,v=>ChangeAccountSync(true,v));
                    SyncSwitch("Nastavenia",false,false);
                    SyncSwitch("Aplikácie",false,false);
                    SyncSwitch("Rozšírenia",false,false);
                    SyncSwitch("Motívy",false,false);
                    var advanced=SettingLabel("Rozšírené nastavenia");advanced.FontWeight=FontWeights.SemiBold;advanced.Margin=new Thickness(20,22,20,8);account.Children.Add(advanced);
                    LinkButton(account,"Šifrovaný export a import údajov",()=>OpenTool(ShowWolfSync));ProfileRule(account);
                    LinkButton(account,"Spravovať používateľské profily",()=>ShowPage("Používateľské profily"));
                    var syncStatus=Detail(autoSyncState,12);syncStatus.Foreground=Muted;page.Children.Add(syncStatus);break;
                case "Používateľské profily":
                    var backRow=SettingRow(SettingLabel("Späť na Ty a WOLF"),()=>ShowPage("Ty a WOLF"),38);
                    backRow.Margin=new Thickness(0,0,0,10);page.Children.Add(backRow);
                    Heading("Používateľské profily","");
                    var profiles=ProfileCard();
                    var form=new StackPanel{Margin=new Thickness(20,14,20,16),Visibility=Visibility.Collapsed};
                    var newName=new TextBox{MaxLength=60,Height=36,Background=B("#353638"),Foreground=White,CaretBrush=White,BorderBrush=settingsRule,Padding=new Thickness(10,6,10,6),Margin=new Thickness(0,8,0,8)};
                    var feedback=new TextBlock{Foreground=Muted,FontSize=12,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,6,0,0)};
                    List<LocalProfile> available;
                    try{available=LocalProfiles();}catch{available=new(){new LocalProfile(profileId??"",profileLabel)};feedback.Text="Niektoré profily sa nepodarilo načítať.";feedback.Visibility=Visibility.Visible;}
                    foreach(var p in available){
                        bool isCurrent=p.Id==(profileId??"");
                        var row=new DockPanel{LastChildFill=true};
                        var picture=new Border{Width=42,Height=42,CornerRadius=new CornerRadius(21),Background=B("#314238"),Child=WolfMark(27),Margin=new Thickness(0,0,14,0),VerticalAlignment=VerticalAlignment.Center};DockPanel.SetDock(picture,Dock.Left);row.Children.Add(picture);
                        var names=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
                        names.Children.Add(SettingLabel(p.Name));
                        names.Children.Add(new TextBlock{Text=isCurrent?"Aktívny profil":"Otvoriť v samostatnom okne",Foreground=isCurrent?Green:Muted,FontSize=12,Margin=new Thickness(0,4,0,0)});
                        row.Children.Add(names);
                        profiles.Children.Add(SettingRow(row,()=>{if(isCurrent)ShowPage("Ty a WOLF");else OpenNamedProfile(p);},66));ProfileRule(profiles);
                    }
                    var addLabel=new DockPanel{LastChildFill=true};var plus=MenuIcon("plus",Green,19);plus.Margin=new Thickness(0,0,16,0);DockPanel.SetDock(plus,Dock.Left);addLabel.Children.Add(plus);addLabel.Children.Add(SettingLabel("Pridať profil"));
                    profiles.Children.Add(SettingRow(addLabel,()=>{form.Visibility=form.Visibility==Visibility.Visible?Visibility.Collapsed:Visibility.Visible;if(form.Visibility==Visibility.Visible)newName.Focus();}));
                    form.Children.Add(SettingLabel("Názov nového profilu"));form.Children.Add(newName);
                    void CreateLocalProfile(){
                        string title=newName.Text.Trim();
                        if(title.Length==0){feedback.Text="Zadaj názov profilu.";return;}
                        try{
                            if(LocalProfiles().Any(p=>string.Equals(p.Name,title,StringComparison.OrdinalIgnoreCase))){feedback.Text="Profil s týmto názvom už existuje.";return;}
                            var created=new LocalProfile(Guid.NewGuid().ToString("N"),title);
                            string dir=Path.Combine(BaseFolder,"Profiles",created.Id);Directory.CreateDirectory(dir);
                            File.WriteAllText(Path.Combine(dir,"profile.json"),System.Text.Json.JsonSerializer.Serialize(created));
                            ShowPage("Používateľské profily");
                        }catch(Exception ex){feedback.Text="Vytvorenie profilu zlyhalo: "+ex.Message;}
                    }
                    var create=SettingsAction("Vytvoriť profil",CreateLocalProfile);create.FontSize=13;create.MinHeight=34;create.HorizontalAlignment=HorizontalAlignment.Right;create.Background=B("#314B2D");create.Foreground=Green;form.Children.Add(create);
                    newName.KeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Enter){e.Handled=true;CreateLocalProfile();}};
                    form.Children.Add(feedback);profiles.Children.Add(form);
                    var profileHint=Detail("Profily majú samostatné záložky, históriu, nastavenia, heslá WebView2, cookies a rozšírenia. Nie sú bezpečnostnou hranicou medzi používateľmi Windows.",12);profileHint.Foreground=Muted;page.Children.Add(profileHint);break;
                case "Heslá a automatické vypĺňanie":
                {
                    var autofillTitle=new TextBlock{Text="Automatické vypĺňanie a heslá",Foreground=White,FontSize=22,FontWeight=FontWeights.SemiBold,TextAlignment=TextAlignment.Center,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,5)};
                    page.Children.Add(autofillTitle);
                    page.Children.Add(new TextBlock{Text="Spravuj uložené heslá a údaje na jednoduchšie prihlasovanie a vypĺňanie formulárov.",Foreground=Muted,FontSize=13,TextAlignment=TextAlignment.Center,TextWrapping=TextWrapping.Wrap,MaxWidth=390,Margin=new Thickness(0,0,0,16)});
                    var autofillProfile=ProfileCard();
                    var autofillIdentity=new DockPanel{LastChildFill=true};
                    var picture=new Border{Width=42,Height=42,CornerRadius=new CornerRadius(21),Background=B("#314238"),Child=WolfMark(28),VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,14,0)};DockPanel.SetDock(picture,Dock.Left);autofillIdentity.Children.Add(picture);
                    var profileNames=new StackPanel{VerticalAlignment=VerticalAlignment.Center};profileNames.Children.Add(SettingLabel(profileLabel));profileNames.Children.Add(new TextBlock{Text="Lokálny profil WOLF",Foreground=Muted,FontSize=12,Margin=new Thickness(0,3,0,0)});autofillIdentity.Children.Add(profileNames);
                    autofillProfile.Children.Add(SettingRow(autofillIdentity,()=>ShowPage("Váš profil"),64));
                    var sectionLabel=SettingLabel("Automatické vypĺňanie a heslá");sectionLabel.Margin=new Thickness(0,12,0,14);page.Children.Add(sectionLabel);
                    void SummaryItems(StackPanel parent,(string Icon,string Text,Action? Action)[] items){
                        parent.Children.Add(new Border{Height=1,Background=settingsRule,Margin=new Thickness(18,0,18,0)});
                        var summary=new System.Windows.Controls.Primitives.UniformGrid{Columns=items.Length,Margin=new Thickness(12,2,12,3)};
                        foreach(var item in items){
                            var line=new DockPanel{LastChildFill=true};
                            var icon=MenuIcon(item.Icon,item.Action==null?Muted:White,15);icon.Margin=new Thickness(0,0,8,0);DockPanel.SetDock(icon,Dock.Left);line.Children.Add(icon);
                            line.Children.Add(new TextBlock{Text=item.Text,Foreground=item.Action==null?Muted:White,FontSize=12,TextWrapping=TextWrapping.Wrap,VerticalAlignment=VerticalAlignment.Center});
                            if(item.Action is Action run){
                                var button=new Button{Content=line,Foreground=White,Background=Brushes.Transparent,BorderThickness=new Thickness(0),Padding=new Thickness(8,10,8,10),MinHeight=46,HorizontalContentAlignment=HorizontalAlignment.Stretch,Cursor=System.Windows.Input.Cursors.Hand,Template=SettingsButtonTemplate()};
                                button.Click+=(_,_)=>run();summary.Children.Add(button);
                            }else{
                                summary.Children.Add(new Border{Child=line,Padding=new Thickness(8,10,8,10),MinHeight=46,ToolTip="Zatiaľ nepodporované v správcovi WOLF"});
                            }
                        }
                        parent.Children.Add(summary);
                    }
                    void UnavailableCard(string title,(string Icon,string Text,Action? Action)[] items){
                        var c=ProfileCard();
                        var row=new DockPanel{LastChildFill=true,Margin=new Thickness(20,0,20,0),MinHeight=48};
                        var unavailable=new TextBlock{Text="Zatiaľ nepodporované",FontSize=11,Foreground=Muted,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(10,0,0,0)};DockPanel.SetDock(unavailable,Dock.Right);row.Children.Add(unavailable);row.Children.Add(SettingLabel(title));c.Children.Add(row);SummaryItems(c,items);
                    }
                    string passwordCount;try{passwordCount=ReadVault().Count.ToString();}catch{passwordCount="nedostupné";}
                    var passwordCard=ProfileCard();passwordCard.Children.Add(SettingRow(SettingLabel("Správca hesiel WOLF"),()=>OpenTool(ShowPasswordVault)));
                    SummaryItems(passwordCard,new (string,string,Action?)[]{("key","Heslá ("+passwordCount+")",()=>OpenTool(ShowPasswordVault)),("user","Prístupové kľúče",null)});
                    UnavailableCard("Platby",new (string,string,Action?)[]{("window","Kreditné a debetné karty",null),("folder","Čísla IBAN",null),("star","Vernostné karty",null)});
                    UnavailableCard("Kontaktné údaje",new (string,string,Action?)[]{("user","Adresy",null)});
                    UnavailableCard("Doklady totožnosti",new (string,string,Action?)[]{("user","Vodičské preukazy",null),("user","Preukazy totožnosti",null),("folder","Pasy",null)});
                    UnavailableCard("Cestovanie",new (string,string,Action?)[]{("globe","Cestovné informácie",null),("window","Vozidlá",null)});
                    var options=ProfileCard();
                    LinkButton(options,"Nastavenia ukladania a vypĺňania",()=>OpenTool(()=>ShowPasswordManagerSection("Nastavenia")));ProfileRule(options);
                    LinkButton(options,"Prenos hesiel z Chrome",()=>OpenTool(ShowPasswordTransfer));
                    var note=Detail("Počet hesiel zobrazuje iba lokálny trezor WOLF. Heslá WebView2 a údaje Google účtu sa nezapočítavajú. Automatické vypĺňanie bežných formulárov cez WebView2 zostáva dostupné v nastaveniach.",12);note.Foreground=Muted;page.Children.Add(note);
                    break;
                }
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
                if((section=="Jazyk"||section=="Rozšírenia")&&string.IsNullOrWhiteSpace(search.Text))nav.Children.Add(new Border{Height=1,Background=settingsRule,Margin=new Thickness(0,8,0,8)});
                bool current=section==selected||(section=="Ty a WOLF"&&(selected=="Používateľské profily"||selected=="Váš profil"));
                var label=new DockPanel{LastChildFill=true};var icon=MenuIcon(SettingsIcon(section),current?Green:White,17);icon.Margin=new Thickness(0,0,18,0);DockPanel.SetDock(icon,Dock.Left);label.Children.Add(icon);label.Children.Add(new TextBlock{Text=section,TextWrapping=TextWrapping.Wrap,FontWeight=current?FontWeights.SemiBold:FontWeights.Normal,VerticalAlignment=VerticalAlignment.Center});
                var b=new Button{Content=label,Foreground=current?B("#A2FF80"):White,Background=current?B("#2C3B2C"):Brushes.Transparent,BorderThickness=new Thickness(0),Padding=new Thickness(23,8,12,8),MinHeight=39,HorizontalContentAlignment=HorizontalAlignment.Left,Margin=new Thickness(0,0,8,0),FontSize=14,Cursor=System.Windows.Input.Cursors.Hand,Template=SettingsButtonTemplate(current)};
                string target=section;b.Click+=(_,_)=>ShowPage(target);nav.Children.Add(b);
            }
        }
        search.TextChanged+=(_,_)=>FillNav();
        void Refresh()=>refreshAbout?.Invoke();
        UpdateStateChanged+=Refresh;t.SettingsCleanup=()=>UpdateStateChanged-=Refresh;t.SettingsSelect=ShowPage;
        ShowPage(selected);RefreshTabVisibility();
    }
}
