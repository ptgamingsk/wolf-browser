using Microsoft.Data.Sqlite;
using Microsoft.Win32;
using System.IO;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;

namespace WolfBrowser;

internal sealed partial class Browser
{
    sealed record ChromeProfile(string Label,string Directory)
    {
        public override string ToString()=>Label;
    }
    sealed record ImportResult(List<SavedPage> Bookmarks,List<SavedPage> History,List<string> Errors);

    static List<ChromeProfile> FindChromeProfiles()
    {
        var root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Google","Chrome","User Data");
        var profiles=new List<ChromeProfile>();
        if(!Directory.Exists(root))return profiles;
        var names=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            using var state=JsonDocument.Parse(File.ReadAllText(Path.Combine(root,"Local State")));
            if(state.RootElement.TryGetProperty("profile",out var profile)&&profile.TryGetProperty("info_cache",out var cache))
                foreach(var entry in cache.EnumerateObject())
                    if(entry.Value.TryGetProperty("name",out var name)&&name.ValueKind==JsonValueKind.String)
                        names[entry.Name]=name.GetString()??entry.Name;
        }
        catch{}
        foreach(var path in Directory.EnumerateDirectories(root).OrderBy(x=>x))
        {
            string key=Path.GetFileName(path);
            if(key!="Default"&&!key.StartsWith("Profile ",StringComparison.OrdinalIgnoreCase))continue;
            if(!File.Exists(Path.Combine(path,"Bookmarks"))&&!File.Exists(Path.Combine(path,"Account Bookmarks"))&&!File.Exists(Path.Combine(path,"History")))continue;
            profiles.Add(new ChromeProfile(names.TryGetValue(key,out var title)?title+" ("+key+")":key,path));
        }
        return profiles;
    }
    static DateTimeOffset ChromeTime(long micros)
    {
        try{return DateTimeOffset.FromFileTime(checked(micros*10)).ToUniversalTime();}
        catch{return DateTimeOffset.UnixEpoch;}
    }
    static List<SavedPage> ReadChromeBookmarks(string path)
    {
        using var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);
        using var doc=JsonDocument.Parse(stream,new JsonDocumentOptions{MaxDepth=256});
        var list=new List<SavedPage>();
        void Visit(JsonElement el)
        {
            if(el.ValueKind!=JsonValueKind.Object)return;
            if(el.TryGetProperty("url",out var url)&&url.ValueKind==JsonValueKind.String&&Allowed(url.GetString()))
            {
                string address=url.GetString()!;
                string title=el.TryGetProperty("name",out var name)&&name.ValueKind==JsonValueKind.String?name.GetString()??address:address;
                var when=DateTimeOffset.UnixEpoch;
                if(el.TryGetProperty("date_added",out var date)&&date.ValueKind==JsonValueKind.String&&long.TryParse(date.GetString(),out var micro))when=ChromeTime(micro);
                list.Add(new SavedPage(title,address,when));
            }
            if(el.TryGetProperty("children",out var children)&&children.ValueKind==JsonValueKind.Array)
                foreach(var child in children.EnumerateArray())Visit(child);
        }
        if(doc.RootElement.TryGetProperty("roots",out var roots))
            foreach(var root in roots.EnumerateObject())Visit(root.Value);
        return list;
    }
    static List<SavedPage> ReadChromeHistory(string path)
    {
        if(!File.Exists(path))throw new FileNotFoundException("Databáza histórie neexistuje.");
        var cs=new SqliteConnectionStringBuilder{DataSource=path,Mode=SqliteOpenMode.ReadOnly,Pooling=false,DefaultTimeout=8};
        using var conn=new SqliteConnection(cs.ToString());conn.Open();
        using var cmd=conn.CreateCommand();
        cmd.CommandText="SELECT urls.url, urls.title, visits.visit_time FROM visits JOIN urls ON urls.id=visits.url WHERE (urls.url LIKE 'https://%' OR urls.url LIKE 'http://%') ORDER BY visits.visit_time DESC LIMIT 2000";
        using var rows=cmd.ExecuteReader();
        var result=new List<SavedPage>();
        while(rows.Read())
        {
            string url=rows.GetString(0);if(!Allowed(url))continue;
            result.Add(new SavedPage(rows.IsDBNull(1)?url:rows.GetString(1),url,ChromeTime(rows.GetInt64(2))));
        }
        return result;
    }
    static ImportResult ReadChrome(ChromeProfile profile,bool takeBookmarks,bool takeHistory)
    {
        var result=new ImportResult(new(),new(),new());
        if(takeBookmarks)
        {
            bool found=false;
            foreach(string name in new[]{"Bookmarks","Account Bookmarks"})
            {
                string path=Path.Combine(profile.Directory,name);if(!File.Exists(path))continue;found=true;
                try{result.Bookmarks.AddRange(ReadChromeBookmarks(path));}
                catch(Exception ex){result.Errors.Add(name+": "+ex.GetType().Name+" – "+ex.Message);}
            }
            if(!found)result.Errors.Add("V tomto profile nie je lokálny súbor záložiek. Použi export HTML z Chrome.");
        }
        if(takeHistory)try{result.History.AddRange(ReadChromeHistory(Path.Combine(profile.Directory,"History")));}catch(Exception ex){result.Errors.Add("História: "+ex.GetType().Name+" – "+ex.Message+"\nÚplne ukonči Chrome vrátane procesov na pozadí a zopakuj import.");}
        return result;
    }
    bool WriteImported(string name,List<SavedPage> target,List<SavedPage> merged)
    {
        try
        {
            string f=Path.Combine(folder,name);
            File.WriteAllText(f+".import.tmp",JsonSerializer.Serialize(merged));
            File.Move(f+".import.tmp",f,true);
            target.Clear();target.AddRange(merged);if(name=="bookmarks.json")RefreshBookmarksBar();return true;
        }
        catch{ return false; }
    }
    void ShowChromeImport()
    {
        var d=Dialog("Import z Google Chrome | WOLF Browser",660,550);
        var outer=new DockPanel{Margin=new Thickness(25)};d.Content=outer;
        var stack=new StackPanel();outer.Children.Add(new ScrollViewer{Content=stack,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        TextBlock Text(string text,double size=14)=>new(){Text=text,Foreground=White,FontSize=size,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,10)};
        var head=Text("Prechod z Google Chrome",25);head.Foreground=Green;head.FontWeight=FontWeights.SemiBold;stack.Children.Add(head);
        stack.Children.Add(Text("Import je jednorazový a lokálny. Neodosiela údaje na internet a nemení záložky ani históriu v Chrome. Najprv úplne ukonči Chrome."));
        stack.Children.Add(Text("Profil Chrome"));
        var profiles=new ComboBox{Height=34,Margin=new Thickness(0,0,0,14),ToolTip="Vyber profil, z ktorého chceš preniesť údaje"};
        try{foreach(var p in FindChromeProfiles())profiles.Items.Add(p);}catch{ }
        if(profiles.Items.Count>0)profiles.SelectedIndex=0;
        stack.Children.Add(profiles);
        var marks=new CheckBox{Content="Záložky (vrátane položiek v priečinkoch)",IsChecked=true,Foreground=White,Margin=new Thickness(0,0,0,9)};
        var hist=new CheckBox{Content="História (najviac 2 000 posledných návštev)",IsChecked=true,Foreground=White,Margin=new Thickness(0,0,0,14)};
        stack.Children.Add(marks);stack.Children.Add(hist);
        var message=Text(profiles.Items.Count==0?"Nenašiel sa bežný lokálny profil Chrome. Záložky môžeš importovať z HTML súboru.":"Existujúce záložky zostanú, duplicity sa preskočia. História sa zlúči do posledných 2 000 záznamov.");message.Foreground=Muted;
        var go=Btn("Importovať z Chrome","Import vybraných údajov",()=>{},220);go.FontSize=15;go.Background=Surface;go.HorizontalAlignment=HorizontalAlignment.Left;go.IsEnabled=profiles.Items.Count>0;
        stack.Children.Add(go);
        go.Click+=async (_,_)=>{
            if(profiles.SelectedItem is not ChromeProfile selected)return;
            bool b=marks.IsChecked==true,h=hist.IsChecked==true;if(!b&&!h){message.Text="Vyber aspoň jeden typ údajov.";return;}
            go.IsEnabled=false;profiles.IsEnabled=false;marks.IsEnabled=false;hist.IsEnabled=false;message.Text="Načítavam vybrané údaje…";
            try
            {
                var result=await Task.Run(()=>ReadChrome(selected,b,h));if(!d.IsVisible)return;
                int addedB=0,addedH=0;
                if(b&&result.Bookmarks.Count>0){var seen=bookmarks.Select(x=>x.Url).ToHashSet(StringComparer.Ordinal);var add=result.Bookmarks.Where(x=>seen.Add(x.Url)).ToList();var merged=bookmarks.Concat(add).ToList();if(WriteImported("bookmarks.json",bookmarks,merged))addedB=add.Count;else result.Errors.Add("Uloženie záložiek WOLF Browsera zlyhalo.");}
                if(h&&result.History.Count>0){var seen=history.Select(x=>(x.Url,x.Time.UtcTicks)).ToHashSet();var add=result.History.Where(x=>seen.Add((x.Url,x.Time.UtcTicks))).ToList();var merged=history.Concat(add).OrderByDescending(x=>x.Time).Take(2000).ToList();var newKeys=add.Select(x=>(x.Url,x.Time.UtcTicks)).ToHashSet();if(WriteImported("history.json",history,merged))addedH=merged.Count(x=>newKeys.Contains((x.Url,x.Time.UtcTicks)));else result.Errors.Add("Uloženie histórie WOLF Browsera zlyhalo.");}
                message.Text=$"Nové uložené záložky: {addedB}\nNové uložené záznamy histórie: {addedH}"+(result.Errors.Count>0?"\n"+string.Join("\n",result.Errors):"\nImport dokončený.");
            }
            catch(Exception ex){message.Text="Import sa nepodarilo dokončiť: "+ex.Message;}
            finally{go.IsEnabled=true;profiles.IsEnabled=true;marks.IsEnabled=true;hist.IsEnabled=true;}
        };
        var html=Btn("Importovať záložky z HTML","Vyber HTML export záložiek z Chrome",()=>ImportBookmarkHtml(d,message),250);html.FontSize=14;html.HorizontalAlignment=HorizontalAlignment.Left;stack.Children.Add(html);
        stack.Children.Add(message);
        var pw=Btn("Importovať heslá z CSV","Vyber oficiálny export hesiel z Chrome",()=>{try{ImportVaultCsv();}catch(Exception ex){message.Text="Import hesiel zlyhal: "+ex.Message;}},250);pw.FontSize=14;pw.HorizontalAlignment=HorizontalAlignment.Left;stack.Children.Add(pw);
        var info=Text("Otvorené karty: v Chrome stlač Ctrl+Shift+D a ulož všetky karty do priečinka záložiek. Potom importuj záložky. Priečinky sa prenesú ako plochý zoznam. Heslá prenes samostatne pomocou CSV exportu z Chrome. Cookies, prihlásenia a Google Sync sa neimportujú.",12);info.Foreground=Muted;stack.Children.Add(info);
        d.ShowDialog();
    }
    void ImportBookmarkHtml(Window owner,TextBlock message)
    {
        var picker=new OpenFileDialog{Title="Vyber export záložiek Chrome",Filter="HTML záložky (*.html;*.htm)|*.html;*.htm",CheckFileExists=true};
        if(picker.ShowDialog(owner)!=true)return;
        try
        {
            if(new FileInfo(picker.FileName).Length>50_000_000)throw new IOException();
            var text=File.ReadAllText(picker.FileName);
            var seen=bookmarks.Select(x=>x.Url).ToHashSet(StringComparer.Ordinal);
            var add=new List<SavedPage>();
            foreach(Match m in Regex.Matches(text,"<A\\b[^>]*\\bHREF\\s*=\\s*\"([^\"]*)\"[^>]*>(.*?)</A\\s*>",RegexOptions.IgnoreCase|RegexOptions.Singleline,TimeSpan.FromSeconds(5)))
            {
                string url=WebUtility.HtmlDecode(m.Groups[1].Value);if(!Allowed(url)||!seen.Add(url))continue;
                string title=WebUtility.HtmlDecode(Regex.Replace(m.Groups[2].Value,"<[^>]*>",""));
                add.Add(new SavedPage(title,url,DateTimeOffset.Now));
            }
            message.Text=WriteImported("bookmarks.json",bookmarks,bookmarks.Concat(add).ToList())?$"Import HTML dokončený. Nové záložky: {add.Count}.":"Uloženie záložiek zlyhalo.";
        }
        catch{message.Text="Súbor záložiek sa nepodarilo načítať.";}
    }
}
