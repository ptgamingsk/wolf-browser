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
    void ManageProfiles()
    {
        var d=Dialog("Používateľské profily | WOLF Browser",640,530);
        var root=new DockPanel{Margin=new Thickness(24)};d.Content=root;
        var top=new StackPanel();DockPanel.SetDock(top,Dock.Top);root.Children.Add(top);
        var heading=Detail("Používateľské profily",25);heading.Foreground=Green;top.Children.Add(heading);
        top.Children.Add(Detail("Aktívny profil: "+profileLabel));
        top.Children.Add(Detail("Každý nový profil má vlastné záložky, históriu, nastavenia, heslá WebView2, cookies a rozšírenia. Otvára sa v samostatnom okne. Existujúci hlavný profil sa nemení. Profily nie sú bezpečnostnou hranicou medzi používateľmi Windows.",13));
        var bottom=new StackPanel();DockPanel.SetDock(bottom,Dock.Bottom);root.Children.Add(bottom);
        var name=new TextBox{Height=34,MaxLength=60,Margin=new Thickness(0,8,0,8),Background=Surface,Foreground=White,CaretBrush=White,Padding=new Thickness(8,4,8,4)};
        name.ToolTip="Názov nového profilu";bottom.Children.Add(Detail("Názov nového profilu",12));bottom.Children.Add(name);
        var message=Detail("",12);message.Foreground=Muted;
        var list=new ListBox{Background=Surface,Foreground=White,BorderThickness=new Thickness(0)};root.Children.Add(list);
        void Refresh(){list.Items.Clear();foreach(var p in LocalProfiles())list.Items.Add(new ListBoxItem{Content=p.Name+(p.Id==(profileId??"")?"  •  Aktívny":""),Tag=p,Foreground=White,Padding=new Thickness(7)});}
        void OpenProfile(LocalProfile p)
        {
            if(p.Id==(profileId??"")){d.Close();return;}
            try
            {
                var exe=Environment.ProcessPath??throw new InvalidOperationException("Nenašiel sa EXE súbor.");
                var args=new ProcessStartInfo(exe){UseShellExecute=false};
                if(p.Id.Length>0){args.ArgumentList.Add("--profile");args.ArgumentList.Add(p.Id);}
                Process.Start(args);d.Close();
            }catch(Exception ex){message.Text="Profil sa nepodarilo otvoriť: "+ex.Message;}
        }
        var buttons=new WrapPanel();
        buttons.Children.Add(ActionButton("Otvoriť vybraný profil",()=>{if(list.SelectedItem is ListBoxItem item&&item.Tag is LocalProfile p)OpenProfile(p);},200));
        buttons.Children.Add(ActionButton("Vytvoriť profil",()=>{
            string title=name.Text.Trim();
            if(title.Length==0){message.Text="Zadaj názov profilu.";return;}
            try
            {
                if(LocalProfiles().Any(p=>string.Equals(p.Name,title,StringComparison.OrdinalIgnoreCase))){message.Text="Profil s týmto názvom už existuje.";return;}
                var p=new LocalProfile(Guid.NewGuid().ToString("N"),title);
                string dir=Path.Combine(BaseFolder,"Profiles",p.Id);Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir,"profile.json"),JsonSerializer.Serialize(p));
                name.Clear();Refresh();message.Text="Profil vytvorený. Vyber ho a otvor.";
            }catch(Exception ex){message.Text="Vytvorenie profilu zlyhalo: "+ex.Message;}
        },165));
        bottom.Children.Add(buttons);bottom.Children.Add(message);
        list.MouseDoubleClick+=(_,_)=>{if(list.SelectedItem is ListBoxItem item&&item.Tag is LocalProfile p)OpenProfile(p);};
        try{Refresh();}catch(Exception ex){message.Text="Profily sa nepodarilo načítať: "+ex.Message;}
        d.ShowDialog();
    }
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
