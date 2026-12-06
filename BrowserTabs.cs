using Microsoft.Web.WebView2.Core;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace WolfBrowser;
internal sealed partial class Browser
{
    sealed record SessionTab(string? Url,bool Pinned);
    sealed record TabSession(List<SessionTab> Tabs,int ActiveIndex);
    readonly Stack<SessionTab> recentlyClosed=new();
    readonly string tabDragFormat="WOLF-Browser-Tab-"+Guid.NewGuid().ToString("N");
    void ConfigureTab(Tab t)
    {
        Point start=new();bool pressed=false;
        t.Header.MouseLeftButtonDown+=(_,e)=>{if(IsOnElement(t.CloseButton,e))return;Select(t);start=e.GetPosition(t.Header);pressed=true;t.Header.CaptureMouse();e.Handled=true;};
        t.Header.MouseLeftButtonUp+=(_,_)=>{pressed=false;if(t.Header.IsMouseCaptured)t.Header.ReleaseMouseCapture();};
        t.Header.LostMouseCapture+=(_,_)=>pressed=false;
        t.Header.MouseLeave+=(_,_)=>{if(Mouse.LeftButton!=MouseButtonState.Pressed)pressed=false;};
        t.Header.MouseMove+=(_,e)=>{
            if(!pressed||e.LeftButton!=MouseButtonState.Pressed){pressed=false;return;}
            var pt=e.GetPosition(t.Header);
            if(Math.Abs(pt.X-start.X)<SystemParameters.MinimumHorizontalDragDistance&&Math.Abs(pt.Y-start.Y)<SystemParameters.MinimumVerticalDragDistance)return;
            pressed=false;if(t.Header.IsMouseCaptured)t.Header.ReleaseMouseCapture();int index=tabs.IndexOf(t);if(index>=0)DragOrDetach(t,index);
        };
        t.Header.AllowDrop=true;
        t.Header.DragOver+=(_,e)=>{e.Effects=DragDropEffects.None;if(e.Data.GetDataPresent(tabDragFormat)&&int.TryParse(e.Data.GetData(tabDragFormat) as string,out int i)&&i>=0&&i<tabs.Count&&tabs[i].Pinned==t.Pinned)e.Effects=DragDropEffects.Move;e.Handled=true;};
        t.Header.Drop+=(_,e)=>{
            if(e.Data.GetDataPresent(tabDragFormat)&&int.TryParse(e.Data.GetData(tabDragFormat) as string,out int i)&&i>=0&&i<tabs.Count&&tabs[i].Pinned==t.Pinned){
                localTabDrop=true;var item=tabs[i];int target=tabs.IndexOf(t);if(i!=target){tabs.RemoveAt(i);tabs.Insert(target,item);strip.Children.Remove(item.Header);strip.Children.Insert(target,item.Header);}
            e.Effects=DragDropEffects.Move;}else e.Effects=DragDropEffects.None;e.Handled=true;
        };
        t.Header.MouseDown+=(_,e)=>{if(e.ChangedButton==MouseButton.Middle&&!t.Pinned){CloseTab(t);e.Handled=true;}};
        t.Header.MouseRightButtonUp+=(_,e)=>{ShowTabMenu(t);e.Handled=true;};
    }
    void ShowTabMenu(Tab t)
    {
        var menu=DarkMenu(t.Header);
        void Item(string text,Action action){var m=DarkItem(text);m.Click+=(_,_)=>action();menu.Items.Add(m);}
        Item("Nová karta",()=>_=AddTab());
        Item(t.Initialized&&t.Web.CoreWebView2.IsMuted?"Zapnúť zvuk karty":"Stíšiť kartu",()=>ToggleMute(t));
        Item("Duplikovať kartu",()=>_=AddTab(t.SettingsPanel!=null?"wolf://settings":t.IsHome?null:t.PendingUrl));
        if(t.SettingsPanel==null)Item("Presunúť kartu do nového okna",()=>DetachTab(t));
        Item(t.Pinned?"Odopnúť kartu":"Pripnúť kartu",()=>TogglePinned(t));
        Item("Obnoviť zatvorenú kartu",ReopenTab);
        Item("Zavrieť kartu",()=>CloseTab(t));
        Item("Zavrieť ostatné nepripnuté karty",()=>{Select(t);foreach(var other in tabs.Where(x=>x!=t&&!x.Pinned).ToArray())CloseTab(other);});
        menu.IsOpen=true;
    }
    void ApplyPinned(Tab t)
    {
        t.Header.Width=t.Pinned?48:190;t.Header.Padding=t.Pinned?new Thickness(11,0,0,0):new Thickness(9,0,3,0);
        t.Title.Visibility=t.Pinned?Visibility.Collapsed:Visibility.Visible;t.CloseButton.Visibility=t.Pinned?Visibility.Collapsed:Visibility.Visible;
    }
    void TogglePinned(Tab t)
    {
        tabs.Remove(t);strip.Children.Remove(t.Header);t.Pinned=!t.Pinned;
        int i=tabs.TakeWhile(x=>x.Pinned).Count();tabs.Insert(i,t);strip.Children.Insert(i,t.Header);ApplyPinned(t);t.Header.BringIntoView();
    }
    void RememberClosed(Tab t)
    {
        if(privateMode||t.IsHome||!Allowed(t.PendingUrl))return;
        if(recentlyClosed.Count>=30){var keep=recentlyClosed.Take(29).Reverse().ToArray();recentlyClosed.Clear();foreach(var x in keep)recentlyClosed.Push(x);}
        recentlyClosed.Push(new SessionTab(t.PendingUrl,t.Pinned));
    }
    void ReopenTab(){if(recentlyClosed.TryPop(out var t))_=AddTab(t.Url,t.Pinned);}
    void SaveSession()
    {
        if(privateMode||!preferences.RestoreTabs)return;
        try{
            var snapshot=tabs.Take(20).Select(t=>new SessionTab(t.IsHome?null:t.PendingUrl,t.Pinned)).ToList();
            int i=Math.Clamp(active==null?0:tabs.IndexOf(active),0,Math.Max(0,snapshot.Count-1));
            Save("session.json",new TabSession(snapshot,i));
        }catch{}
    }
    async Task RestoreSession(string? initialUrl)
    {
        if(Allowed(initialUrl)){await AddTab(initialUrl);return;}
        var s=preferences.RestoreTabs?Read("session.json",new TabSession(new(),0)):new TabSession(new(),0);
        if(s.Tabs==null||s.Tabs.Count==0){await AddTab();return;}
        foreach(var t in s.Tabs.Take(20)){if(closing)break;if(t!=null)await AddTab(Allowed(t.Url)?t.Url:null,t.Pinned,foreground:false);}
        if(!closing&&tabs.Count>0)Select(tabs[Math.Clamp(s.ActiveIndex,0,tabs.Count-1)]);
    }
    void RefreshTabVisibility()
    {
        foreach(var t in tabs)
        {
            bool selected=t==active;
            if(selected&&t.Initialized)try{t.Web.CoreWebView2.Resume();}catch{}
            t.Web.Visibility=selected&&!t.IsHome&&t.SettingsPanel==null?Visibility.Visible:Visibility.Collapsed;
            t.HomePanel.Visibility=selected&&t.IsHome&&t.SettingsPanel==null?Visibility.Visible:Visibility.Collapsed;
            if(t.SettingsPanel!=null)t.SettingsPanel.Visibility=selected?Visibility.Visible:Visibility.Collapsed;
            t.Header.Background=selected?Surface:Bar;t.Title.Foreground=selected?White:Muted;
        }
    }
    void SetHome(Tab t,bool value)
    {
        RemoveSettings(t);t.IsHome=value;
        if(!value&&Allowed(t.PendingUrl))PrepareSiteIcon(t,t.PendingUrl!);
        if(value){t.IconOrigin=null;t.Favicon.Source=null;t.DefaultIcon.Child=WolfMark(16);t.Title.Text="Nová karta";t.Header.ToolTip="Nová karta";t.Favicon.Visibility=Visibility.Collapsed;t.DefaultIcon.Visibility=Visibility.Visible;}
        RefreshTabVisibility();
        if(t==active){if(value)Title="Nová karta | "+profileLabel+" | WOLF Browser";RefreshNav();}
    }
    void NavigateTab(Tab t,string dest)
    {
        if(t.Closed||!Allowed(dest))return;t.PendingUrl=dest;if(t.Initialized)try{t.Web.CoreWebView2.Resume();}catch{}SetHome(t,false);
        if(t.Initialized)t.Web.CoreWebView2.Navigate(dest);
    }
    void GoBack()
    {
        if(active==null||active.IsHome)return;
        if(Core?.CanGoBack==true){Core.GoBack();}else Home();
    }
    readonly Dictionary<string,ImageSource> faviconCache=new(StringComparer.OrdinalIgnoreCase);
    void PrepareSiteIcon(Tab t,string dest)
    {
        if(!Uri.TryCreate(dest,UriKind.Absolute,out var uri))return;
        string origin=uri.GetLeftPart(UriPartial.Authority);
        if(t.IconOrigin==origin&&t.Favicon.Source!=null)return;
        t.IconOrigin=origin;t.Favicon.Source=null;t.Favicon.Visibility=Visibility.Collapsed;
        t.DefaultIcon.Child=MenuIcon("globe",Muted,16);t.DefaultIcon.Visibility=Visibility.Visible;
        if(faviconCache.TryGetValue(origin,out var image)){t.Favicon.Source=image;t.Favicon.Visibility=Visibility.Visible;t.DefaultIcon.Visibility=Visibility.Collapsed;}
    }
    async Task RefreshFaviconAfterLoad(Tab t)
    {
        string? url=t.PendingUrl;
        foreach(int delay in new[]{0,350,1200})
        {
            if(delay>0)await Task.Delay(delay);
            if(t.Closed||t.IsHome||t.PendingUrl!=url)return;
            await RefreshFavicon(t);
            if(t.Favicon.Source!=null)return;
        }
    }
    async Task RefreshFavicon(Tab t)
    {
        if(t.Closed||t.IsHome||!t.Initialized||!Allowed(t.PendingUrl))return;
        string? url=t.PendingUrl;
        PrepareSiteIcon(t,url!);
        try{
            using var stream=await t.Web.CoreWebView2.GetFaviconAsync(CoreWebView2FaviconImageFormat.Png);
            if(t.Closed||t.IsHome||t.PendingUrl!=url||stream==null)return;
            if(stream.CanSeek)stream.Position=0;
            using var data=new System.IO.MemoryStream();await stream.CopyToAsync(data);
            if(data.Length==0||data.Length>1024*1024||t.Closed||t.IsHome||t.PendingUrl!=url)return;
            data.Position=0;
            var bitmap=new BitmapImage();bitmap.BeginInit();bitmap.CacheOption=BitmapCacheOption.OnLoad;bitmap.DecodePixelWidth=32;bitmap.StreamSource=data;bitmap.EndInit();bitmap.Freeze();
            if(t.Closed||t.IsHome||t.PendingUrl!=url)return;
            t.Favicon.Source=bitmap;t.Favicon.Visibility=Visibility.Visible;t.DefaultIcon.Visibility=Visibility.Collapsed;
            if(t.IconOrigin!=null){if(faviconCache.Count>=256)faviconCache.Clear();faviconCache[t.IconOrigin]=bitmap;}
        }catch{/* Keep the current cached icon or the neutral website icon; a transient empty favicon is normal. */}
    }
    Grid BuildHome(Tab t)
    {
        var grid=new Grid{Background=new RadialGradientBrush(B("#263B30") is SolidColorBrush a?a.Color:Colors.Black, B("#101214") is SolidColorBrush b?b.Color:Colors.Black)};
        var stack=new StackPanel{Width=620,MaxWidth=620,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
        var brand=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(0,0,0,30)};
        brand.Children.Add(WolfMark(100));
        var word=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(18,0,0,0)};
        word.Children.Add(new TextBlock{Text="WOLF BROWSER",Foreground=Green,FontSize=38,FontWeight=FontWeights.Bold});
        word.Children.Add(new TextBlock{Text=privateMode?"SÚKROMNÉ OKNO • BEZ LOKÁLNEJ HISTÓRIE":"PTGAMINGSK  •  WOLF EDITION",Foreground=Muted,FontSize=13});
        brand.Children.Add(word);stack.Children.Add(brand);
        var shell=new Border{Background=Surface,CornerRadius=new CornerRadius(24),BorderBrush=Hover,BorderThickness=new Thickness(1),Padding=new Thickness(14,5,8,5),Margin=new Thickness(0,0,0,22)};
        var searchGrid=new DockPanel();
        var input=new TextBox{Background=Brushes.Transparent,Foreground=White,CaretBrush=White,BorderThickness=new Thickness(0),FontSize=16,VerticalContentAlignment=VerticalAlignment.Center,Padding=new Thickness(4),ToolTip="Vyhľadaj na internete"};
        void Search(){string q=input.Text.Trim();if(q.Length>0)NavigateTab(t,Allowed(q)?q:SearchUrl(q));}
        var search=Btn("Hľadať →","Vyhľadať",Search,100);search.Foreground=Green;search.FontSize=15;DockPanel.SetDock(search,Dock.Right);searchGrid.Children.Add(search);searchGrid.Children.Add(input);shell.Child=searchGrid;stack.Children.Add(shell);
        input.KeyDown+=(_,e)=>{if(e.Key==Key.Enter){Search();e.Handled=true;}};
        var shortcuts=new UniformGridWithFour(); 
        foreach(var (label,url) in HomeLinks()){
            var card=Btn(label,"Otvoriť "+label,()=>NavigateTab(t,url),145);card.Height=78;card.FontSize=15;card.Background=Surface;card.MouseLeave+=(_,_)=>card.Background=Surface;shortcuts.Children.Add(card);
        }
        stack.Children.Add(shortcuts);if(privateMode)stack.Children.Add(new TextBlock{Text="Súkromný režim neskrýva tvoju IP adresu pred webmi ani poskytovateľom internetu. Stiahnuté súbory zostávajú v počítači.",Foreground=Muted,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,20,0,0)});stack.Children.Add(new TextBlock{Text="WOLF BROWSER 1.10.1  •  TESTOVACIA VERZIA",Foreground=Muted,HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(0,36,0,0),FontSize=11});
        grid.Children.Add(stack);return grid;
    }
    sealed class UniformGridWithFour:System.Windows.Controls.Primitives.UniformGrid{public UniformGridWithFour(){Columns=4;}}
}
