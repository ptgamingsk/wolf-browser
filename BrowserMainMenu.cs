using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
namespace WolfBrowser;
internal sealed partial class Browser
{
    Popup? mainMenuPopup;
    void ShowMenu()
    {
        if(closing)return;
        if(fullScreen)ToggleFullScreen();
        if(mainMenuPopup?.IsOpen==true){mainMenuPopup.IsOpen=false;return;}
        bool animate=SystemParameters.MenuAnimation;
        var popup=new Popup{PlacementTarget=menuButton,Placement=PlacementMode.Bottom,HorizontalOffset=-370,VerticalOffset=4,AllowsTransparency=true,StaysOpen=false,PopupAnimation=animate?PopupAnimation.Fade:PopupAnimation.None};
        mainMenuPopup=popup;
        var body=new StackPanel{Width=382};
        var frame=new Border{Background=B("#202428"),BorderBrush=B("#41474B"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(14),Padding=new Thickness(9),Child=body};
        popup.Child=new ScrollViewer{Content=frame,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,MaxHeight=Math.Max(260,SystemParameters.WorkArea.Height-100)};
        void Execute(Action action){popup.IsOpen=false;Dispatcher.BeginInvoke(new Action(()=>{if(!closing)RunShortcut(action);}));}
        Button MenuButton(object label,Action action,bool close=true,bool tile=false)
        {
            var baseColor=tile?Color.FromRgb(41,54,42):Color.FromArgb(0,0,0,0);
            var fill=new SolidColorBrush(baseColor);
            var btn=new Button{Content=label,Foreground=White,Background=fill,BorderBrush=tile?B("#527747"):Brushes.Transparent,BorderThickness=new Thickness(tile?1:0),Padding=new Thickness(10,6,10,6),Height=tile?56:33,HorizontalContentAlignment=tile?HorizontalAlignment.Center:HorizontalAlignment.Stretch,Cursor=Cursors.Hand,FontSize=12};
            var border=new FrameworkElementFactory(typeof(Border));border.SetValue(Border.CornerRadiusProperty,new CornerRadius(tile?12:7));
            foreach(var pair in new[]{(Border.BackgroundProperty,"Background"),(Border.BorderBrushProperty,"BorderBrush"),(Border.BorderThicknessProperty,"BorderThickness"),(Border.PaddingProperty,"Padding")})
                border.SetBinding(pair.Item1,new System.Windows.Data.Binding(pair.Item2){RelativeSource=new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent)});
            var presenter=new FrameworkElementFactory(typeof(ContentPresenter));presenter.SetValue(ContentPresenter.VerticalAlignmentProperty,VerticalAlignment.Center);
            presenter.SetBinding(ContentPresenter.HorizontalAlignmentProperty,new System.Windows.Data.Binding("HorizontalContentAlignment"){RelativeSource=new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent)});
            border.AppendChild(presenter);btn.Template=new ControlTemplate(typeof(Button)){VisualTree=border};
            void Paint(Color c){if(animate)fill.BeginAnimation(SolidColorBrush.ColorProperty,new ColorAnimation(c,TimeSpan.FromMilliseconds(105)));else fill.Color=c;}
            btn.MouseEnter+=(_,_)=>Paint(Color.FromRgb(53,66,55));btn.MouseLeave+=(_,_)=>Paint(baseColor);
            btn.GotKeyboardFocus+=(_,_)=>Paint(Color.FromRgb(53,66,55));btn.LostKeyboardFocus+=(_,_)=>Paint(baseColor);
            btn.Click+=(_,_)=>{if(close)Execute(action);else action();};return btn;
        }
        StackPanel Card()
        {
            var s=new StackPanel();
            body.Children.Add(new Border{Background=B("#292D30"),CornerRadius=new CornerRadius(10),Padding=new Thickness(4),Margin=new Thickness(0,3,0,5),Child=s});return s;
        }
        void Heading(string label){body.Children.Add(new TextBlock{Text=label,Foreground=White,FontSize=13,FontWeight=FontWeights.SemiBold,Margin=new Thickness(4,10,0,4)});}
        FrameworkElement Label(string glyph,string label,string hint="")
        {
            var line=new Grid();
            line.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(28)});
            line.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
            line.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
            var icon=MenuIcon(glyph);icon.HorizontalAlignment=HorizontalAlignment.Left;line.Children.Add(icon);
            var title=new TextBlock{Text=label,Foreground=White,FontSize=12,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};Grid.SetColumn(title,1);line.Children.Add(title);
            if(hint.Length>0){var h=new TextBlock{Text=hint,Foreground=Muted,FontSize=11,VerticalAlignment=VerticalAlignment.Center};Grid.SetColumn(h,2);line.Children.Add(h);}return line;
        }
        void Item(StackPanel parent,string glyph,string label,Action action,string hint=""){parent.Children.Add(MenuButton(Label(glyph,label,hint),action));}
        void Group(StackPanel parent,string glyph,string title,Action<StackPanel> build)
        {
            var nested=new StackPanel{Visibility=Visibility.Collapsed,Margin=new Thickness(15,0,0,3)};
            bool expanded=false;var button=MenuButton(Label(glyph,title,"›"),()=>{
                expanded=!expanded;nested.BeginAnimation(UIElement.OpacityProperty,null);
                nested.Visibility=expanded?Visibility.Visible:Visibility.Collapsed;
                if(expanded&&animate)nested.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(145)){FillBehavior=FillBehavior.Stop});
            },false);parent.Children.Add(button);build(nested);parent.Children.Add(nested);
        }
        var quick=new UniformGrid{Columns=3,Margin=new Thickness(0,0,0,3)};
        void Tile(string glyph,string title,Action action){
            var s=new StackPanel{HorizontalAlignment=HorizontalAlignment.Center};
            s.Children.Add(MenuIcon(glyph,size:20));s.Children.Add(new TextBlock{Text=title,Foreground=White,FontSize=12,HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(0,3,0,0)});
            var btn=MenuButton(s,action,true,true);btn.Margin=new Thickness(2);quick.Children.Add(btn);
        }
        Tile("tab","Nová karta",()=>_=AddTab());Tile("window","Nové okno",()=>OpenWindow(null));Tile("private","Súkromný režim",OpenPrivate);body.Children.Add(quick);
        Heading(privateMode?"Súkromné okno":"Tvoj WOLF");var account=Card();
        if(!privateMode){
            Group(account,"user",profileLabel,s=>{Item(s,"user","Používateľské profily",ShowProfiles);Item(s,"sync","WOLF Sync",ShowWolfSync);Item(s,"sync","Automatická synchronizácia",ShowAutoSync);});
            Group(account,"key","Heslá a automatické vypĺňanie",s=>{Item(s,"key","Vyplniť uložené heslo WOLF",ShowVaultFill);Item(s,"key","Správca hesiel WOLF (beta)",ShowPasswordVault);Item(s,"key","Nastavenia hesiel",ShowPasswordSettings);Item(s,"sync","Prenos hesiel z Chrome",ShowPasswordTransfer);});
            Group(account,"history","História",s=>{Item(s,"history","Zobraziť históriu",()=>ShowPages(history,"História","history.json"),"Ctrl+H");Item(s,"reset","Obnoviť zatvorenú kartu",ReopenTab,"Ctrl+Shift+T");});
        }
        Item(account,"download","Stiahnuté súbory",ShowDownloads,"Ctrl+J");
        if(!privateMode){
            Group(account,"star","Záložky a zoznamy",s=>{Item(s,"star","Všetky záložky",()=>ShowPages(bookmarks,"Záložky","bookmarks.json"));Item(s,"star","Pridať záložku",Bookmark,"Ctrl+D");Item(s,"folder","Lišta záložiek",ToggleBookmarkBar,"Ctrl+Shift+B");Item(s,"sync","Import z Chrome",ShowChromeImport);});
            Item(account,"puzzle","Rozšírenia",()=>_=ShowExtensions());
            Item(account,"trash","Vymazať údaje prehliadania",ShowPrivacySettings,"Ctrl+Shift+Del");
        }
        Heading("Nástroje a akcie");var zoom=Card();
        var zoomRow=new DockPanel{LastChildFill=true,Margin=new Thickness(5,0,5,0)};
        var zlabel=new TextBlock{Text="100 %",Foreground=White,Width=58,TextAlignment=TextAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
        void RefreshZoom(){zlabel.Text=(active?.Initialized==true&&active.IsHome==false?Math.Round(active.Web.ZoomFactor*100):100)+" %";}
        var controls=new StackPanel{Orientation=Orientation.Horizontal};DockPanel.SetDock(controls,Dock.Right);
        controls.Children.Add(MenuButton("−",()=>{ZoomPage(-1);RefreshZoom();},false));controls.Children.Add(zlabel);controls.Children.Add(MenuButton("+",()=>{ZoomPage(1);RefreshZoom();},false));controls.Children.Add(MenuButton(MenuIcon("fullscreen"),ToggleFullScreen));zoomRow.Children.Add(controls);
        var zoomTitle=new TextBlock{Text="Priblíženie",Foreground=White,VerticalAlignment=VerticalAlignment.Center,FontSize=12};zoomRow.Children.Add(zoomTitle);zoom.Children.Add(zoomRow);RefreshZoom();
        var tools=Card();
        Item(tools,"print","Tlač",PrintPage,"Ctrl+P");if(!privateMode)Item(tools,"globe","Preložiť verejnú stránku",TranslatePublicPage);
        Group(tools,"search","Nájsť a upraviť",s=>{Item(s,"search","Nájsť na stránke",ShowFind,"Ctrl+F");Item(s,"tab","Vyhľadať karty",ShowTabSearch,"Ctrl+Shift+A");});
        Group(tools,"monitor","Ďalšie nástroje",s=>{Item(s,"code","Vývojárske nástroje",OpenDevTools,"F12");Item(s,"sound","Stíšiť / zapnúť zvuk karty",()=>{if(active!=null)ToggleMute(active);});if(!privateMode){Item(s,"settings","Prispôsobiť domov",ShowHomeSettings);Item(s,"shield","Súkromie a výkon",ShowPrivacySettings);Item(s,"globe","Predvolený prehliadač",RegisterDefaultBrowser);}});
        if(!privateMode){
            var bottom=Card();Item(bottom,"settings","Nastavenia",ShowSettings);
            Group(bottom,"info","Pomocník",s=>{Item(s,"info","O prehliadači / WOLF Update",()=>ShowSettingsSection("O prehliadači"));Item(s,"keyboard","Klávesové skratky",ShowShortcuts);});Item(bottom,"exit","Ukončiť",Close);
        }else{Item(tools,"keyboard","Klávesové skratky",ShowShortcuts);Item(tools,"exit","Zavrieť súkromné okno",Close);}
        body.PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Escape){popup.IsOpen=false;e.Handled=true;}};
        popup.Closed+=(_,_)=>{if(mainMenuPopup==popup)mainMenuPopup=null;};
        popup.IsOpen=true;
    }
}
