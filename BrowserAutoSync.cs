using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Win32;

namespace WolfBrowser;
internal sealed partial class Browser
{
    sealed record AutoSyncConfig(string Directory,string Device,string ProtectedPassphrase,bool Passwords=false,bool Bookmarks=true);
    readonly DispatcherTimer autoSyncTimer=new(){Interval=TimeSpan.FromMinutes(5)};
    bool autoSyncBusy;
    string autoSyncState="Synchronizácia je vypnutá.";
    string? autoSyncFingerprint;
    AutoSyncConfig? AutoSyncRead()=>Read<AutoSyncConfig>("auto-sync.json",new("","","")) is{} c&&Guid.TryParseExact(c.Device,"N",out _)&&!string.IsNullOrWhiteSpace(c.Directory)&&!string.IsNullOrWhiteSpace(c.ProtectedPassphrase)?c:null;
    static string ProtectLocal(string value)
    {
        var bytes=Encoding.UTF8.GetBytes(value);
        try{return Convert.ToBase64String(ProtectedData.Protect(bytes,null,DataProtectionScope.CurrentUser));}
        finally{CryptographicOperations.ZeroMemory(bytes);}
    }
    static string UnprotectLocal(string value)
    {
        var bytes=ProtectedData.Unprotect(Convert.FromBase64String(value),null,DataProtectionScope.CurrentUser);
        try{return Encoding.UTF8.GetString(bytes);}finally{CryptographicOperations.ZeroMemory(bytes);}
    }
    void StartAutoSync(){if(privateMode)return;autoSyncTimer.Tick+=(_,_)=>_=RunAutoSync();autoSyncTimer.Start();_=RunAutoSync();}
    async Task RunAutoSync()
    {
        if(privateMode||closing||autoSyncBusy)return;
        var cfg=AutoSyncRead();if(cfg==null){autoSyncState="Synchronizácia je vypnutá.";return;}
        autoSyncBusy=true;
        try{
            if(!Directory.Exists(cfg.Directory))throw new IOException("Cloudový priečinok nie je dostupný.");
            var secret=UnprotectLocal(cfg.ProtectedPassphrase);
            autoSyncState="Naposledy: "+DateTime.Now.ToString("g");
            if(cfg.Bookmarks){
            var remote=await Task.Run(()=>{
                var result=new List<SavedPage>();
                foreach(var path in Directory.EnumerateFiles(cfg.Directory,"WOLF-bookmarks-*.wolfsync").Take(50)){
                    var name=Path.GetFileNameWithoutExtension(path);
                    if(!Guid.TryParseExact(name["WOLF-bookmarks-".Length..],"N",out _))continue;
                    if(new FileInfo(path).Length>SyncLimit)throw new IOException("Súbor synchronizácie je príliš veľký.");
                    var payload=DecryptSync(File.ReadAllBytes(path),secret);if(payload.Schema!=1)throw new IOException("Neplatný súbor záložiek.");result.AddRange(payload.Bookmarks.Where(ValidPage));if(result.Count>100000)throw new IOException("Priveľa záložiek.");
                }return result;
            });
            if(closing||AutoSyncRead()!=cfg)return;
            var seen=bookmarks.Select(x=>x.Url).ToHashSet(StringComparer.Ordinal);
            var added=remote.Where(x=>seen.Add(x.Url)).ToList();
            if(added.Count>0&&!WriteImported("bookmarks.json",bookmarks,bookmarks.Concat(added).ToList()))throw new IOException("Záložky sa nepodarilo uložiť.");
            var snapshot=bookmarks.ToList();var fingerprint=Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(snapshot)));
            var target=Path.Combine(cfg.Directory,"WOLF-bookmarks-"+cfg.Device+".wolfsync");
            if(fingerprint!=autoSyncFingerprint||!File.Exists(target)){
                var data=await Task.Run(()=>EncryptSync(new SyncPayload(1,snapshot,null,null),secret));
                if(closing||AutoSyncRead()!=cfg)return;
                string tmp=target+"."+Guid.NewGuid().ToString("N")+".tmp";
                try{File.WriteAllBytes(tmp,data);File.Move(tmp,target,true);}finally{try{File.Delete(tmp);}catch{}}
                autoSyncFingerprint=fingerprint;
            }
            autoSyncState+=" • Pridané záložky: "+added.Count;
            }
            if(closing||AutoSyncRead()!=cfg)return;
            if(cfg.Passwords){if(secret.Length<16)throw new IOException("Synchronizácia hesiel vyžaduje frázu aspoň 16 znakov.");int count=await Task.Run(()=>SyncPasswordVault(cfg,secret));autoSyncState+=" • Heslá v trezore: "+count; if(active?.SettingsSelect!=null&&IsPasswordManagerAddress(active.InternalAddress))active.SettingsSelect.Invoke("Heslá");}
        }catch(CryptographicException){autoSyncState="Nesprávna heslová fráza alebo poškodený súbor. Cloudové súbory sa neprepísali.";}
        catch(Exception ex){autoSyncState="Synchronizácia zlyhala: "+ex.Message;}
        finally{autoSyncBusy=false;}
    }
    void ShowAutoSync()=>ShowAutoSyncOptions(null,null);
    void ShowAutoSyncOptions(bool? bookmarksChoice,bool? passwordsChoice)
    {
        if(privateMode)return;
        var d=Dialog("Automatická synchronizácia | WOLF Browser",690,580);
        var s=new StackPanel{Margin=new Thickness(24)};d.Content=new ScrollViewer{Content=s,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        var heading=Detail("WOLF Sync – automaticky",24);heading.Foreground=Green;s.Children.Add(heading);
        s.Children.Add(Detail("Vyber vlastný synchronizovaný priečinok OneDrive, Google Drive alebo Dropbox. WOLF synchronizuje vybrané údaje pri spustení a každých 5 minút. Na ďalšom zariadení použi rovnaký priečinok a heslovú frázu. Každé zariadenie má vlastný šifrovaný súbor. Zmazania záložiek sa zatiaľ neprenášajú.",13));
        s.Children.Add(Detail("Heslá lokálneho trezora možno voliteľne synchronizovať. Cookies, heslá WebView2 a história sa neodosielajú. Heslová fráza sa chráni systémom Windows DPAPI v aktuálnom účte. Použi vyhradený priečinok a silnú frázu aspoň 12 znakov. Šifrovanie zatiaľ nebolo nezávisle auditované.",13));
        var cfg=AutoSyncRead();var location=new TextBox{Text=cfg?.Directory??"",IsReadOnly=true,Margin=new Thickness(0,8,0,8),Padding=new Thickness(6)};s.Children.Add(location);
        s.Children.Add(ActionButton("Vybrať cloudový priečinok",()=>{var picker=new OpenFolderDialog{Title="Vyber vyhradený synchronizovaný priečinok"};if(picker.ShowDialog(d)==true)location.Text=picker.FolderName;}));
        s.Children.Add(Detail("Heslová fráza",13));var pass=new PasswordBox{MaxLength=512,Margin=new Thickness(0,0,0,8)};s.Children.Add(pass);
        var bookmarkSync=new CheckBox{Content="Synchronizovať záložky",Foreground=White,IsChecked=bookmarksChoice??cfg?.Bookmarks??true,Margin=new Thickness(0,0,0,10)};s.Children.Add(bookmarkSync);
        var passwordSync=new CheckBox{Content="Synchronizovať heslá WOLF (beta)",Foreground=White,IsChecked=passwordsChoice??cfg?.Passwords??false,Margin=new Thickness(0,0,0,10)};s.Children.Add(passwordSync);
        s.Children.Add(Detail("Heslá sa synchronizujú šifrovane vrátane zmien a odstránení. Pri súčasných rozdielnych úpravách sa synchronizácia zastaví. Testuj iba so skúšobnými účtami.",12));
        var msg=Detail(autoSyncState,13);msg.Foreground=Muted;
        s.Children.Add(ActionButton("Zapnúť automatickú synchronizáciu",()=>{
            if(autoSyncBusy){msg.Text="Počkaj na dokončenie prebiehajúcej synchronizácie.";return;}
            if(bookmarkSync.IsChecked!=true&&passwordSync.IsChecked!=true){msg.Text="Vyber aspoň jeden typ údajov.";return;}
            if(!Directory.Exists(location.Text)||pass.Password.Length<(passwordSync.IsChecked==true?16:12)){msg.Text="Vyber priečinok a zadaj frázu aspoň 12 znakov (16 pre heslá).";return;}
            if(MessageBox.Show(d,"Povoliť pravidelné šifrované ukladanie vybraných údajov do zvoleného priečinka?","WOLF Sync",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
            if(passwordSync.IsChecked==true&&MessageBox.Show(d,"Povoliť automatický prenos celého lokálneho trezora do vybraného cloudového priečinka? Použi vyhradený súkromný priečinok a silnú jedinečnú frázu. Cloud môže uchovávať staršie šifrované verzie. Funkcia je bez bezpečnostného auditu, testuj iba so skúšobnými účtami.","WOLF Sync",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;
            try{
                var next=new AutoSyncConfig(location.Text,cfg?.Device??Guid.NewGuid().ToString("N"),ProtectLocal(pass.Password),passwordSync.IsChecked==true,bookmarkSync.IsChecked==true);
                Save("auto-sync.json",next);autoSyncFingerprint=null;pass.Clear();d.Close();_=RunAutoSync();
            }catch(Exception ex){msg.Text=ex.Message;}
        },330));
        var now=ActionButton("Synchronizovať teraz",()=>{},240);s.Children.Add(now);now.Click+=async (_,_)=>{now.IsEnabled=false;await RunAutoSync();if(d.IsVisible){msg.Text=autoSyncState;now.IsEnabled=true;}};
        s.Children.Add(ActionButton("Vypnúť synchronizáciu",()=>{if(autoSyncBusy){msg.Text="Synchronizácia práve prebieha. Skús to po jej dokončení.";return;}try{File.Delete(Path.Combine(folder,"auto-sync.json"));autoSyncFingerprint=null;autoSyncState="Synchronizácia je vypnutá. Cloudové súbory zostali.";msg.Text=autoSyncState;}catch(Exception ex){msg.Text=ex.Message;}}));
        s.Children.Add(msg);d.ShowDialog();pass.Clear();
    }
}
