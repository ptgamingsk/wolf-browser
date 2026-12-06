using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;

namespace WolfBrowser;

internal sealed record LocalProfile(string Id,string Name);
internal sealed partial class Browser
{
    static List<LocalProfile> LocalProfiles()
    {
        var main=new LocalProfile("","Hlavný profil");try{var stored=JsonSerializer.Deserialize<LocalProfile>(File.ReadAllText(Path.Combine(BaseFolder,"profile.json")));if(stored!=null&&stored.Id==""&&!string.IsNullOrWhiteSpace(stored.Name))main=stored;}catch{}var result=new List<LocalProfile>{main};
        var dir=Path.Combine(BaseFolder,"Profiles");
        if(!Directory.Exists(dir))return result;
        foreach(var path in Directory.EnumerateDirectories(dir))
        {
            string key=Path.GetFileName(path);
            if(!Guid.TryParseExact(key,"N",out _))continue;
            try
            {
                var p=JsonSerializer.Deserialize<LocalProfile>(File.ReadAllText(Path.Combine(path,"profile.json")));
                if(p!=null&&p.Id==key&&!string.IsNullOrWhiteSpace(p.Name))result.Add(p);
            }catch{}
        }
        return result;
    }
    void ManageProfiles()=>ShowSettingsSection("Používateľské profily");
    void ShowPasswordTransfer()
    {
        var d=Dialog("Prenos hesiel z Chrome",650,470);
        var s=new StackPanel{Margin=new Thickness(24)};d.Content=new ScrollViewer{Content=s,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        var heading=Detail("Prenos uložených hesiel",24);heading.Foreground=Green;s.Children.Add(heading);
        s.Children.Add(Detail("Priamy import do interného úložiska WebView2 nie je dostupný. WOLF nečíta databázu hesiel Chrome ani nekopíruje prihlasovacie cookies."));
        s.Children.Add(Detail("1. V Chrome otvor Správcu hesiel Google → Nastavenia → Exportovať heslá.\n2. Importuj CSV do dôveryhodného správcu hesiel s podporou Chrome CSV, napríklad Bitwarden alebo KeePassXC.\n3. Pri prvom prihlásení môžeš uložiť nové heslo aj cez WebView2. Kompatibilitu rozšírenia správcu hesiel treba overiť.",14));
        s.Children.Add(Detail("CSV obsahuje nezašifrované heslá. Neposielaj ho, nenahrávaj na GitHub ani do cloudu a po dokončení importu ho odstráň. WOLF Browser tento súbor nečíta.",13));
        s.Children.Add(ActionButton("Oficiálny návod Google",()=>{d.Close();_=AddTab("https://support.google.com/chrome/answer/13068232");}));
        s.Children.Add(ActionButton("Nastavenia ukladania hesiel",()=>{d.Close();ShowPasswordSettings();}));
        d.ShowDialog();
    }
}
