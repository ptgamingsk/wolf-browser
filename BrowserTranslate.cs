using System.Windows;
namespace WolfBrowser;
internal sealed partial class Browser
{
    void TranslatePublicPage()
    {
        if(privateMode||active?.IsHome!=false||!Allowed(active.PendingUrl)||!Uri.TryCreate(active.PendingUrl,UriKind.Absolute,out var uri))return;
        if(!string.IsNullOrEmpty(uri.UserInfo)||uri.IsLoopback){MessageBox.Show(this,"Lokálne adresy sa neprekladajú.","WOLF Preklad");return;}
        var url=uri.GetLeftPart(UriPartial.Path);
        if(MessageBox.Show(this,"Otvoriť verejnú stránku v službe Google Translate? Google dostane adresu stránky bez parametrov a fragmentu. Nepoužívaj na súkromné stránky ani citlivé údaje. Preklad sa otvorí v novej karte.","WOLF Preklad",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
        _=AddTab("https://translate.google.com/translate?sl=auto&tl=sk&u="+Uri.EscapeDataString(url));
    }
}
