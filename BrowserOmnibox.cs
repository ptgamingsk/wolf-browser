using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace WolfBrowser;
internal sealed partial class Browser
{
    sealed record OmniboxResult(string Title,string Subtitle,string? Url,Tab? Target=null,string? Mode=null);
    Popup? omniPopup;
    ListBox? omniList;
    bool omniUpdating,omniEditing;
    Tab? omniTab;
    void ConfigureOmnibox()
    {
        address.TextChanged+=(_,_)=>{if(!omniUpdating&&address.IsKeyboardFocusWithin){omniEditing=true;UpdateSuggestions();}};
        address.GotKeyboardFocus+=(_,_)=>{omniEditing=false;};
        address.LostKeyboardFocus+=(_,_)=>{omniEditing=false;HideSuggestions();};
    }
    void RefreshOmniboxAddress()
    {
        if(omniTab==active&&omniEditing&&address.IsKeyboardFocusWithin)return;
        omniTab=active;omniEditing=false;omniUpdating=true;
        try{address.Text=active?.SettingsPanel!=null?"wolf://settings":active?.IsHome==false&&Allowed(active.PendingUrl)?active.PendingUrl!:"";HideSuggestions();}finally{omniUpdating=false;}
    }
    void HideSuggestions(){if(omniPopup!=null)omniPopup.IsOpen=false;}
    IEnumerable<OmniboxResult> GetSuggestions(string text)
    {
        string q=text.Trim();if(q.Length==0)yield break;
        if(!privateMode&&IsSettingsAddress(q)){yield return new OmniboxResult("Nastavenia WOLF","wolf://settings","wolf://settings");yield break;}
        string[] modes={"@tabs","@bookmarks","@history"};
        if(q.StartsWith('@')&&!q.Contains(' ')){
            foreach(var mode in modes.Where(x=>x.StartsWith(q,StringComparison.OrdinalIgnoreCase)&&(x=="@tabs"||!privateMode)))
                yield return new OmniboxResult(mode,mode=="@tabs"?"Vyhľadávať otvorené karty":mode=="@bookmarks"?"Vyhľadávať záložky":"Vyhľadávať históriu",null,Mode:mode);
            yield break;
        }
        string? scope=modes.FirstOrDefault(x=>q.StartsWith(x+" ",StringComparison.OrdinalIgnoreCase));
        string term=scope==null?q:q[(scope.Length+1)..].Trim();
        if(privateMode&&scope!=null&&scope!="@tabs")yield break;
        bool Match(string? s)=>term.Length==0||(s??"").Contains(term,StringComparison.CurrentCultureIgnoreCase);
        var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if(scope==null){
            string url=ResolveAddress(q);
            bool direct=Allowed(q)||(!q.Any(char.IsWhiteSpace)&&q.Contains('.')&&Allowed("https://"+q));
            yield return new OmniboxResult(q,direct?"Otvoriť adresu":"Vyhľadať cez "+preferences.HomeSearch,url);
            seen.Add(url);
        }
        if(scope==null||scope=="@tabs"){
            foreach(var t in tabs.Where(x=>!x.Closed&&x!=active&&(Match(x.Title.Text)||Match(x.PendingUrl))).Take(5)){
                yield return new OmniboxResult(t.Title.Text,"Prepnúť na kartu • "+(t.PendingUrl??"Nová karta"),t.PendingUrl,t);
                if(t.PendingUrl!=null)seen.Add(t.PendingUrl);
            }
        }
        if(!privateMode&&(scope==null||scope=="@bookmarks")){
            foreach(var item in bookmarks.Where(x=>Allowed(x.Url)&&(Match(x.Title)||Match(x.Url))).Take(8))
                if(seen.Add(item.Url))yield return new OmniboxResult(string.IsNullOrWhiteSpace(item.Title)?item.Url:item.Title,"Záložka • "+item.Url,item.Url);
        }
        if(!privateMode&&(scope==null||scope=="@history")){
            foreach(var item in history.Where(x=>Allowed(x.Url)&&(Match(x.Title)||Match(x.Url))).Take(20))
                if(seen.Add(item.Url))yield return new OmniboxResult(string.IsNullOrWhiteSpace(item.Title)?item.Url:item.Title,"História • "+item.Url,item.Url);
        }
    }
    void UpdateSuggestions()
    {
        var results=GetSuggestions(address.Text).Take(10).ToArray();
        if(results.Length==0){HideSuggestions();return;}
        if(omniPopup==null){
            omniList=new ListBox{Background=Surface,Foreground=White,BorderThickness=new Thickness(0),Focusable=false,IsTabStop=false,MaxHeight=390,HorizontalContentAlignment=HorizontalAlignment.Stretch};
            omniPopup=new Popup{PlacementTarget=address,Placement=PlacementMode.Bottom,AllowsTransparency=true,StaysOpen=true,PopupAnimation=PopupAnimation.None,
                Child=new Border{Background=Surface,BorderBrush=Hover,BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(10),Padding=new Thickness(5),Child=omniList}};
        }
        omniList!.Width=Math.Max(180,address.ActualWidth);
        omniList.Items.Clear();
        foreach(var result in results){
            var labels=new StackPanel{Margin=new Thickness(6,3,6,3)};
            labels.Children.Add(new TextBlock{Text=result.Title,Foreground=White,FontSize=14,TextTrimming=TextTrimming.CharacterEllipsis});
            labels.Children.Add(new TextBlock{Text=result.Subtitle,Foreground=Muted,FontSize=11,TextTrimming=TextTrimming.CharacterEllipsis});
            var row=new ListBoxItem{Content=labels,Tag=result,Focusable=false,IsTabStop=false,Padding=new Thickness(3)};
            row.PreviewMouseLeftButtonDown+=(_,e)=>{e.Handled=true;CommitSuggestion(result,false);};
            omniList.Items.Add(row);
        }
        omniList.SelectedIndex=0;
        omniPopup.IsOpen=true;
    }
    bool TryCommitSuggestion(bool newTab)
    {
        if(omniPopup?.IsOpen!=true||omniList?.SelectedItem is not ListBoxItem row||row.Tag is not OmniboxResult result)return false;
        CommitSuggestion(result,newTab);return true;
    }
    void CommitSuggestion(OmniboxResult result,bool newTab)
    {
        HideSuggestions();
        if(result.Mode!=null){address.Text=result.Mode+" ";address.CaretIndex=address.Text.Length;address.Focus();UpdateSuggestions();return;}
        omniEditing=false;
        if(!privateMode&&IsSettingsAddress(result.Url)){if(newTab)_=AddTab("wolf://settings");else ShowSettings();return;}
        if(result.Target is{} t&&!t.Closed&&!newTab){Select(t);t.Header.BringIntoView();if(t.IsHome)address.Focus();else t.Web.Focus();return;}
        if(newTab){_=AddTab(result.Url);return;}
        if(active!=null&&Allowed(result.Url)){NavigateTab(active,result.Url!);active.Web.Focus();}
    }
    bool HandleOmniboxKey(KeyEventArgs e)
    {
        if(!address.IsKeyboardFocusWithin)return false;
        var key=e.Key==Key.System?e.SystemKey:e.Key;var mods=Keyboard.Modifiers;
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
        if(key==Key.Escape){HideSuggestions();e.Handled=true;return true;}
        if(key==Key.Tab&&omniList.SelectedItem is ListBoxItem item&&item.Tag is OmniboxResult result&&result.Mode!=null){CommitSuggestion(result,false);e.Handled=true;return true;}
        if(key==Key.Down||key==Key.Up){
            omniList.SelectedIndex=Math.Clamp(omniList.SelectedIndex+(key==Key.Down?1:-1),0,omniList.Items.Count-1);
            if(omniList.SelectedItem!=null)omniList.ScrollIntoView(omniList.SelectedItem);e.Handled=true;return true;
        }
        return false;
    }
    void PrintPage(){if(active?.IsHome==false&&Core is{} c)c.ShowPrintUI();}
    void OpenDevTools(){if(active?.IsHome==false)Core?.OpenDevToolsWindow();}
}
