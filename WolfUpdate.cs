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

namespace WolfBrowser;

internal sealed partial class Browser
{
    static readonly Version InstalledVersion=new(1,5,0);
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
        request.Headers.UserAgent.ParseAdd("WOLF-Browser/1.5.0");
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
            if(release==null){if(manual)MessageBox.Show(this,"Používaš aktuálnu verziu 1.5.0.","WOLF Update");return;}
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
        var d=Dialog("WOLF Update",620,390);
        var s=new StackPanel{Margin=new Thickness(25)};d.Content=new ScrollViewer{Content=s,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        var heading=Detail("Je dostupná aktualizácia",24);heading.Foreground=Green;s.Children.Add(heading);
        s.Children.Add(Detail($"Tvoja verzia: {InstalledVersion}\nNová verzia: {release.Version}"));
        s.Children.Add(Detail("Stiahne sa oficiálny inštalátor z GitHub Releases a porovná sa jeho SHA-256. Kontrolný súčet nie je digitálny podpis vydavateľa. WOLF nebude automaticky spúšťať nepodpísaný inštalátor. Pred inštaláciou zavri všetky okná prehliadača.",13));
        var msg=Detail("",12);msg.Foreground=Muted;
        var download=ActionButton("Stiahnuť a overiť EXE",()=>{},260);s.Children.Add(download);
        download.Click+=async (_,_)=>{
            var picker=new SaveFileDialog{FileName=release.FileName,Filter="Inštalátor (*.exe)|*.exe",AddExtension=true,OverwritePrompt=true};
            if(picker.ShowDialog(d)!=true)return;
            download.IsEnabled=false;msg.Text="Sťahujem a overujem súbor…";
            try{await DownloadVerified(release,picker.FileName);if(d.IsVisible)msg.Text="SHA-256 súhlasí. Súbor je uložený. Zavri WOLF Browser a nainštaluj novú verziu, iba ak dôveruješ vydavateľovi.\n"+picker.FileName;}
            catch(Exception ex){if(d.IsVisible)msg.Text="Sťahovanie zlyhalo: "+ex.Message;}
            finally{download.IsEnabled=true;}
        };
        s.Children.Add(ActionButton("Otvoriť vydanie na GitHube",()=>{try{Process.Start(new ProcessStartInfo(ReleaseRoot+"/tag/"+release.Tag){UseShellExecute=true});}catch(Exception ex){msg.Text=ex.Message;}}));
        s.Children.Add(msg);d.ShowDialog();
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
