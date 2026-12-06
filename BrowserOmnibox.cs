using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace WolfBrowser;
internal sealed partial class Browser
{
    sealed record OmniboxResult(string Title,string Subtitle,string? Url,Tab? Target=null,string? Mode=null,string Kind="search");
    Popup? omniPopup;
    ListBox? omniList;
    bool omniUpdating,omniEditing,omniSuppressCompletion;
    Border? omniAnchor;
    string? omniTyped;
    string? omniCompletedUrl;
    Tab? omniTab;
    void ConfigureOmnibox(Border anchor)
    {
        omniAnchor=anchor;
        address.TextChanged+=(_,_)=>{if(!omniUpdating&&address.IsKeyboardFocusWithin){omniEditing=true;omniTyped=null;omniCompletedUrl=null;bool complete=!omniSuppressCompletion;omniSuppressCompletion=false;UpdateSuggestions(complete);}};
        address.GotKeyboardFocus+=(_,_)=>{omniEditing=false;};
        address.LostKeyboardFocus+=(_,_)=>{omniEditing=false;omniTyped=null;omniCompletedUrl=null;HideSuggestions();};
    }
    void RefreshOmniboxAddress()
    {
        if(omniTab==active&&omniEditing&&address.IsKeyboardFocusWithin)return;
        omniTab=active;omniEditing=false;omniTyped=null;omniCompletedUrl=null;omniUpdating=true;
        try{address.Text=active?.SettingsPanel!=null?active.InternalAddress??"wolf://settings":active?.IsHome==false&&Allowed(active.PendingUrl)?active.PendingUrl!:"";HideSuggestions();}finally{omniUpdating=false;}
    }
    void HideSuggestions(){if(omniPopup!=null)omniPopup.IsOpen=false;}
    static string DisplayAddress(string? url)
    {
        if(string.IsNullOrEmpty(url))return "";
        return url.StartsWith("https://",StringComparison.OrdinalIgnoreCase)?url[8..].TrimEnd('/'):url.StartsWith("http://",StringComparison.OrdinalIgnoreCase)?url[7..].TrimEnd('/'):url;
    }
    IEnumerable<OmniboxResult> GetSuggestions(string text)
    {
        string q=text.Trim();if(q.Length==0)yield break;
        if(!privateMode&&IsPasswordManagerAddress(q)){yield return new OmniboxResult("Správca hesiel WOLF","wolf://password-manager","wolf://password-manager",Kind:"settings");yield break;}
        if(!privateMode&&IsSettingsAddress(q)){yield return new OmniboxResult("Nastavenia WOLF","wolf://settings","wolf://settings",Kind:"settings");yield break;}
        string[] modes={"@tabs","@bookmarks","@history"};
        if(q.StartsWith('@')&&!q.Contains(' ')){
            foreach(var mode in modes.Where(x=>x.StartsWith(q,StringComparison.OrdinalIgnoreCase)&&(x=="@tabs"||!privateMode)))
                yield return new OmniboxResult(mode,mode=="@tabs"?"Vyhľadávať otvorené karty":mode=="@bookmarks"?"Vyhľadávať záložky":"Vyhľadávať históriu",null,Mode:mode,Kind:"mode");
            yield break;
        }
        string? scope=modes.FirstOrDefault(x=>q.StartsWith(x+" ",StringComparison.OrdinalIgnoreCase));
        string term=scope==null?q:q[(scope.Length+1)..].Trim();
        if(privateMode&&scope!=null&&scope!="@tabs")yield break;
        bool Match(string? s)=>term.Length==0||(s??"").Contains(term,StringComparison.CurrentCultureIgnoreCase);
        int Rank(OmniboxResult r){
            if(term.Length==0)return 5;
            if(r.Url!=null&&Uri.TryCreate(r.Url,UriKind.Absolute,out var uri)){
                string host=uri.Host.StartsWith("www.",StringComparison.OrdinalIgnoreCase)?uri.Host[4..]:uri.Host;
                if(host.StartsWith(term,StringComparison.OrdinalIgnoreCase))return 0;
                if(DisplayAddress(r.Url).StartsWith(term,StringComparison.OrdinalIgnoreCase))return 1;
            }
            if(r.Title.StartsWith(term,StringComparison.CurrentCultureIgnoreCase))return 2;
            if(r.Target!=null)return 3;
            return 4;
        }
        var candidates=new List<OmniboxResult>();
        if(scope==null||scope=="@tabs")
            foreach(var t in tabs.Where(x=>!x.Closed&&x!=active&&(Match(x.Title.Text)||Match(x.PendingUrl))))
                candidates.Add(new OmniboxResult(t.Title.Text,DisplayAddress(t.PendingUrl),t.PendingUrl,t,Kind:"tab"));
        if(!privateMode&&(scope==null||scope=="@bookmarks"))
            foreach(var item in bookmarks.Where(x=>Allowed(x.Url)&&(Match(x.Title)||Match(x.Url))))
                candidates.Add(new OmniboxResult(string.IsNullOrWhiteSpace(item.Title)?item.Url:item.Title,DisplayAddress(item.Url),item.Url,Kind:"bookmark"));
        if(!privateMode&&(scope==null||scope=="@history"))
            foreach(var item in history.Where(x=>Allowed(x.Url)&&(Match(x.Title)||Match(x.Url))))
                candidates.Add(new OmniboxResult(string.IsNullOrWhiteSpace(item.Title)?item.Url:item.Title,DisplayAddress(item.Url),item.Url,Kind:"history"));
        var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var ranked=candidates.OrderBy(Rank).Where(x=>x.Url==null||seen.Add(x.Url)).Take(7).ToList();
        if(scope!=null){foreach(var r in ranked)yield return r;yield break;}
        bool direct=Allowed(q)||(!q.Any(char.IsWhiteSpace)&&q.Contains('.')&&Allowed("https://"+q));
        var input=new OmniboxResult(q,direct?DisplayAddress(ResolveAddress(q)):"Vyhľadávanie "+preferences.HomeSearch,ResolveAddress(q),Kind:direct?"web":"search");
        if(direct){yield return input;foreach(var r in ranked.Where(x=>x.Url!=input.Url))yield return r;yield break;}
        foreach(var r in ranked.Where(x=>Rank(x)<2).Take(1))yield return r;
        yield return input;
        foreach(var r in ranked.Skip(ranked.Count>0&&Rank(ranked[0])<2?1:0))yield return r;
    }
    void UpdateSuggestions(bool complete=false)
    {
        string raw=omniTyped??address.Text;
        var results=GetSuggestions(raw).Take(8).ToArray();
        if(results.Length==0){HideSuggestions();return;}
        if(omniPopup==null){
            omniList=new ListBox{Background=Brushes.Transparent,Foreground=White,BorderThickness=new Thickness(0),Focusable=false,IsTabStop=false,HorizontalContentAlignment=HorizontalAlignment.Stretch,Padding=new Thickness(0)};
            var presenter=new FrameworkElementFactory(typeof(ItemsPresenter));omniList.Template=new ControlTemplate(typeof(ListBox)){VisualTree=presenter};
            var panel=new FrameworkElementFactory(typeof(StackPanel));omniList.ItemsPanel=new ItemsPanelTemplate(panel);
            var border=new FrameworkElementFactory(typeof(Border));border.SetValue(Border.CornerRadiusProperty,new CornerRadius(17));border.SetBinding(Border.BackgroundProperty,new System.Windows.Data.Binding("Background"){RelativeSource=new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent)});border.SetValue(Border.PaddingProperty,new Thickness(12,5,12,5));
            var cp=new FrameworkElementFactory(typeof(ContentPresenter));cp.SetValue(ContentPresenter.HorizontalAlignmentProperty,HorizontalAlignment.Stretch);cp.SetValue(ContentPresenter.VerticalAlignmentProperty,VerticalAlignment.Center);border.AppendChild(cp);
            var template=new ControlTemplate(typeof(ListBoxItem)){VisualTree=border};
            foreach(var property in new[]{ListBoxItem.IsSelectedProperty,ListBoxItem.IsMouseOverProperty}){var trigger=new Trigger{Property=property,Value=true};trigger.Setters.Add(new Setter(Control.BackgroundProperty,B("#363C40")));template.Triggers.Add(trigger);}
            var style=new Style(typeof(ListBoxItem));style.Setters.Add(new Setter(Control.TemplateProperty,template));style.Setters.Add(new Setter(Control.BackgroundProperty,Brushes.Transparent));style.Setters.Add(new Setter(FrameworkElement.HeightProperty,35.0));style.Setters.Add(new Setter(Control.HorizontalContentAlignmentProperty,HorizontalAlignment.Stretch));omniList.ItemContainerStyle=style;
            omniPopup=new Popup{PlacementTarget=(FrameworkElement?)omniAnchor??address,Placement=PlacementMode.Bottom,AllowsTransparency=true,StaysOpen=true,PopupAnimation=PopupAnimation.None,VerticalOffset=-1,
                Child=new Border{Background=B("#202428"),BorderBrush=B("#343B40"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(0,0,14,14),Padding=new Thickness(5,5,5,9),Child=omniList}};
        }
        omniList!.Width=Math.Max(180,(omniAnchor?.ActualWidth??address.ActualWidth)-12);
        omniList.Items.Clear();
        foreach(var result in results){
            var line=new Grid();line.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(28)});line.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});line.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});line.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
            var source=result.Target?.Favicon.Source??tabs.FirstOrDefault(t=>result.Url!=null&&t.PendingUrl==result.Url)?.Favicon.Source;
            if(source!=null){line.Children.Add(new Image{Source=source,Width=16,Height=16,HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Center});}
            else line.Children.Add(new TextBlock{Text=result.Kind switch{"bookmark"=>"★","history"=>"◷","tab"=>"▣","settings"=>"⚙","web"=>"◎",_=>"⌕"},Foreground=result.Kind=="bookmark"?Green:Muted,FontSize=17,VerticalAlignment=VerticalAlignment.Center});
            var title=new TextBlock{Text=result.Title,Foreground=White,FontSize=13,TextTrimming=TextTrimming.CharacterEllipsis,MaxWidth=Math.Max(85,omniList.Width*0.43),VerticalAlignment=VerticalAlignment.Center};Grid.SetColumn(title,1);line.Children.Add(title);
            var sub=new TextBlock{Text=string.IsNullOrEmpty(result.Subtitle)?"":" – "+result.Subtitle,Foreground=result.Kind=="search"||result.Kind=="mode"?Muted:B("#8BB4FF"),FontSize=12,TextTrimming=TextTrimming.CharacterEllipsis,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(5,0,8,0)};Grid.SetColumn(sub,2);line.Children.Add(sub);
            if(result.Target!=null){var pill=new Border{BorderBrush=B("#697177"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(6),Padding=new Thickness(8,3,8,3),Child=new TextBlock{Text="Prejsť na túto kartu",Foreground=White,FontSize=11}};Grid.SetColumn(pill,3);line.Children.Add(pill);}
            var row=new ListBoxItem{Content=line,Tag=result,Focusable=false,IsTabStop=false};
            row.PreviewMouseLeftButtonDown+=(_,e)=>{e.Handled=true;CommitSuggestion(result,false);};
            omniList.Items.Add(row);
        }
        // Only select a website automatically if it actually completes the typed address.
        int selected=Array.FindIndex(results,r=>r.Kind=="search"||r.Kind=="web");
        if(selected<0)selected=0;
        if(complete&&!raw.Any(char.IsWhiteSpace)&&!raw.StartsWith('@')&&!raw.Contains("://")&&address.CaretIndex==address.Text.Length){
            for(int i=0;i<results.Length;i++){
                var r=results[i];if(r.Kind=="search"||r.Kind=="mode"||!Allowed(r.Url))continue;
                string display=DisplayAddress(r.Url);
                if(display.StartsWith("www.",StringComparison.OrdinalIgnoreCase)&&!raw.StartsWith("www.",StringComparison.OrdinalIgnoreCase))display=display[4..];
                if(display.Length<=raw.Length||!display.StartsWith(raw,StringComparison.OrdinalIgnoreCase))continue;
                omniTyped=raw;omniCompletedUrl=r.Url;omniUpdating=true;
                try{address.Text=raw+display[raw.Length..];address.Select(raw.Length,display.Length-raw.Length);}finally{omniUpdating=false;}
                selected=i;break;
            }
        }
        omniList.SelectedIndex=selected;
        omniPopup.IsOpen=true;
    }
    bool TryCommitSuggestion(bool newTab)
    {
        if(omniPopup?.IsOpen!=true||omniList?.SelectedItem is not ListBoxItem row||row.Tag is not OmniboxResult result)return false;
        CommitSuggestion(result,newTab);return true;
    }
    void CommitSuggestion(OmniboxResult result,bool newTab)
    {
        HideSuggestions();omniTyped=null;omniCompletedUrl=null;
        if(result.Mode!=null){address.Text=result.Mode+" ";address.CaretIndex=address.Text.Length;address.Focus();UpdateSuggestions();return;}
        omniEditing=false;
        if(!privateMode&&IsPasswordManagerAddress(result.Url)){if(newTab)_=AddTab("wolf://password-manager");else ShowPasswordVault();return;}
        if(!privateMode&&IsSettingsAddress(result.Url)){if(newTab)_=AddTab("wolf://settings");else ShowSettings();return;}
        if(result.Target is{} t&&!t.Closed&&!newTab){Select(t);t.Header.BringIntoView();if(t.IsHome)address.Focus();else t.Web.Focus();return;}
        if(newTab){_=AddTab(result.Url);return;}
        if(active!=null&&Allowed(result.Url)){NavigateTab(active,result.Url!);active.Web.Focus();}
    }
    bool HandleOmniboxKey(KeyEventArgs e)
    {
        if(!address.IsKeyboardFocusWithin)return false;
        var key=e.Key==Key.System?e.SystemKey:e.Key;var mods=Keyboard.Modifiers;
        if(key==Key.Back||key==Key.Delete)omniSuppressCompletion=true;
        else omniSuppressCompletion=false;
        if(mods==ModifierKeys.Control&&key==Key.Enter){
            e.Handled=true;string input=address.Text.Trim();
            if(input.Length>0&&!input.Any(char.IsWhiteSpace)&&!input.Contains('.')&&!input.Contains('/')&&!input.Contains(':')&&Allowed("https://www."+input+".com")){
                HideSuggestions();omniEditing=false;if(active!=null){NavigateTab(active,"https://www."+input+".com");active.Web.Focus();}
            }else Go();return true;
        }
        if(key==Key.Enter&&(mods==ModifierKeys.None||mods==ModifierKeys.Alt)){
            e.Handled=true;if(!e.IsRepeat){if(mods==ModifierKeys.Alt)OpenAddressInNewTab();else Go();}return true;
        }
        if(omniPopup?.IsOpen!=true||omniList==null||mods!=ModifierKeys.None)return false;
        if(key==Key.Escape){if(omniTyped!=null){omniUpdating=true;try{address.Text=omniTyped;address.CaretIndex=address.Text.Length;}finally{omniUpdating=false;}omniTyped=null;omniCompletedUrl=null;}HideSuggestions();e.Handled=true;return true;}
        if(key==Key.Tab&&omniList.SelectedItem is ListBoxItem item&&item.Tag is OmniboxResult result&&result.Mode!=null){CommitSuggestion(result,false);e.Handled=true;return true;}
        if(key==Key.Down||key==Key.Up){
            if(omniTyped!=null){omniUpdating=true;try{address.Text=omniTyped;address.CaretIndex=address.Text.Length;}finally{omniUpdating=false;}omniTyped=null;omniCompletedUrl=null;}
            omniList.SelectedIndex=Math.Clamp(omniList.SelectedIndex+(key==Key.Down?1:-1),0,omniList.Items.Count-1);
            if(omniList.SelectedItem!=null)omniList.ScrollIntoView(omniList.SelectedItem);e.Handled=true;return true;
        }
        return false;
    }
    void PrintPage(){if(active?.IsHome==false&&Core is{} c)c.ShowPrintUI();}
    void OpenDevTools(){if(active?.IsHome==false)Core?.OpenDevToolsWindow();}
}
