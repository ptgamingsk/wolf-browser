using System.IO;
using System.Security.Cryptography;
using System.Windows;
using System.Windows.Controls;
namespace WolfBrowser;
internal sealed partial class Browser
{
    sealed record VaultEntry(string Site,string User,string Secret);
    void ShowPasswordVault()
    {
        if(privateMode)return;
        var d=Dialog("Lokálny trezor WOLF – beta",690,640);
        var s=new StackPanel{Margin=new Thickness(22)};d.Content=new ScrollViewer{Content=s,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        var heading=Detail("Lokálny trezor hesiel",24);heading.Foreground=Green;s.Children.Add(heading);
        s.Children.Add(Detail("Ručne pridané heslá chráni Windows DPAPI pre aktuálny účet. Trezor nečíta heslá WebView2, nevyplňuje formuláre a nesynchronizuje heslá. Iné programy rovnakého používateľa Windows môžu mať k údajom prístup. Beta nie je bezpečnostne auditovaná; zatiaľ ju nepoužívaj na citlivé účty.",13));
        var list=new ListBox{Height=160,Background=Surface,Foreground=White,Margin=new Thickness(0,5,0,8)};s.Children.Add(list);
        var entries=Read("vault.json",new List<VaultEntry>());
        void Refresh(){list.Items.Clear();foreach(var entry in entries)list.Items.Add(new ListBoxItem{Content=entry.Site+" • "+entry.User,Tag=entry,Foreground=White});}
        Refresh();
        s.Children.Add(Detail("Web alebo názov služby",12));var siteBox=new TextBox{MaxLength=512,Margin=new Thickness(0,0,0,8)};s.Children.Add(siteBox);
        s.Children.Add(Detail("Používateľské meno",12));var userBox=new TextBox{MaxLength=512,Margin=new Thickness(0,0,0,8)};s.Children.Add(userBox);
        s.Children.Add(Detail("Heslo",12));var pass=new PasswordBox{MaxLength=4096,Margin=new Thickness(0,0,0,8)};s.Children.Add(pass);
        var msg=Detail("",12);msg.Foreground=Muted;
        s.Children.Add(ActionButton("Vygenerovať náhodné heslo",()=>{pass.Password=Convert.ToBase64String(RandomNumberGenerator.GetBytes(24));}));
        s.Children.Add(ActionButton("Pridať alebo nahradiť záznam",()=>{
            if(string.IsNullOrWhiteSpace(siteBox.Text)||pass.Password.Length==0){msg.Text="Zadaj službu a heslo.";return;}
            try{
                var entry=new VaultEntry(siteBox.Text.Trim(),userBox.Text.Trim(),ProtectLocal(pass.Password));
                var next=entries.Where(x=>x.Site!=entry.Site||x.User!=entry.User).Append(entry).ToList();
                Save("vault.json",next);entries=Read("vault.json",entries);pass.Clear();Refresh();msg.Text="Trezor načítaný po uložení.";
            }catch(Exception ex){msg.Text=ex.Message;}
        }));
        s.Children.Add(ActionButton("Zobraziť vybrané heslo",()=>{
            if(list.SelectedItem is not ListBoxItem item||item.Tag is not VaultEntry e)return;
            if(MessageBox.Show(d,"Zobraziť heslo na obrazovke? Uisti sa, že obrazovku nikto nesleduje ani nenahráva.","WOLF Trezor",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
            try{MessageBox.Show(d,UnprotectLocal(e.Secret),e.Site);}catch(CryptographicException){msg.Text="Heslo sa nepodarilo odomknúť v tomto účte Windows.";}
        }));
        s.Children.Add(ActionButton("Odstrániť vybraný záznam",()=>{
            if(list.SelectedItem is ListBoxItem item&&item.Tag is VaultEntry e&&MessageBox.Show(d,"Odstrániť vybraný záznam?","WOLF Trezor",MessageBoxButton.YesNo)==MessageBoxResult.Yes){
                Save("vault.json",entries.Where(x=>x!=e).ToList());entries=Read("vault.json",entries);Refresh();
            }
        }));
        s.Children.Add(msg);d.ShowDialog();pass.Clear();
    }
}
