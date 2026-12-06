using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace WolfBrowser;
internal sealed partial class Browser
{
    Button? tabSearchButton,bookmarkStar;
    Popup? tabSearchPopup;
    void RefreshBookmarkStar()
    {
        if(bookmarkStar==null)return;
        bool saved=!privateMode&&active?.IsHome==false&&bookmarks.Any(x=>x.Url==active.PendingUrl);
        bookmarkStar.Content=MenuIcon("star",saved?Green:White,18);bookmarkStar.Foreground=saved?Green:White;
        bookmarkStar.ToolTip=saved?"Stránka je uložená v záložkách":"Pridať záložku (Ctrl+D)";
    }
    void ShowTabSearch()
    {
        if(closing||tabSearchButton==null)return;
        if(fullScreen)ToggleFullScreen();
        if(tabSearchPopup?.IsOpen==true){tabSearchPopup.IsOpen=false;return;}
        var popup=new Popup{PlacementTarget=tabSearchButton,Placement=PlacementMode.Bottom,AllowsTransparency=true,StaysOpen=false,PopupAnimation=SystemParameters.MenuAnimation?PopupAnimation.Fade:PopupAnimation.None};
        tabSearchPopup=popup;
        var stack=new StackPanel{Width=350,Margin=new Thickness(12)};
        var heading=Detail("Vyhľadať karty",17);heading.Foreground=Green;stack.Children.Add(heading);
        var input=new TextBox{Background=Ink,Foreground=White,CaretBrush=White,BorderBrush=Hover,FontSize=14,Padding=new Thickness(9),Margin=new Thickness(0,8,0,8),ToolTip="Hľadať podľa názvu alebo adresy"};stack.Children.Add(input);
        var list=new ListBox{Background=Surface,Foreground=White,BorderThickness=new Thickness(0),MaxHeight=410};stack.Children.Add(list);
        void Fill(){
            list.Items.Clear();string q=input.Text.Trim();
            foreach(var t in tabs.Where(x=>!x.Closed&&(q.Length==0||x.Title.Text.Contains(q,StringComparison.CurrentCultureIgnoreCase)||(x.PendingUrl??"").Contains(q,StringComparison.OrdinalIgnoreCase)))){
                var line=new DockPanel{LastChildFill=true};
                var icon=new Image{Source=t.Favicon.Source,Width=18,Height=18,Margin=new Thickness(0,0,10,0),VerticalAlignment=VerticalAlignment.Center};
                DockPanel.SetDock(icon,Dock.Left);line.Children.Add(icon);
                var labels=new StackPanel();
                labels.Children.Add(new TextBlock{Text=(t==active?"● ":"")+t.Title.Text,Foreground=t==active?Green:White,TextTrimming=TextTrimming.CharacterEllipsis,FontSize=13});
                labels.Children.Add(new TextBlock{Text=t.PendingUrl??"Nová karta",Foreground=Muted,TextTrimming=TextTrimming.CharacterEllipsis,FontSize=11});
                line.Children.Add(labels);list.Items.Add(new ListBoxItem{Content=line,Tag=t,Foreground=White,Padding=new Thickness(7),HorizontalContentAlignment=HorizontalAlignment.Stretch});
            }
            if(list.Items.Count>0)list.SelectedIndex=0;
        }
        void Choose(){if(list.SelectedItem is ListBoxItem row&&row.Tag is Tab t&&!t.Closed){popup.IsOpen=false;Select(t);t.Header.BringIntoView();if(t.IsHome)address.Focus();else t.Web.Focus();}}
        input.TextChanged+=(_,_)=>Fill();
        input.PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Down){list.SelectedIndex=Math.Min(list.Items.Count-1,list.SelectedIndex+1);if(list.SelectedItem!=null)list.ScrollIntoView(list.SelectedItem);e.Handled=true;}else if(e.Key==Key.Up){list.SelectedIndex=Math.Max(0,list.SelectedIndex-1);if(list.SelectedItem!=null)list.ScrollIntoView(list.SelectedItem);e.Handled=true;}else if(e.Key==Key.Enter){Choose();e.Handled=true;}};
        list.MouseLeftButtonUp+=(_,_)=>Choose();
        stack.PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Escape){popup.IsOpen=false;e.Handled=true;}else if(e.Key==Key.Enter){Choose();e.Handled=true;}};
        popup.Child=new Border{Background=Surface,BorderBrush=Hover,BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(10),Child=stack};
        popup.Closed+=(_,_)=>{if(tabSearchPopup==popup)tabSearchPopup=null;};
        Fill();popup.IsOpen=true;Dispatcher.BeginInvoke(new Action(()=>input.Focus()));
    }
}
