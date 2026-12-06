using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace WolfBrowser;
internal sealed partial class Browser
{
    Button? profileButton;
    Popup? profilePopup;
    void OpenNamedProfile(LocalProfile profile)
    {
        if(profile.Id==(profileId??""))return;
        try{
            var info=new ProcessStartInfo(Environment.ProcessPath??throw new InvalidOperationException("Chýba EXE.")){UseShellExecute=false};
            if(profile.Id.Length>0){info.ArgumentList.Add("--profile");info.ArgumentList.Add(profile.Id);}
            using var proc=Process.Start(info)??throw new InvalidOperationException("Profil sa nepodarilo spustiť.");
        }catch(Exception ex){MessageBox.Show(this,ex.Message,"WOLF – profily");}
    }
    void EditActiveProfile()
    {
        if(privateMode)return;
        var d=Dialog("Upraviť profil | WOLF Browser",440,260);
        var s=new StackPanel{Margin=new Thickness(22)};d.Content=s;
        s.Children.Add(Detail("Názov profilu",20));
        var input=new TextBox{Text=profileLabel,MaxLength=60,Background=Surface,Foreground=White,CaretBrush=White,Padding=new Thickness(10),Margin=new Thickness(0,8,0,8)};s.Children.Add(input);
        s.Children.Add(SettingsAction("Uložiť názov",()=>{
            string title=input.Text.Trim();if(title.Length==0)return;
            try{
                if(LocalProfiles().Any(x=>x.Id!=(profileId??"")&&string.Equals(x.Name,title,StringComparison.OrdinalIgnoreCase))){MessageBox.Show(d,"Profil s týmto názvom už existuje.");return;}
                var updated=new LocalProfile(profileId??"",title);
                Save("profile.json",updated);
                // Read back before updating the display; Save handles IO errors internally.
                if(Read("profile.json",new LocalProfile(profileId??"",profileLabel)).Name!=title)return;
                profileLabel=title;if(profileButton!=null)profileButton.ToolTip="Profily: "+title;d.Close();
            }catch(Exception ex){MessageBox.Show(d,ex.Message,"WOLF – profily");}
        }));d.ShowDialog();
    }
    void ShowProfiles()
    {
        if(privateMode||closing)return;
        if(profileButton==null){ManageProfiles();return;}
        if(profilePopup?.IsOpen==true){profilePopup.IsOpen=false;return;}
        var popup=new Popup{PlacementTarget=profileButton,Placement=PlacementMode.Bottom,HorizontalOffset=-284,VerticalOffset=5,AllowsTransparency=true,StaysOpen=false,PopupAnimation=SystemParameters.MenuAnimation?PopupAnimation.Fade:PopupAnimation.None};profilePopup=popup;
        var stack=new StackPanel{Width=312};
        var frame=new Border{Background=B("#202428"),BorderBrush=Hover,BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(14),Padding=new Thickness(10),Child=stack};
        popup.Child=new ScrollViewer{Content=frame,MaxHeight=Math.Max(260,SystemParameters.WorkArea.Height-110),VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
        void Run(Action action){popup.IsOpen=false;Dispatcher.BeginInvoke(new Action(()=>RunShortcut(action)));}
        void Rule(){stack.Children.Add(new Border{Height=1,Background=Hover,Margin=new Thickness(0,9,0,9)});}
        void Row(string glyph,string label,Action action){
            var line=new DockPanel{LastChildFill=true};var icon=MenuIcon(glyph,Green,18);icon.Margin=new Thickness(0,0,12,0);DockPanel.SetDock(icon,Dock.Left);line.Children.Add(icon);
            line.Children.Add(new TextBlock{Text=label,Foreground=White,FontSize=13,TextWrapping=TextWrapping.Wrap,VerticalAlignment=VerticalAlignment.Center});
            var btn=new Button{Content=line,Foreground=White,Background=Brushes.Transparent,Template=SettingsButtonTemplate(),Padding=new Thickness(10,9,10,9),HorizontalContentAlignment=HorizontalAlignment.Stretch,Cursor=Cursors.Hand};btn.Click+=(_,_)=>Run(action);stack.Children.Add(btn);
        }
        var card=new StackPanel{Margin=new Thickness(10,16,10,16),HorizontalAlignment=HorizontalAlignment.Stretch};
        var avatar=new Border{Width=68,Height=68,CornerRadius=new CornerRadius(34),Background=B("#314238"),BorderBrush=Green,BorderThickness=new Thickness(1),HorizontalAlignment=HorizontalAlignment.Center,Child=WolfMark(42)};card.Children.Add(avatar);
        card.Children.Add(new TextBlock{Text=profileLabel,Foreground=White,FontSize=18,FontWeight=FontWeights.SemiBold,TextAlignment=TextAlignment.Center,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,10,0,3)});
        card.Children.Add(new TextBlock{Text="Lokálny profil WOLF",Foreground=Muted,FontSize=12,TextAlignment=TextAlignment.Center});
        stack.Children.Add(new Border{Background=B("#30363B"),CornerRadius=new CornerRadius(11),Child=card,Margin=new Thickness(0,0,0,7)});
        Row("key","Heslá a automatické vypĺňanie",()=>ShowSettingsSection("Heslá a automatické vypĺňanie"));
        Row("sync","WOLF Sync",ShowWolfSync);
        Row("user","Upraviť profil",EditActiveProfile);
        Row("settings","Nastavenia profilu",ShowSettings);
        Rule();
        stack.Children.Add(new TextBlock{Text="Ďalšie profily WOLF",Foreground=White,FontSize=13,FontWeight=FontWeights.SemiBold,Margin=new Thickness(9,3,0,5)});
        var others=LocalProfiles().Where(x=>x.Id!=(profileId??"")).ToArray();
        if(others.Length==0)stack.Children.Add(new TextBlock{Text="Zatiaľ nemáš ďalšie profily.",Foreground=Muted,FontSize=12,Margin=new Thickness(10,4,0,8)});
        foreach(var profile in others)Row("user",profile.Name,()=>OpenNamedProfile(profile));
        Rule();
        Row("plus","Pridať profil",CreateProfileDialog);
        Row("private","Otvoriť hosťa (súkromné okno)",OpenPrivate);
        Row("settings","Spravovať profily",ManageProfiles);
        stack.PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Escape){popup.IsOpen=false;e.Handled=true;}};
        popup.Closed+=(_,_)=>{if(profilePopup==popup)profilePopup=null;};popup.IsOpen=true;
    }
    void CreateProfileDialog()
    {
        var d=Dialog("Pridať profil | WOLF Browser",440,310);
        var s=new StackPanel{Margin=new Thickness(24)};d.Content=s;
        s.Children.Add(Detail("Vytvoriť nový profil",22));s.Children.Add(Detail("Nový profil má vlastné záložky, históriu a údaje stránok.",13));
        var input=new TextBox{MaxLength=60,Background=Surface,Foreground=White,CaretBrush=White,Padding=new Thickness(10),Margin=new Thickness(0,12,0,8),ToolTip="Názov profilu"};s.Children.Add(input);
        var msg=Detail("",12);msg.Foreground=Muted;s.Children.Add(msg);
        s.Children.Add(SettingsAction("Vytvoriť a otvoriť profil",()=>{
            string name=input.Text.Trim();if(name.Length==0){msg.Text="Zadaj názov profilu.";return;}
            try{
                if(LocalProfiles().Any(x=>string.Equals(x.Name,name,StringComparison.OrdinalIgnoreCase))){msg.Text="Profil s týmto názvom už existuje.";return;}
                var profile=new LocalProfile(Guid.NewGuid().ToString("N"),name);
                var dir=Path.Combine(BaseFolder,"Profiles",profile.Id);Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir,"profile.json"),JsonSerializer.Serialize(profile));
                d.Close();OpenNamedProfile(profile);
            }catch(Exception ex){msg.Text=ex.Message;}
        }));d.ShowDialog();
    }
}
