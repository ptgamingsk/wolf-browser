using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
using Microsoft.VisualBasic.FileIO;

namespace WolfBrowser;
internal sealed partial class Browser
{
    sealed record VaultEntry(string Site,string User,string Secret);
    static bool IsPasswordManagerAddress(string? value)=>string.Equals(value?.Trim().TrimEnd('/'),"wolf://password-manager",StringComparison.OrdinalIgnoreCase);
    void ShowPasswordVault()=>ShowPasswordManagerSection("Heslá");
    void ShowPasswordManagerSection(string section)
    {
        if(privateMode||closing)return;
        var existing=tabs.FirstOrDefault(x=>!x.Closed&&IsPasswordManagerAddress(x.InternalAddress));
        if(existing!=null){Select(existing);existing.SettingsSelect?.Invoke(section);return;}
        _=AddTab("wolf://password-manager");
        if(active!=null&&IsPasswordManagerAddress(active.InternalAddress))active.SettingsSelect?.Invoke(section);
    }
    List<VaultEntry> ReadVault()
    {
        string path=Path.Combine(folder,"vault.json");
        if(!File.Exists(path))return new();
        if(new FileInfo(path).Length>32*1024*1024)throw new IOException("Trezor je príliš veľký.");
        var result=JsonSerializer.Deserialize<List<VaultEntry>>(File.ReadAllText(path))??throw new IOException("Neplatný trezor.");
        if(result.Count>10000||result.Any(x=>x==null||x.Site==null||x.User==null||x.Secret==null))throw new IOException("Neplatný trezor.");
        return result;
    }
    void ChangeVault(Action<List<VaultEntry>> change)
    {
        string path=Path.Combine(folder,"vault.json");
        // Serialise writes across WOLF windows of this profile; a failed read never replaces the existing vault.
        using var mutex=new System.Threading.Mutex(false,"Local\\WOLF-Vault-"+Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(folder.ToUpperInvariant()))));
        bool held=false;
        try{
            try{held=mutex.WaitOne(TimeSpan.FromSeconds(3));}catch(System.Threading.AbandonedMutexException){held=true;}
            if(!held)throw new IOException("Trezor práve používa iné okno.");
            var list=ReadVault();change(list);
            if(list.Count>10000)throw new IOException("Limit trezora je 10 000 záznamov.");
            var bytes=JsonSerializer.SerializeToUtf8Bytes(list);
            if(bytes.Length>32*1024*1024)throw new IOException("Trezor je príliš veľký.");
            string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            try{File.WriteAllBytes(temp,bytes);File.Move(temp,path,true);}finally{try{File.Delete(temp);}catch{}}
        }finally{if(held)mutex.ReleaseMutex();}
    }
    void AttachPasswordManager(Tab t,string initial)
    {
        var root=new Grid{Background=Ink};t.SettingsPanel=root;t.InternalAddress="wolf://password-manager";content.Children.Add(root);
        t.Title.Text="Správca hesiel WOLF";t.Header.ToolTip=t.InternalAddress;t.DefaultIcon.Child=MenuIcon("key",Green,16);
        root.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(250)});root.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
        root.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});root.RowDefinitions.Add(new RowDefinition{Height=new GridLength(1,GridUnitType.Star)});
        var header=new DockPanel{Background=Bar,LastChildFill=true,Margin=new Thickness(0,0,0,1)};
        var brand=new TextBlock{Text="Správca hesiel WOLF",Foreground=Green,FontSize=21,FontWeight=FontWeights.SemiBold,Margin=new Thickness(18,18,24,18)};DockPanel.SetDock(brand,Dock.Left);header.Children.Add(brand);
        var search=new TextBox{Background=Surface,Foreground=White,CaretBrush=White,BorderBrush=Hover,Padding=new Thickness(12,9,12,9),Margin=new Thickness(12,12,24,12),FontSize=15,ToolTip="Vyhľadať heslá podľa služby alebo mena"};
        var searchWrap=new Grid{MaxWidth=710};searchWrap.Children.Add(search);
        var hint=new TextBlock{Text="Vyhľadať heslá",Foreground=Muted,Margin=new Thickness(25,0,0,0),VerticalAlignment=VerticalAlignment.Center,IsHitTestVisible=false};searchWrap.Children.Add(hint);header.Children.Add(searchWrap);
        Grid.SetColumnSpan(header,2);root.Children.Add(header);
        var nav=new StackPanel{Margin=new Thickness(10,12,10,12)};var navBorder=new Border{Background=Bar,Child=nav};Grid.SetRow(navBorder,1);root.Children.Add(navBorder);
        var page=new StackPanel{Margin=new Thickness(24,22,24,30),MaxWidth=710};
        var scroll=new ScrollViewer{Content=page,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};Grid.SetRow(scroll,1);Grid.SetColumn(scroll,1);root.Children.Add(scroll);
        string selected=initial;var sections=new[]{"Heslá","Skontrolovať","Nastavenia"};
        var buttons=new Dictionary<string,Button>();
        void Label(string text,double size=14,Brush? color=null){var el=Detail(text,size);el.Foreground=color??White;page.Children.Add(el);}
        StackPanel Card(){var panel=new StackPanel();page.Children.Add(new Border{Background=Surface,CornerRadius=new CornerRadius(10),Padding=new Thickness(18),Margin=new Thickness(0,0,0,12),Child=panel});return panel;}
        void TextLine(StackPanel target,string title,string? desc=null){var label=Detail(title,15);label.Margin=new Thickness(0,0,0,5);target.Children.Add(label);if(desc!=null){var detail=Detail(desc,13);detail.Foreground=Muted;target.Children.Add(detail);}}
        void ActionLine(StackPanel target,string title,string description,string button,Action action){TextLine(target,title,description);target.Children.Add(SettingsAction(button,action));target.Children.Add(new Border{Height=1,Background=Hover,Margin=new Thickness(0,12,0,12)});}
        void Option(StackPanel target,string title,string description,bool value,Action<bool> apply){
            var cb=new CheckBox{Content=title,Foreground=White,FontSize=15,IsChecked=value,Margin=new Thickness(0,7,0,4)};
            cb.Click+=(_,_)=>{apply(cb.IsChecked==true);Save("settings.json",preferences);foreach(var tab in tabs.Where(x=>x.Initialized&&!x.Closed))try{tab.Web.CoreWebView2.Profile.IsPasswordAutosaveEnabled=preferences.SavePasswords;tab.Web.CoreWebView2.Profile.IsGeneralAutofillEnabled=preferences.Autofill;}catch{}};
            target.Children.Add(cb);var detail=Detail(description,13);detail.Foreground=Muted;target.Children.Add(detail);target.Children.Add(new Border{Height=1,Background=Hover,Margin=new Thickness(0,8,0,8)});
        }
        void Notice(string message)=>MessageBox.Show(this,message,"Správca hesiel WOLF");
        void Run(Action action){try{action();}catch(Exception ex){Notice("Operácia sa nepodarila: "+ex.Message);}}
        void ShowPage(string section)
        {
            if(t.Closed)return;
            selected=sections.Contains(section)?section:"Heslá";page.Children.Clear();scroll.ScrollToTop();
            foreach(var pair in buttons){pair.Value.Background=pair.Key==selected?B("#283B2A"):Brushes.Transparent;pair.Value.Foreground=pair.Key==selected?Green:White;}
            search.IsEnabled=selected=="Heslá";Label(selected,23);
            if(selected=="Heslá"){
                Label("Lokálne uložené heslá • beta. Trezor je oddelený od automaticky ukladaných hesiel WebView2. Nepoužívaj ho zatiaľ na citlivé účty.",13,Muted);
                page.Children.Add(SettingsAction("Pridať heslo",()=>EditVaultEntry(null,()=>ShowPage("Heslá"))));
                List<VaultEntry> all;try{all=ReadVault();}catch(Exception ex){Label("Trezor sa nepodarilo načítať: "+ex.Message,14);return;}
                var q=search.Text.Trim();var matches=all.Where(x=>x.Site.Contains(q,StringComparison.OrdinalIgnoreCase)||x.User.Contains(q,StringComparison.OrdinalIgnoreCase)).OrderBy(x=>x.Site).ToArray();
                var card=Card();TextLine(card,$"Uložené heslá ({matches.Length} z {all.Count})");
                if(matches.Length==0)TextLine(card,"Žiadne záznamy.");
                foreach(var entry in matches.Take(200)){
                    var row=new DockPanel{LastChildFill=true,Margin=new Thickness(0,3,0,3)};
                    var remove=SettingsAction("Odstrániť",()=>Run(()=>{if(MessageBox.Show(this,"Odstrániť vybraný záznam?","WOLF",MessageBoxButton.YesNo)==MessageBoxResult.Yes){ChangeVault(v=>v.Remove(entry));ShowPage("Heslá");}}));remove.FontSize=12;remove.MinHeight=32;remove.Margin=new Thickness(5,0,0,0);DockPanel.SetDock(remove,Dock.Right);row.Children.Add(remove);
                    var edit=SettingsAction("Upraviť",()=>EditVaultEntry(entry,()=>ShowPage("Heslá")));edit.FontSize=12;edit.MinHeight=32;edit.Margin=new Thickness(5,0,0,0);DockPanel.SetDock(edit,Dock.Right);row.Children.Add(edit);
                    var details=new StackPanel();TextLine(details,entry.Site,entry.User);row.Children.Add(details);card.Children.Add(row);card.Children.Add(new Border{Height=1,Background=Hover});
                }
                if(matches.Length>200)TextLine(card,"Zobrazuje sa prvých 200 výsledkov. Použi vyhľadávanie.");
            }else if(selected=="Skontrolovať"){
                Label("Lokálna kontrola dĺžky a opakovaného použitia hesiel. Nekontroluje databázy únikov ani WebView2.",13,Muted);
                var card=Card();TextLine(card,"Kontrola hesiel","Heslá sa nikam neposielajú. Kontrolu spustíš ručne.");
                var result=Detail("",14);card.Children.Add(SettingsAction("Skontrolovať heslá",()=>Run(()=>{
                    var all=ReadVault();var seen=new Dictionary<string,int>(StringComparer.Ordinal);int shortCount=0,unreadable=0;
                    foreach(var e in all){
                        try{var secret=UnprotectLocal(e.Secret);if(secret.Length<12)shortCount++;var hash=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(secret)));seen[hash]=seen.GetValueOrDefault(hash)+1;}
                        catch{unreadable++;}
                    }
                    result.Text=$"Skontrolovaných: {all.Count-unreadable}\nKratších než 12 znakov: {shortCount}\nOpakovane použitých: {seen.Values.Where(x=>x>1).Sum()}\nNečitateľných: {unreadable}\nNejde o kontrolu úniku hesiel.";
                })));card.Children.Add(result);
            }else{
                var card=Card();
                Option(card,"Ponúkať ukladanie hesiel","Používa vstavané ukladanie WebView2. Tieto záznamy sa nezobrazujú v lokálnom trezore.",preferences.SavePasswords,v=>preferences=preferences with{SavePasswords=v});
                Option(card,"Automaticky vypĺňať bežné údaje formulárov","Nastavenie WebView2; nejde o automatické prihlasovanie WOLF.",preferences.Autofill,v=>preferences=preferences with{Autofill=v});
                TextLine(card,"Šifrovanie v zariadení","Trezor používa Windows DPAPI pre aktuálny účet. Iné programy rovnakého používateľa môžu mať prístup. Bez nezávislého bezpečnostného auditu.");
                ActionLine(card,"Importovať heslá","Ručný import CSV z Chrome do lokálneho trezora; súbor sa neposiela na internet.","Vybrať súbor",()=>Run(()=>ImportVaultCsv()));
                ActionLine(card,"Export hesiel","CSV nie je šifrovaný. Ulož ho iba do bezpečného lokálneho priečinka a po prenose ho vymaž.","Exportovať CSV",()=>Run(()=>ExportVaultCsv()));
                TextLine(card,"Windows Hello a prístupové kľúče","Správa v rámci WOLF zatiaľ nie je podporovaná. Automatické prihlásenie, zmena uniknutého hesla a kontrola únikov tiež nie sú implementované.");
                ActionLine(card,"Vymazať všetky údaje trezora","Odstráni ručne uložené záznamy WOLF; nemení heslá WebView2 ani heslá na iných zariadeniach.","Vymazať údaje",()=>Run(()=>{if(MessageBox.Show(this,"Natrvalo vymazať všetky záznamy lokálneho trezora?","WOLF",MessageBoxButton.YesNo,MessageBoxImage.Warning)==MessageBoxResult.Yes){ChangeVault(v=>v.Clear());Notice("Lokálny trezor bol vymazaný.");}}));
            }
        }
        foreach(var section in sections){var b=SettingsAction(section,()=>ShowPage(section));b.Background=Brushes.Transparent;buttons[section]=b;nav.Children.Add(b);}
        search.TextChanged+=(_,_)=>{hint.Visibility=search.Text.Length==0?Visibility.Visible:Visibility.Collapsed;if(selected=="Heslá")ShowPage("Heslá");};
        t.SettingsSelect=ShowPage;ShowPage(initial);
    }
    void EditVaultEntry(VaultEntry? existing,Action refresh)
    {
        var d=Dialog(existing==null?"Pridať heslo":"Upraviť heslo",560,500);var s=new StackPanel{Margin=new Thickness(22)};d.Content=new ScrollViewer{Content=s,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        var title=Detail(existing==null?"Pridať heslo":"Upraviť heslo",23);title.Foreground=Green;s.Children.Add(title);
        s.Children.Add(Detail("Web alebo názov služby",13));var siteBox=new TextBox{Text=existing?.Site??"",MaxLength=512,Margin=new Thickness(0,0,0,12)};s.Children.Add(siteBox);
        s.Children.Add(Detail("Používateľské meno",13));var userBox=new TextBox{Text=existing?.User??"",MaxLength=512,Margin=new Thickness(0,0,0,12)};s.Children.Add(userBox);
        s.Children.Add(Detail(existing==null?"Heslo":"Nové heslo (prázdne = bez zmeny)",13));var pass=new PasswordBox{MaxLength=4096,Margin=new Thickness(0,0,0,12)};s.Children.Add(pass);
        var msg=Detail("",12);msg.Foreground=Muted;
        s.Children.Add(SettingsAction("Vygenerovať náhodné heslo",()=>pass.Password=Convert.ToBase64String(RandomNumberGenerator.GetBytes(24))));
        if(existing!=null)s.Children.Add(SettingsAction("Zobraziť uložené heslo",()=>{
            if(MessageBox.Show(d,"Zobraziť heslo na obrazovke? Uisti sa, že obrazovku nikto nesleduje ani nenahráva.","WOLF",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
            try{MessageBox.Show(d,UnprotectLocal(existing.Secret),"Uložené heslo");}catch{msg.Text="Heslo sa nepodarilo odomknúť.";}
        }));
        s.Children.Add(SettingsAction("Uložiť",()=>{
            if(string.IsNullOrWhiteSpace(siteBox.Text)||(existing==null&&pass.Password.Length==0)){msg.Text="Zadaj službu a heslo.";return;}
            try{
                var next=new VaultEntry(siteBox.Text.Trim(),userBox.Text.Trim(),pass.Password.Length==0?existing!.Secret:ProtectLocal(pass.Password));
                ChangeVault(v=>{if(existing!=null&&!v.Remove(existing))throw new IOException("Záznam sa medzičasom zmenil.");if(v.Any(e=>e.Site==next.Site&&e.User==next.User))throw new IOException("Takýto záznam už existuje.");v.Add(next);});
                pass.Clear();d.Close();refresh();
            }catch(Exception ex){msg.Text=ex.Message;}
        }));s.Children.Add(msg);d.ShowDialog();pass.Clear();
    }
    void ImportVaultCsv()
    {
        var picker=new OpenFileDialog{Filter="CSV (*.csv)|*.csv",CheckFileExists=true};if(picker.ShowDialog(this)!=true)return;
        if(new FileInfo(picker.FileName).Length>16*1024*1024)throw new IOException("CSV je príliš veľký.");
        if(MessageBox.Show(this,"Importovať heslá z vybraného lokálneho CSV? Súbor je nezašifrovaný; po prenose ho odstráň. Existujúce záznamy sa neprepíšu.","WOLF",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;
        using var parser=new TextFieldParser(picker.FileName,Encoding.UTF8,true){TextFieldType=FieldType.Delimited,HasFieldsEnclosedInQuotes=true,TrimWhiteSpace=false};parser.SetDelimiters(",");
        var header=parser.ReadFields()??throw new IOException("CSV je prázdny.");
        int Col(string name)=>Array.FindIndex(header,x=>string.Equals(x.Trim(),name,StringComparison.OrdinalIgnoreCase));
        int url=Col("url"),user=Col("username"),pw=Col("password");if(url<0||user<0||pw<0)throw new IOException("CSV musí obsahovať stĺpce url, username, password.");
        int max=Math.Max(url,Math.Max(user,pw));var imported=new List<VaultEntry>();
        while(!parser.EndOfData){
            var row=parser.ReadFields();if(row==null||row.Length<=max)continue;
            if(imported.Count>=10000)throw new IOException("Príliš veľa záznamov.");
            if(row[url].Length>512||row[user].Length>512||row[pw].Length>4096||string.IsNullOrWhiteSpace(row[url])||row[pw].Length==0)continue;
            imported.Add(new VaultEntry(row[url].Trim(),row[user].Trim(),ProtectLocal(row[pw])));
        }
        int count=0;ChangeVault(v=>{var seen=v.Select(e=>(e.Site,e.User)).ToHashSet();foreach(var entry in imported)if(seen.Add((entry.Site,entry.User))){v.Add(entry);count++;}});
        MessageBox.Show(this,$"Importované záznamy: {count}. CSV zostáva na disku; po prenose ho bezpečne odstráň.","WOLF");
    }
    void ExportVaultCsv()
    {
        if(MessageBox.Show(this,"Export vytvorí nezašifrovaný súbor so všetkými heslami z lokálneho trezora. Každý, kto k nemu získa prístup, ich môže prečítať. Nahrávaj ho iba do dôveryhodného správcu hesiel a potom ho vymaž. Pokračovať?","WOLF",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;
        var picker=new SaveFileDialog{FileName="WOLF-passwords.csv",Filter="CSV (*.csv)|*.csv",AddExtension=true,OverwritePrompt=true};if(picker.ShowDialog(this)!=true)return;
        var all=ReadVault();
        static string Csv(string value)=>"\""+value.Replace("\"","\"\"")+"\"";
        var lines=new List<string>{"url,username,password"};
        foreach(var e in all)lines.Add(Csv(e.Site)+","+Csv(e.User)+","+Csv(UnprotectLocal(e.Secret)));
        File.WriteAllLines(picker.FileName,lines,new UTF8Encoding(false));
        MessageBox.Show(this,"CSV uložený. Neotváraj ho v tabuľkovom editore, neposielaj ho a po prenose ho odstráň.","WOLF");
    }
}
