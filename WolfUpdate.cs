using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Win32;
using System.ComponentModel;

namespace WolfBrowser;

internal sealed partial class Browser
{
    static readonly Version InstalledVersion=new(1,8,3);
    const string ReleaseRoot="https://github.com/ptgamingsk/wolf-browser/releases";
    static readonly HttpClient UpdateHttp=new(){Timeout=TimeSpan.FromSeconds(35)};
    readonly DispatcherTimer updateTimer=new(){Interval=TimeSpan.FromMinutes(30)};
    bool checkingUpdates;
    Version? notifiedVersion;
    sealed record WolfRelease(Version Version,string Tag,string FileName,string? Digest);
    void StartUpdateCheck()
    {
        updateTimer.Tick+=(_,_)=>_ = CheckForUpdates(false);
        updateTimer.Start();
        _=CheckForUpdates(false);
    }
    void StopUpdateCheck()=>updateTimer.Stop();
    static async Task<WolfRelease?> FindUpdate()
    {
        using var request=new HttpRequestMessage(HttpMethod.Get,"https://api.github.com/repos/ptgamingsk/wolf-browser/releases?per_page=30");
        request.Headers.UserAgent.ParseAdd("WOLF-Browser/1.8.3");
        request.Headers.Accept.ParseAdd("application/vnd.github+json");
        using var response=await UpdateHttp.SendAsync(request);
        response.EnsureSuccessStatusCode();
        using var doc=JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        WolfRelease? newest=null;
        foreach(var item in doc.RootElement.EnumerateArray())
        {
            if(item.GetProperty("draft").GetBoolean())continue;
            string tag=item.GetProperty("tag_name").GetString()??"";
            var m=Regex.Match(tag,@"^v(\d+\.\d+\.\d+)(?:-beta)?$");
            if(!m.Success||!Version.TryParse(m.Groups[1].Value,out var version)||version<=InstalledVersion)continue;
            string name=$"WOLF-Browser-Setup-{version.ToString(3)}-x64.exe";
            bool hasInstaller=false,hasChecksum=false;string? digest=null;
            foreach(var asset in item.GetProperty("assets").EnumerateArray())
            {
                string? assetName=asset.GetProperty("name").GetString();
                if(assetName==name){hasInstaller=true;if(asset.TryGetProperty("digest",out var value)&&value.ValueKind==JsonValueKind.String)digest=value.GetString();}
                if(assetName=="SHA256SUMS.txt")hasChecksum=true;
            }
            if(!hasInstaller||!hasChecksum)continue;
            if(newest==null||version>newest.Version)newest=new WolfRelease(version,tag,name,digest);
        }
        return newest;
    }
    async Task CheckForUpdates(bool manual)
    {
        if(checkingUpdates||closing)return;
        checkingUpdates=true;
        try
        {
            var release=await FindUpdate();
            if(closing)return;
            if(release==null){if(manual)MessageBox.Show(this,"Používaš aktuálnu verziu 1.8.3.","WOLF Update");return;}
            if(!manual&&notifiedVersion!=null&&notifiedVersion>=release.Version)return;
            notifiedVersion=release.Version;
            if(manual||MessageBox.Show(this,$"Je dostupná nová verzia WOLF Browser {release.Version}.\nChceš zobraziť aktualizáciu?","WOLF Update",MessageBoxButton.YesNo,MessageBoxImage.Information)==MessageBoxResult.Yes)
                ShowUpdate(release);
        }
        catch(Exception ex){if(manual&&!closing)MessageBox.Show(this,"Kontrola aktualizácií zlyhala: "+ex.Message,"WOLF Update");}
        finally{checkingUpdates=false;}
    }
    void ShowUpdate(WolfRelease release)
    {
        var d=Dialog("WOLF Update",680,520);
        var s=new StackPanel{Margin=new Thickness(25)};d.Content=new ScrollViewer{Content=s,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        var heading=Detail("Je dostupná aktualizácia",24);heading.Foreground=Green;s.Children.Add(heading);
        s.Children.Add(Detail($"Tvoja verzia: {InstalledVersion}\nNová verzia: {release.Version}"));
        s.Children.Add(Detail("Po potvrdení WOLF stiahne inštalátor z GitHub Releases, overí SHA-256, ukončí aktuálne okno a spustí inštaláciu. Po úspešnej inštalácii sa WOLF znova otvorí. Inštalátor zatiaľ nie je digitálne podpísaný. SHA-256 nie je dôkaz identity vydavateľa. Bezpečnostné upozornenia Windows zostávajú aktívne. Ulož rozpracované formuláre a ukonči ostatné okná.",13));
        var msg=Detail("",12);msg.Foreground=Muted;
        bool busy=false;
        d.Closing+=(_,e)=>{if(busy)e.Cancel=true;};
        var install=ActionButton("Aktualizovať a znova spustiť",()=>{},285);s.Children.Add(install);
        install.Click+=async (_,_)=>{
            if(busy)return;
            if(!CanInstallHere(out var reason)){msg.Text=reason;return;}
            if(MessageBox.Show(d,$"Stiahnuť a nainštalovať WOLF Browser {release.Version}? Inštalátor zatiaľ nie je podpísaný. Pokračuj iba ak dôveruješ tomuto GitHub vydaniu. Neobchádzaj bezpečnostné upozornenia Windows. Prehliadač sa zavrie; neuložené formuláre a sťahovania môžu byť prerušené.","WOLF Update",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;
            busy=true;install.IsEnabled=false;msg.Text="Sťahujem a overujem aktualizáciu…";
            try{
                string cache=Path.Combine(BaseFolder,"Updates",Guid.NewGuid().ToString("N"));Directory.CreateDirectory(cache);
                string file=Path.Combine(cache,release.FileName);await DownloadVerified(release,file);
                if(!CanInstallHere(out reason))throw new InvalidOperationException(reason);
                File.WriteAllText(file+":Zone.Identifier","[ZoneTransfer]\r\nZoneId=3\r\n");
                var info=new ProcessStartInfo(file){UseShellExecute=true,WorkingDirectory=cache};
                info.Arguments="/SILENT /NORESTART /NORESTARTAPPLICATIONS /WOLFUPDATE=1 /WOLFWAITPID="+Environment.ProcessId+(profileId==null?"":" /WOLFPROFILE="+profileId);
                using var installer=Process.Start(info)??throw new InvalidOperationException("Inštalátor sa nepodarilo spustiť.");
                busy=false;d.Close();Close();
            }catch(Exception ex){if(d.IsVisible)msg.Text="Aktualizácia sa nepodarila: "+ex.Message;}
            finally{busy=false;install.IsEnabled=true;}
        };
        var download=ActionButton("Stiahnuť a overiť EXE",()=>{},260);s.Children.Add(download);
        download.Click+=async (_,_)=>{
            var picker=new SaveFileDialog{FileName=release.FileName,Filter="Inštalátor (*.exe)|*.exe",AddExtension=true,OverwritePrompt=true};
            if(busy||picker.ShowDialog(d)!=true)return;
            busy=true;install.IsEnabled=false;download.IsEnabled=false;msg.Text="Sťahujem a overujem súbor…";
            try{await DownloadVerified(release,picker.FileName);if(d.IsVisible)msg.Text="SHA-256 súhlasí. Súbor je uložený. Zavri WOLF Browser a nainštaluj novú verziu, iba ak dôveruješ vydavateľovi.\n"+picker.FileName;}
            catch(Exception ex){if(d.IsVisible)msg.Text="Sťahovanie zlyhalo: "+ex.Message;}
            finally{busy=false;install.IsEnabled=true;download.IsEnabled=true;}
        };
        s.Children.Add(ActionButton("Otvoriť vydanie na GitHube",()=>{try{Process.Start(new ProcessStartInfo(ReleaseRoot+"/tag/"+release.Tag){UseShellExecute=true});}catch(Exception ex){msg.Text=ex.Message;}}));
        s.Children.Add(msg);d.ShowDialog();
    }
    bool CanInstallHere(out string reason)
    {
        reason="";
        if(privateMode){reason="Aktualizuj z bežného okna.";return false;}
        try{
            string? exe=Environment.ProcessPath;
            using var key=Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\PTGamingSK.WOLF.Browser_is1");
            string? dir=key?.GetValue("InstallLocation") as string;
            if(string.IsNullOrWhiteSpace(dir)||exe==null||!string.Equals(Path.GetFullPath(exe),Path.GetFullPath(Path.Combine(dir,"WOLF Browser.exe")),StringComparison.OrdinalIgnoreCase)){reason="Automatická inštalácia je dostupná iba pre nainštalovaný WOLF Browser. Pre ZIP verziu použi ručný inštalátor.";return false;}
            var processes=Process.GetProcessesByName("WOLF Browser");
            try{if(processes.Any(x=>x.Id!=Environment.ProcessId)){reason="Najprv zavri ostatné okná a profily WOLF Browser.";return false;}}finally{foreach(var proc in processes)proc.Dispose();}
            if(downloads.Any(x=>{try{return x.State==Microsoft.Web.WebView2.Core.CoreWebView2DownloadState.InProgress;}catch{return false;}})){reason="Najprv dokonči alebo zruš prebiehajúce sťahovania.";return false;}
            return true;
        }catch(Exception ex){reason="Inštaláciu sa nepodarilo overiť: "+ex.Message;return false;}
    }
    static async Task DownloadVerified(WolfRelease release,string target)
    {
        string baseUrl=ReleaseRoot+"/download/"+release.Tag+"/";
        using var sumsResponse=await UpdateHttp.GetAsync(baseUrl+"SHA256SUMS.txt",HttpCompletionOption.ResponseHeadersRead);
        sumsResponse.EnsureSuccessStatusCode();
        using var sr=new StreamReader(await sumsResponse.Content.ReadAsStreamAsync());
        char[] chars=new char[8193];int count=0,n;
        while(count<chars.Length&&(n=await sr.ReadAsync(chars.AsMemory(count,chars.Length-count)))>0)count+=n;
        if(count>8192)throw new IOException("Neplatný kontrolný súčet.");
        var pattern=@"^([a-fA-F0-9]{64})[ \t]+\*?"+Regex.Escape(release.FileName)+@"\r?$";
        var match=Regex.Match(new string(chars,0,count),pattern,RegexOptions.Multiline);
        if(!match.Success)throw new IOException("Chýba kontrolný súčet inštalátora.");
        var expected=Convert.FromHexString(match.Groups[1].Value);
        if(release.Digest is{} dig&&dig.StartsWith("sha256:",StringComparison.OrdinalIgnoreCase)&&!string.Equals(dig[7..],match.Groups[1].Value,StringComparison.OrdinalIgnoreCase))throw new IOException("Kontrolné súčty vydania sa nezhodujú.");
        string temp=target+"."+Guid.NewGuid().ToString("N")+".download";
        try
        {
            using var timeout=new CancellationTokenSource(TimeSpan.FromMinutes(15));
            using var response=await UpdateHttp.GetAsync(baseUrl+release.FileName,HttpCompletionOption.ResponseHeadersRead,timeout.Token);
            response.EnsureSuccessStatusCode();
            const long limit=250L*1024*1024;
            if(response.Content.Headers.ContentLength>limit)throw new IOException("Súbor je príliš veľký.");
            using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            await using(var stream=await response.Content.ReadAsStreamAsync(timeout.Token))
            await using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None,81920,true))
            {
                var buffer=new byte[81920];long total=0;int got;
                while((got=await stream.ReadAsync(buffer.AsMemory(),timeout.Token))>0){total+=got;if(total>limit)throw new IOException("Súbor je príliš veľký.");hash.AppendData(buffer,0,got);await output.WriteAsync(buffer.AsMemory(0,got),timeout.Token);}
            }
            if(!CryptographicOperations.FixedTimeEquals(hash.GetHashAndReset(),expected))throw new IOException("SHA-256 nesúhlasí. Súbor nebol uložený.");
            File.Move(temp,target,true);
        }
        finally{if(File.Exists(temp))File.Delete(temp);}
    }
}
