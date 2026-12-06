using System.IO;
using System.Security.Cryptography;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace WolfBrowser;

internal sealed partial class Browser
{
    sealed record SyncVaultEntry(string Site,string User,string Password);
    sealed record SyncPayload(int Schema,List<SavedPage> Bookmarks,List<SavedPage>? History,Preferences? Settings,List<SyncVaultEntry>? Passwords=null,List<SyncRevision>? VaultChanges=null);
    const int SyncRounds=600000;
    static readonly byte[] SyncMagic="WOLFSYNC1"u8.ToArray();
    const int SyncLimit=32*1024*1024;
    static byte[] EncryptSync(SyncPayload payload,string passphrase)
    {
        byte[] plain=JsonSerializer.SerializeToUtf8Bytes(payload);
        if(plain.Length>SyncLimit-53)throw new IOException("Údaje sú príliš veľké.");
        byte[] salt=RandomNumberGenerator.GetBytes(16),nonce=RandomNumberGenerator.GetBytes(12);
        byte[] key=Rfc2898DeriveBytes.Pbkdf2(passphrase,salt,SyncRounds,HashAlgorithmName.SHA256,32);
        try
        {
            var output=new byte[SyncMagic.Length+16+12+16+plain.Length];
            SyncMagic.CopyTo(output,0);salt.CopyTo(output,9);nonce.CopyTo(output,25);
            using var aes=new AesGcm(key,16);
            aes.Encrypt(nonce,plain,output.AsSpan(53),output.AsSpan(37,16),output.AsSpan(0,37));
            return output;
        }
        finally{CryptographicOperations.ZeroMemory(key);CryptographicOperations.ZeroMemory(plain);}
    }
    static SyncPayload DecryptSync(byte[] data,string passphrase)
    {
        if(data.Length<53||data.Length>SyncLimit||!data.AsSpan(0,9).SequenceEqual(SyncMagic))throw new IOException("Neplatný súbor WOLF Sync.");
        byte[] key=Rfc2898DeriveBytes.Pbkdf2(passphrase,data.AsSpan(9,16).ToArray(),SyncRounds,HashAlgorithmName.SHA256,32);
        byte[] plain=new byte[data.Length-53];
        try
        {
            using var aes=new AesGcm(key,16);
            aes.Decrypt(data.AsSpan(25,12),data.AsSpan(53),data.AsSpan(37,16),plain,data.AsSpan(0,37));
            var p=JsonSerializer.Deserialize<SyncPayload>(plain)??throw new IOException("Neplatný obsah.");
            if(p.Schema is not (1 or 2 or 3)||p.Bookmarks==null||p.Bookmarks.Count>100000||p.History?.Count>2000||p.Passwords?.Count>10000||p.Schema==1&&p.Passwords!=null||p.Schema!=3&&p.VaultChanges!=null||p.Schema==3&&(p.VaultChanges==null||p.VaultChanges.Count>20000||p.Passwords!=null))throw new IOException("Nepodporovaný obsah.");
            if(p.Passwords!=null&&p.Passwords.Any(x=>x==null||string.IsNullOrWhiteSpace(x.Site)||x.Site.Length>512||x.User==null||x.User.Length>512||string.IsNullOrEmpty(x.Password)||x.Password.Length>4096))throw new IOException("Neplatný obsah trezora.");
            if(p.VaultChanges!=null&&p.VaultChanges.Any(x=>x==null||string.IsNullOrWhiteSpace(x.Site)||x.Site.Length>512||x.User==null||x.User.Length>512||x.Revision<1||x.Revision>=long.MaxValue-1||!Guid.TryParseExact(x.ChangeId,"N",out _)||x.Deleted&&x.Password!=null||!x.Deleted&&(string.IsNullOrEmpty(x.Password)||x.Password.Length>4096)))throw new IOException("Neplatná revízia trezora.");
            return p;
        }
        finally{CryptographicOperations.ZeroMemory(key);CryptographicOperations.ZeroMemory(plain);}
    }
    List<SyncVaultEntry> ExportSyncVault()=>ReadVault().Select(e=>new SyncVaultEntry(e.Site,e.User,UnprotectLocal(e.Secret))).ToList();
    int MergeSyncVault(List<SyncVaultEntry> incoming){int count=0;ChangeVault(v=>{var seen=v.Select(e=>(e.Site,e.User)).ToHashSet();foreach(var e in incoming)if(seen.Add((e.Site,e.User))){v.Add(new VaultEntry(e.Site,e.User,ProtectLocal(e.Password)));count++;}});return count;}
    static bool ValidPage(SavedPage? p)=>p!=null&&Allowed(p.Url)&&p.Url.Length<=32768&&p.Title!=null&&p.Title.Length<=8192;
    void ShowWolfSync()
    {
        var d=Dialog("WOLF Sync | WOLF Browser",690,590);
        var s=new StackPanel{Margin=new Thickness(24)};d.Content=new ScrollViewer{Content=s,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        var heading=Detail("WOLF Sync – šifrovaný prenos",24);heading.Foreground=Green;s.Children.Add(heading);
        s.Children.Add(Detail("Vytvor šifrovaný súbor záložiek a voliteľne histórie a nastavení. Ulož ho do vlastného cloudového priečinka alebo prenes na iný počítač a tam ho importuj. Toto je ručný prenos, nie priebežná cloudová synchronizácia.",13));
        s.Children.Add(Detail("Použi rovnakú silnú heslovú frázu na export aj import. Minimálne 12 znakov. Heslo sa neukladá. Pri jeho strate sa súbor nedá obnoviť.",13));
        var pass=new PasswordBox{MinWidth=250,MaxLength=512,Height=34,Margin=new Thickness(0,0,0,12)};s.Children.Add(pass);
        var hist=new CheckBox{Content="Zahrnúť / importovať históriu (max. 2 000 návštev)",Foreground=White,IsChecked=false,Margin=new Thickness(0,0,0,10)};
        var settings=new CheckBox{Content="Zahrnúť / prevziať nastavenia prehliadača",Foreground=White,IsChecked=false,Margin=new Thickness(0,0,0,12)};
        s.Children.Add(hist);s.Children.Add(settings);
        var passwords=new CheckBox{Content="Zahrnúť / importovať heslá lokálneho trezora (beta)",Foreground=White,IsChecked=false,Margin=new Thickness(0,0,0,12)};s.Children.Add(passwords);
        var msg=Detail("",12);msg.Foreground=Muted;
        var export=ActionButton("Exportovať šifrovaný súbor",()=>{},270);var import=ActionButton("Importovať a zlúčiť údaje",()=>{},270);
        s.Children.Add(export);s.Children.Add(import);s.Children.Add(msg);
        void Busy(bool busy){export.IsEnabled=import.IsEnabled=pass.IsEnabled=hist.IsEnabled=settings.IsEnabled=passwords.IsEnabled=!busy;}
        export.Click+=async (_,_)=>{
            string secret=pass.Password;if(secret.Length<12){msg.Text="Zadaj silnú heslovú frázu s aspoň 12 znakmi.";return;}
            var picker=new SaveFileDialog{FileName="WOLF-Sync-"+DateTime.Now.ToString("yyyy-MM-dd")+".wolfsync",Filter="WOLF Sync (*.wolfsync)|*.wolfsync",AddExtension=true,OverwritePrompt=true};
            if(picker.ShowDialog(d)!=true)return;
            bool includePasswords=passwords.IsChecked==true;
            if(includePasswords&&(secret.Length<16||MessageBox.Show(d,"Export hesiel vytvorí prenosnú šifrovanú kópiu. Použi jedinečnú heslovú frázu aspoň 16 znakov. Kto má súbor a frázu, môže získať všetky heslá. Testuj iba s neškodnými účtami. Pokračovať?","WOLF Sync",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)){msg.Text="Export hesiel nebol povolený.";return;}
            SyncPayload payload;try{payload=new SyncPayload(includePasswords?2:1,bookmarks.ToList(),hist.IsChecked==true?history.Take(2000).ToList():null,settings.IsChecked==true?preferences:null,includePasswords?ExportSyncVault():null);}catch(Exception ex){msg.Text="Export zlyhal: "+ex.Message;return;}
            Busy(true);msg.Text="Šifrujem údaje…";
            string temp=picker.FileName+"."+Guid.NewGuid().ToString("N")+".tmp";
            try{var data=await Task.Run(()=>EncryptSync(payload,secret));await File.WriteAllBytesAsync(temp,data);File.Move(temp,picker.FileName,true);msg.Text="Šifrovaný súbor uložený. Prenes ho na ďalší počítač.";}
            catch(Exception ex){msg.Text="Export zlyhal: "+ex.Message;}
            finally{try{if(File.Exists(temp))File.Delete(temp);}catch{}pass.Clear();Busy(false);}
        };
        import.Click+=async (_,_)=>{
            string secret=pass.Password;if(secret.Length<12){msg.Text="Zadaj heslovú frázu použitú pri exporte.";return;}
            var picker=new OpenFileDialog{Filter="WOLF Sync (*.wolfsync)|*.wolfsync",CheckFileExists=true};
            if(picker.ShowDialog(d)!=true)return;
            bool takeHistory=hist.IsChecked==true,takeSettings=settings.IsChecked==true,takePasswords=passwords.IsChecked==true;
            Busy(true);msg.Text="Overujem a dešifrujem súbor…";
            try
            {
                if(new FileInfo(picker.FileName).Length>SyncLimit)throw new IOException("Súbor je príliš veľký.");
                var data=await File.ReadAllBytesAsync(picker.FileName);
                var payload=await Task.Run(()=>DecryptSync(data,secret));
                if(payload.Schema==3)throw new IOException("Tento súbor patrí automatickej synchronizácii hesiel.");
                if(!d.IsVisible)return;
                var seen=bookmarks.Select(x=>x.Url).ToHashSet(StringComparer.Ordinal);
                var newBookmarks=payload.Bookmarks.Where(x=>ValidPage(x)&&seen.Add(x.Url)).ToList();
                var merged=bookmarks.Concat(newBookmarks).ToList();
                if(!WriteImported("bookmarks.json",bookmarks,merged))throw new IOException("Záložky sa nepodarilo uložiť.");
                string result=$"Pridané záložky: {newBookmarks.Count}.";
                if(takeHistory&&payload.History!=null)
                {
                    var existing=history.Select(x=>(x.Url,x.Time.UtcTicks)).ToHashSet();
                    var newHistory=payload.History.Where(x=>ValidPage(x)&&existing.Add((x.Url,x.Time.UtcTicks))).ToList();
                    var combined=history.Concat(newHistory).OrderByDescending(x=>x.Time).Take(2000).ToList();
                    if(WriteImported("history.json",history,combined))result+=" História zlúčená.";else result+=" Uloženie histórie zlyhalo.";
                }
                if(takeSettings&&payload.Settings!=null&&MessageBox.Show(d,"Prevziať nastavenia zo súboru? Nahradia aktuálne nastavenia tohto profilu.","WOLF Sync",MessageBoxButton.YesNo)==MessageBoxResult.Yes)
                {
                    preferences=payload.Settings;Save("settings.json",preferences);UpdateShield();RefreshBookmarksBar();
                    if(Core is{} c){c.Profile.IsPasswordAutosaveEnabled=preferences.SavePasswords;c.Profile.IsGeneralAutofillEnabled=preferences.Autofill;}
                    result+=" Nastavenia prevzaté.";
                }
                if(takePasswords&&payload.Passwords!=null&&MessageBox.Show(d,"Importovať heslá do lokálneho trezora? Existujúce záznamy sa neprepíšu.","WOLF Sync",MessageBoxButton.YesNo,MessageBoxImage.Warning)==MessageBoxResult.Yes){try{result+=$" Pridané heslá: {MergeSyncVault(payload.Passwords)}.";}catch{result+=" Import hesiel zlyhal; pôvodný trezor zostal zachovaný.";}}
                msg.Text=result+" Pôvodné záložky zostali zachované.";
            }
            catch(CryptographicException){msg.Text="Nesprávna heslová fráza alebo poškodený súbor. Údaje neboli importované.";}
            catch(Exception ex){msg.Text="Import zlyhal: "+ex.Message;}
            finally{pass.Clear();Busy(false);}
        };
        s.Children.Add(Detail("Heslá lokálneho trezora sú voliteľné. Heslá WebView2, prihlasovacie cookies, otvorené karty ani rozšírenia sa neprenášajú. Zmazané záložky sa medzi zariadeniami automaticky nemažú. Šifrovanie AES-256-GCM a PBKDF2; zatiaľ bez nezávislého bezpečnostného auditu.",12));
        d.ShowDialog();pass.Clear();
    }
}
