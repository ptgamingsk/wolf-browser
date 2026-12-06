using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace WolfBrowser;
internal sealed partial class Browser
{
    // Match the exact HTTPS origin. Never infer a relationship between different hosts.
    static string? VaultHttpsOrigin(string? address)
    {
        if(!Uri.TryCreate(address,UriKind.Absolute,out var u)||u.Scheme!="https"||u.HostNameType!=UriHostNameType.Dns||u.IsLoopback||!string.IsNullOrEmpty(u.UserInfo))return null;
        return "https://"+u.IdnHost.ToLowerInvariant()+(u.IsDefaultPort?"":":"+u.Port);
    }
    bool VaultFillStillOnPage(Tab tab,string url,long epoch)
    {
        return !privateMode&&!closing&&!tab.Closed&&active==tab&&tab.Initialized&&!tab.IsHome&&tab.SettingsPanel==null&&tab.LoginPageReady&&tab.LoginNavigationEpoch==epoch&&tab.PendingUrl==url&&tab.Web.CoreWebView2.Source==url;
    }
    bool vaultFillDialogOpen;
    async Task OfferVaultAccountsOnLogin(Tab tab)
    {
        if(privateMode||closing||!preferences.OfferVaultAccounts||vaultFillDialogOpen||!IsActive||active!=tab||tab.Closed||!tab.Initialized||tab.IsHome||tab.SettingsPanel!=null||!tab.LoginPageReady)return;
        long epoch=tab.LoginNavigationEpoch;
        if(tab.VaultOfferEpoch==epoch)return;
        tab.VaultOfferEpoch=epoch;
        try{
            string url=tab.Web.CoreWebView2.Source;
            string? origin=VaultHttpsOrigin(url);
            if(origin==null||!VaultFillStillOnPage(tab,url,epoch)||!ReadVault().Any(e=>VaultHttpsOrigin(e.Site)==origin))return;
            // Detection reads only form structure; never retrieves input values or sends credentials.
            string probe=await tab.Web.CoreWebView2.ExecuteScriptAsync("""
                (()=>{if(window.top!==window)return false;
                const visible=e=>!e.disabled&&!e.readOnly&&e.getClientRects().length>0&&getComputedStyle(e).visibility==='visible';
                const ps=[...document.querySelectorAll('input[type="password"]')].filter(visible);
                if(ps.length!==1)return false;
                const p=ps[0],f=p.form;
                if(!f||p.autocomplete==='new-password'||new URL(f.action||location.href,location.href).origin!==location.origin)return false;
                const fields=[...f.elements].filter(e=>e instanceof HTMLInputElement&&e!==p&&visible(e)&&['text','email','tel'].includes(e.type)&&Boolean(e.compareDocumentPosition(p)&Node.DOCUMENT_POSITION_FOLLOWING));
                const explicit=fields.filter(e=>e.autocomplete.split(' ').includes('username'));
                return explicit.length===1||(explicit.length===0&&fields.length===1);})()
                """);
            if(probe=="true"&&preferences.OfferVaultAccounts&&IsActive&&!vaultFillDialogOpen&&VaultFillStillOnPage(tab,url,epoch))ShowVaultFill();
        }catch{/* No automatic offer on unsupported pages. */}
    }
    async void ShowVaultFill()
    {
        if(vaultFillDialogOpen)return;
        vaultFillDialogOpen=true;
        try{await ShowVaultFillCore();}finally{vaultFillDialogOpen=false;}
    }
    async Task ShowVaultFillCore()
    {
        if(privateMode||closing)return;
        var tab=active;
        if(tab==null||tab.Closed||!tab.Initialized||tab.IsHome||tab.SettingsPanel!=null||!tab.LoginPageReady){MessageBox.Show(this,"Najprv otvor a nechaj načítať prihlasovaciu stránku.","WOLF Heslá");return;}
        string url=tab.Web.CoreWebView2.Source;long epoch=tab.LoginNavigationEpoch;
        string? origin=VaultHttpsOrigin(url);
        if(origin==null||!VaultFillStillOnPage(tab,url,epoch)){MessageBox.Show(this,"Vyplnenie je dostupné iba na načítanej stránke HTTPS.","WOLF Heslá");return;}
        List<VaultEntry> matches;
        try{matches=ReadVault().Where(e=>VaultHttpsOrigin(e.Site)==origin).OrderBy(e=>e.User,StringComparer.CurrentCultureIgnoreCase).ToList();}
        catch{MessageBox.Show(this,"Trezor sa nepodarilo načítať.","WOLF Heslá");return;}
        var d=Dialog("Heslá WOLF",460,430);
        var body=new StackPanel{Margin=new Thickness(20)};d.Content=new ScrollViewer{Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        var heading=Detail("Vyplniť uložené heslo",20);heading.Foreground=Green;body.Children.Add(heading);
        body.Children.Add(Detail(origin,14));
        body.Children.Add(Detail("Vyber účet, ktorého údaje chceš vložiť do tejto stránky. Formulár sa neodošle automaticky. Testovacia funkcia bez bezpečnostného auditu.",12));
        VaultEntry? chosen=null;
        foreach(var entry in matches){
            body.Children.Add(SettingsAction(string.IsNullOrWhiteSpace(entry.User)?"Účet bez mena":entry.User,()=>{chosen=entry;d.Close();}));
        }
        if(matches.Count==0)body.Children.Add(Detail("Pre túto presnú HTTPS adresu nie je v trezore uložený účet. Heslá z iných domén sa z bezpečnostných dôvodov neponúkajú.",13));
        if(preferences.SavePasswords)body.Children.Add(SettingsAction("Pridať heslo ručne",()=>{d.Close();if(VaultFillStillOnPage(tab,url,epoch))EditVaultEntry(null,()=>{},origin);}));
        body.Children.Add(SettingsAction("Zrušiť",()=>d.Close()));d.ShowDialog();
        if(chosen==null||!VaultFillStillOnPage(tab,url,epoch))return;
        try{
            // Read the latest matching record only after the user chose it. Never read or capture passwords from web pages.
            var latest=ReadVault().FirstOrDefault(e=>e==chosen);
            if(latest==null){MessageBox.Show(this,"Záznam sa medzičasom zmenil. Vyber ho znova.","WOLF Heslá");return;}
            var secret=UnprotectLocal(latest.Secret);
            if(!VaultFillStillOnPage(tab,url,epoch))return;
            // Run once, in the top-level document, with a second origin check and a same-origin form action.
            // No persistent scripts, iframe filling, automatic submission, or web-to-host secret transfer.
            string script="(()=>{if(window.top!==window||location.origin!=="+JsonSerializer.Serialize(origin)+"||location.href!=="+JsonSerializer.Serialize(url)+")return 'changed';"+
            """
            const visible=e=>!e.disabled&&!e.readOnly&&e.getClientRects().length>0&&getComputedStyle(e).visibility==='visible';
            const ps=[...document.querySelectorAll('input[type="password"]')].filter(visible);
            if(ps.length!==1)return 'unsupported';
            const p=ps[0],f=p.form;
            if(!f||p.autocomplete==='new-password'||p.value)return 'unsupported';
            if(new URL(f.action||location.href,location.href).origin!==location.origin)return 'unsupported';
            const fields=[...f.elements].filter(e=>e instanceof HTMLInputElement&&e!==p&&visible(e)&&['text','email','tel'].includes(e.type)&&Boolean(e.compareDocumentPosition(p)&Node.DOCUMENT_POSITION_FOLLOWING));
            const explicit=fields.filter(e=>e.autocomplete.split(' ').includes('username'));
            const u=explicit.length===1?explicit[0]:explicit.length===0&&fields.length===1?fields[0]:null;
            if(!u)return 'unsupported';
            const setter=Object.getOwnPropertyDescriptor(HTMLInputElement.prototype,'value')?.set;
            if(!setter)return 'unsupported';
            """+
            "const username="+JsonSerializer.Serialize(latest.User)+",password="+JsonSerializer.Serialize(secret)+";"+
            """
            if(u.value&&u.value!==username)return 'unsupported';
            setter.call(u,username);u.dispatchEvent(new Event('input',{bubbles:true}));u.dispatchEvent(new Event('change',{bubbles:true}));
            if(!p.isConnected||p.form!==f||new URL(f.action||location.href,location.href).origin!==location.origin)return 'unsupported';
            setter.call(p,password);p.dispatchEvent(new Event('input',{bubbles:true}));p.dispatchEvent(new Event('change',{bubbles:true}));
            return 'filled';})()
            """;
            string result=await tab.Web.CoreWebView2.ExecuteScriptAsync(script);
            if(!VaultFillStillOnPage(tab,url,epoch))return;
            if(result!="\"filled\"")MessageBox.Show(this,"Formulár sa nepodarilo bezpečne vyplniť. Skontroluj, či ide o bežné prihlasovanie na rovnakej HTTPS adrese.","WOLF Heslá");
        }catch{MessageBox.Show(this,"Vyplnenie sa nepodarilo. Údaje z trezora sa nemenili.","WOLF Heslá");}
    }
}
