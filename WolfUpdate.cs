using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using System.Net;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Win32;
using System.ComponentModel;

namespace WolfBrowser;

internal sealed partial class Browser
{
    static readonly Version InstalledVersion=new(1,10,2);
    const string ReleaseRoot="https://github.com/ptgamingsk/wolf-browser/releases";
    static readonly HttpClient UpdateHttp=new(){Timeout=TimeSpan.FromSeconds(35)};
    readonly DispatcherTimer updateTimer=new(){Interval=TimeSpan.FromMinutes(30)};
    bool checkingUpdates,installingUpdate;
    string updateState="Kontrola ešte neprebehla.";
    string? stagedInstaller,stagedHash;
    WolfRelease? stagedRelease;
    event Action? UpdateStateChanged;
    sealed record WolfRelease(Version Version,string Tag,string FileName,string? Digest);
    void SetUpdateState(string state){updateState=state;UpdateStateChanged?.Invoke();}
    void StartUpdateCheck(bool immediate=true)
    {
        updateTimer.Tick+=(_,_)=>_ = CheckForUpdates(false);
        updateTimer.Start();
        if(immediate)_=CheckForUpdates(false);
    }
    void StopUpdateCheck()=>updateTimer.Stop();
    // Run before restoring a browsing session. Closing the prompt lets browsing start;
    // a download already in progress may finish in this process, but never restarts it.
    async Task CheckUpdateAtStartup()
    {
        if(closing||privateMode)return;
        var d=Dialog("WOLF Browser – spustenie",540,290);
        d.ResizeMode=ResizeMode.NoResize;
        var panel=new StackPanel{Margin=new Thickness(24)};
        d.Content=panel;
        var heading=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,0,0,14)};
        heading.Children.Add(WolfMark(38));
        var title=Detail("WOLF Browser",25);title.Foreground=Green;title.VerticalAlignment=VerticalAlignment.Center;title.Margin=new Thickness(12,0,0,0);heading.Children.Add(title);panel.Children.Add(heading);
        var label=Detail("Kontrolujem aktualizácie pred otvorením kariet…",15);label.Margin=new Thickness(0,0,0,12);panel.Children.Add(label);
        var progress=new ProgressBar{Height=5,IsIndeterminate=true,Foreground=Green,Background=Hover};panel.Children.Add(progress);
        var hint=Detail("Ak je dostupná nová verzia, WOLF ju automaticky stiahne a overí. Inštalátor zatiaľ vyžaduje potvrdenie.",13);hint.Foreground=Muted;hint.Margin=new Thickness(0,12,0,8);panel.Children.Add(hint);
        var skip=SettingsAction("Pokračovať do prehliadača",()=>d.Close());panel.Children.Add(skip);
        void Refresh(){label.Text=updateState;skip.IsEnabled=!installingUpdate;}
        UpdateStateChanged+=Refresh;
        bool startedCheck=false;
        d.Closed+=(_,_)=>UpdateStateChanged-=Refresh;
        d.Closing+=(_,e)=>{if(installingUpdate)e.Cancel=true;};
        d.Loaded+=async (_,_)=>{
            if(startedCheck)return;startedCheck=true;
            await CheckForUpdates(false);
            if(!d.IsVisible||closing)return;
            if(stagedRelease!=null&&stagedInstaller!=null&&!checkingUpdates){
                await InstallStagedUpdate(d);
            }
            if(d.IsVisible&&!closing)d.Close();
        };
        d.ShowDialog();
        await Task.CompletedTask;
    }

    static DateTimeOffset apiRetryAfter=DateTimeOffset.MinValue;
    static readonly SemaphoreSlim updateLookupLock=new(1,1);
    static DateTimeOffset lastLookup=DateTimeOffset.MinValue;
    static WolfRelease? cachedRelease;
    static async Task<WolfRelease?> FindUpdate()
    {
        await updateLookupLock.WaitAsync();
        try{
            if(DateTimeOffset.UtcNow-lastLookup<TimeSpan.FromMinutes(2))return cachedRelease;
            WolfRelease? result;
            if(DateTimeOffset.UtcNow<apiRetryAfter)result=await FindUpdateFromFeed();
            else result=await FindUpdateFromApi();
            cachedRelease=result;lastLookup=DateTimeOffset.UtcNow;return result;
        }finally{updateLookupLock.Release();}
    }
    static async Task<WolfRelease?> FindUpdateFromFeed()
    {
        using var request=new HttpRequestMessage(HttpMethod.Get,ReleaseRoot+".atom");
        request.Headers.UserAgent.ParseAdd("WOLF-Browser/1.10.2");
        using var response=await UpdateHttp.SendAsync(request,HttpCompletionOption.ResponseHeadersRead);
        if(!response.IsSuccessStatusCode)throw new IOException("Kontrola vydaní je dočasne nedostupná. Najnovší inštalátor nájdeš v Poznámkach k vydaniam.");
        using var stream=await response.Content.ReadAsStreamAsync();
        using var reader=XmlReader.Create(stream,new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=1024*1024});
        var doc=XDocument.Load(reader);
        XNamespace atom="http://www.w3.org/2005/Atom";
        if(doc.Root?.Name!=atom+"feed")throw new IOException("Neplatný zoznam vydaní.");
        var candidates=new List<WolfRelease>();
        bool recognized=false;
        foreach(var entry in doc.Root.Elements(atom+"entry")){
            foreach(var link in entry.Elements(atom+"link")){
                var href=(string?)link.Attribute("href");
                if(href==null||!href.StartsWith(ReleaseRoot+"/tag/",StringComparison.Ordinal))continue;
                string tag=href[(ReleaseRoot.Length+5)..];
                var m=Regex.Match(tag,@"^v(\d+\.\d+\.\d+)(?:-beta)?$");
                if(!m.Success||!Version.TryParse(m.Groups[1].Value,out var version))continue;
                recognized=true;
                if(version>InstalledVersion)candidates.Add(new WolfRelease(version,tag,$"WOLF-Browser-Setup-{version.ToString(3)}-x64.exe",null));
            }
        }
        if(!recognized)throw new IOException("Záložný zoznam vydaní neobsahuje rozpoznateľné verzie. Použi Poznámky k vydaniam.");
        if(candidates.Count==0)return null;
        // A feed entry alone does not establish that a release has an installer.
        // Confirm both public assets before offering it; DownloadVerified still verifies SHA-256.
        foreach(var release in candidates.OrderByDescending(x=>x.Version).Take(3)){
            string prefix=ReleaseRoot+"/download/"+release.Tag+"/";
            using var sums=await UpdateHttp.GetAsync(prefix+"SHA256SUMS.txt",HttpCompletionOption.ResponseHeadersRead);
            if(sums.StatusCode==HttpStatusCode.NotFound)continue;
            sums.EnsureSuccessStatusCode();
            using var head=new HttpRequestMessage(HttpMethod.Head,prefix+release.FileName);
            using var installer=await UpdateHttp.SendAsync(head,HttpCompletionOption.ResponseHeadersRead);
            if(installer.StatusCode==HttpStatusCode.NotFound)continue;
            installer.EnsureSuccessStatusCode();
            return release;
        }
        throw new IOException("Nové vydanie ešte nemá dostupný overiteľný inštalátor. Skús neskôr alebo otvor Poznámky k vydaniam.");
    }
    static async Task<WolfRelease?> FindUpdateFromApi()
    {
        using var request=new HttpRequestMessage(HttpMethod.Get,"https://api.github.com/repos/ptgamingsk/wolf-browser/releases?per_page=30");
        request.Headers.UserAgent.ParseAdd("WOLF-Browser/1.10.2");
        request.Headers.Accept.ParseAdd("application/vnd.github+json");
        using var response=await UpdateHttp.SendAsync(request);
        if(response.StatusCode==HttpStatusCode.Forbidden||(int)response.StatusCode==429){
            var now=DateTimeOffset.UtcNow;
            apiRetryAfter=now.AddHours(1);
            if(response.Headers.TryGetValues("X-RateLimit-Reset",out var reset)&&long.TryParse(reset.FirstOrDefault(),out var seconds)&&seconds>0&&seconds<253402300799L){
                var until=DateTimeOffset.FromUnixTimeSeconds(seconds).AddSeconds(10);
                if(until>apiRetryAfter)apiRetryAfter=until;
            }
            if(response.Headers.RetryAfter?.Date is{} date&&date>apiRetryAfter)apiRetryAfter=date;
            if(response.Headers.RetryAfter?.Delta is{} delay&&delay>TimeSpan.Zero&&delay<TimeSpan.FromDays(7)&&now+delay>apiRetryAfter)apiRetryAfter=now+delay;
            return await FindUpdateFromFeed();
        }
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
        if(privateMode||checkingUpdates||installingUpdate||closing)return;
        checkingUpdates=true;
        SetUpdateState("Kontrolujem dostupnosť aktualizácií…");
        try{
            var release=await FindUpdate();
            if(closing)return;
            if(release==null){stagedRelease=null;stagedInstaller=null;stagedHash=null;SetUpdateState("WOLF Browser je aktuálny.");return;}
            if(stagedRelease?.Version==release.Version&&stagedInstaller!=null&&File.Exists(stagedInstaller)){
                SetUpdateState($"Verzia {release.Version} je pripravená. Aktualizáciu dokončíš reštartovaním.");return;
            }
            stagedRelease=null;stagedInstaller=null;stagedHash=null;
            string cache=Path.Combine(BaseFolder,"Updates","v"+release.Version.ToString(3));Directory.CreateDirectory(cache);
            string file=Path.Combine(cache,release.FileName);
            SetUpdateState($"Sťahujem aktualizáciu {release.Version}…");
            var progress=new Progress<int>(value=>{if(!closing&&checkingUpdates)SetUpdateState($"Sťahujem aktualizáciu {release.Version}… {value} %");});
            string verifiedHash=await DownloadVerified(release,file,progress);
            File.WriteAllText(file+":Zone.Identifier","[ZoneTransfer]\r\nZoneId=3\r\n");
            stagedHash=verifiedHash;
            if(closing)return;
            stagedInstaller=file;stagedRelease=release;
            SetUpdateState($"Verzia {release.Version} je stiahnutá a overená. Aktualizáciu dokončíš reštartovaním.");
        }catch(Exception ex){if(!closing)SetUpdateState("Aktualizácia sa nepodarila. "+ex.Message+" — Ručné stiahnutie: Poznámky k vydaniam.");}
        finally{checkingUpdates=false;if(!closing)UpdateStateChanged?.Invoke();}
    }
    async Task InstallStagedUpdate(Window owner)
    {
        if(installingUpdate||checkingUpdates||closing||stagedRelease==null||stagedInstaller==null||stagedHash==null)return;
        if(!CanInstallHere(out var reason)){SetUpdateState(reason);return;}
        if(MessageBox.Show(owner,$"Nainštalovať WOLF Browser {stagedRelease.Version} a znova ho spustiť? Ulož rozpracované formuláre. Inštalátor nie je digitálne podpísaný. Pokračuj iba ak dôveruješ vydavateľovi; neobchádzaj bezpečnostné upozornenia Windows.","WOLF Update",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;
        installingUpdate=true;SetUpdateState("Overujem inštalátor pred reštartom…");
        try{
            string file=stagedInstaller;string hash;
            using(var input=File.OpenRead(file))hash=Convert.ToHexString(await SHA256.HashDataAsync(input));
            if(!string.Equals(hash,stagedHash,StringComparison.OrdinalIgnoreCase))throw new IOException("Kontrolný súčet sa zmenil. Zopakuj kontrolu aktualizácie.");
            if(!CanInstallHere(out reason))throw new InvalidOperationException(reason);
            var info=new ProcessStartInfo(file){UseShellExecute=true,WorkingDirectory=Path.GetDirectoryName(file)!};
            info.Arguments="/SILENT /NORESTART /NORESTARTAPPLICATIONS /WOLFUPDATE=1 /WOLFWAITPID="+Environment.ProcessId+(profileId==null?"":" /WOLFPROFILE="+profileId);
            using var installer=Process.Start(info)??throw new InvalidOperationException("Inštalátor sa nepodarilo spustiť.");
            installingUpdate=false;if(tabs.Count==0)skipSessionSave=true;if(owner!=this)owner.Close();Close();
        }catch(Exception ex){if(!closing)SetUpdateState("Inštalácia sa nepodarila: "+ex.Message);}
        finally{installingUpdate=false;if(!closing)UpdateStateChanged?.Invoke();}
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
    static async Task<string> DownloadVerified(WolfRelease release,string target,IProgress<int>? progress=null)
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
        // Re-use a download from an earlier session only after re-verifying against the
        // current release checksum. The checksum, not a local marker file, is authoritative.
        if(File.Exists(target)){
            try{
                using var existing=File.OpenRead(target);
                if(existing.Length>0&&existing.Length<=250L*1024*1024&&CryptographicOperations.FixedTimeEquals(await SHA256.HashDataAsync(existing),expected))
                    return Convert.ToHexString(expected);
            }catch(IOException){}catch(UnauthorizedAccessException){}
        }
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
                var buffer=new byte[81920];long total=0;int got,last=-1;long? size=response.Content.Headers.ContentLength;
                while((got=await stream.ReadAsync(buffer.AsMemory(),timeout.Token))>0){total+=got;if(total>limit)throw new IOException("Súbor je príliš veľký.");hash.AppendData(buffer,0,got);await output.WriteAsync(buffer.AsMemory(0,got),timeout.Token);if(size>0){int pct=(int)Math.Min(99,total*100/size.Value);if(pct!=last){last=pct;progress?.Report(pct);}}}
            }
            if(!CryptographicOperations.FixedTimeEquals(hash.GetHashAndReset(),expected))throw new IOException("SHA-256 nesúhlasí. Súbor nebol uložený.");
            File.Move(temp,target,true);
            return Convert.ToHexString(expected);
        }
        finally{if(File.Exists(temp))File.Delete(temp);}
    }
}
