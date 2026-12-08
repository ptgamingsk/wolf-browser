using System.Diagnostics;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows.Forms;

internal static partial class Program
{
    // Owner-provided public verification key. Private key stays offline.
    // Never trust a key downloaded alongside a manifest.
    // Automatic checking and verified staging are enabled by default.
    // Unattended installation is enabled in this candidate; signatures and interlocks remain mandatory.
    static readonly bool NativeUpdateActivationApproved=true;
    static readonly bool NativeAutoInstallApproved=true;
    const string NativeUpdatePublicKeyPem=@"-----BEGIN PUBLIC KEY-----
MIIBojANBgkqhkiG9w0BAQEFAAOCAY8AMIIBigKCAYEAxANVjj5IHSaijtdoj3L6
SAcoVKrUq+Y1P7mfGJ7D9P8r8oCSQeYes8IF6qEb39HHzouu5or4UbMmp8Un70zT
nU6xB1xzysenjiXKgNBsH30VYp9FcsBpPPZ6O4zUYvCmZUWyYE3OkcOstkiZwVEj
7ETqnjxVDfKCskF4Y5iBRDJ9j41BFMyTyCgwo+PF0IzX2wiPqS8fKB9pINAH/Z0O
8nYyTRtsy1zoCDcdbwxor1Egcw5yDffqlUGH0AXUW0SsrRQY2qBndti7M6/+eUdK
zvLAU1vwvQ3M5smPXATFVrqafvdQP7Pl4EzgPae9hpKjUacvyAk3T0y/H0KVtosX
4rPApeWApVoednPaUc1Pn9EsUTQOOXzB6mzeBx5BYBGoLs6CpzfY7CV7/tx+Izf4
kVxawQ+NJa/2dT+NiWxhlf4VRNFNbHpr4BdlX3ZY/MlytF5ss2YI/wIZ207Fyo6m
bsZA8YmUX/NUdIsW6RIKSOStZIoFT14oDqQyXKkUSuFDAgMBAAE=
-----END PUBLIC KEY-----";
    const string NativeReleaseRoot="https://github.com/ptgamingsk/wolf-browser/releases/";
    const string NativeManifestUrl=NativeReleaseRoot+"download/wolf-native-channel/wolf-update-native.json";
    const long NativeMaxSetup=1024L*1024*1024;
    sealed record NativeRelease(string Version,long Size,string Sha256,string Url);
    static bool ValidUpdateVersion(string? v)=>v!=null&&Regex.IsMatch(v,@"^(0|[1-9]\d{0,5})\.(0|[1-9]\d{0,5})\.(0|[1-9]\d{0,5})$");
    static string? InstalledUpdateVersion()
    {
        try {
            var p=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"..","wolf-update-version.txt"));
            if(!File.Exists(p)||new FileInfo(p).Length>32||(File.GetAttributes(p)&FileAttributes.ReparsePoint)!=0)return null;
            var v=File.ReadAllText(p).Trim();
            return ValidUpdateVersion(v)?v:null;
        }catch{return null;}
    }
    static bool NativeUpdateEnabled(string root)
    {
        if(!NativeUpdateActivationApproved||NativeUpdatePublicKeyPem.Length==0)return false;
        try {
            var p=Path.Combine(root,"wolf-update-enabled.txt");
            if(!Directory.Exists(root)||(File.GetAttributes(root)&FileAttributes.ReparsePoint)!=0)return false;
            try{File.GetAttributes(p);}catch(FileNotFoundException){return true;}
            return File.Exists(p)&&new FileInfo(p).Length<=8&&(File.GetAttributes(p)&FileAttributes.ReparsePoint)==0&&File.ReadAllText(p).Trim()=="1";
        }catch{return false;}
    }
    static void StartNativeUpdateCheck(string root)
    {
        if(!NativeUpdateEnabled(root))return;
        try {
            var exe=Environment.ProcessPath;
            if(exe==null)return;
            using var worker=Process.Start(new ProcessStartInfo(exe){UseShellExecute=false,CreateNoWindow=true,
                ArgumentList={"--native-update-check"}});
        }catch{} // Browser launch remains independent of network and updater failures.
    }
    // The independently installed controller lives outside the replaceable browser.
    // Do not download or execute arbitrary controller paths from release metadata.
    static bool StartExternalUpdateController(string root,bool recover)
    {
        if(!NativeAutoInstallApproved||!NativeUpdateEnabled(root))return false;
        try {
            var dir=Path.Combine(root,"UpdateController");
            var exe=Path.Combine(dir,"wolf-update-controller.exe");
            if(!File.Exists(exe)||(File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0||
               (File.GetAttributes(exe)&FileAttributes.ReparsePoint)!=0)return false;
            // Run from a disposable single-file copy so Setup can replace
            // the installed controller, including during rollback.
            var workers=Path.Combine(root,"UpdateWorkers");Directory.CreateDirectory(workers);
            if((File.GetAttributes(workers)&FileAttributes.ReparsePoint)!=0)return false;
            var instance=Path.Combine(workers,"worker-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(instance);
            var copy=Path.Combine(instance,"wolf-update-controller.exe");
            File.Copy(exe,copy,false);
            using var worker=Process.Start(new ProcessStartInfo(copy){UseShellExecute=false,CreateNoWindow=true,
                WorkingDirectory=instance,ArgumentList={recover?"--recover":"--apply"}});
            return worker!=null;
        }catch{return false;}
    }
    static bool ExactUpdateFields(JsonElement e,params string[] fields)
    {
        if(e.ValueKind!=JsonValueKind.Object)return false;
        var names=e.EnumerateObject().Select(x=>x.Name).ToArray();
        return names.Length==fields.Length&&names.Distinct(StringComparer.Ordinal).Count()==fields.Length&&fields.All(x=>names.Contains(x,StringComparer.Ordinal));
    }
    static NativeRelease? VerifyNativeManifest(byte[] input,RSA publicKey,string current,long now,string channel="experimental")
    {
        if(input.Length>32768||!ValidUpdateVersion(current)||publicKey.KeySize<3072||(channel!="experimental"&&channel!="recovery"))throw new InvalidDataException("Invalid update metadata");
        using var outer=JsonDocument.Parse(input);
        var e=outer.RootElement;
        if(!ExactUpdateFields(e,"payload","signature"))throw new InvalidDataException("Invalid envelope");
        var payload=Convert.FromBase64String(e.GetProperty("payload").GetString()!);
        var sig=Convert.FromBase64String(e.GetProperty("signature").GetString()!);
        if(payload.Length>16384||sig.Length!=publicKey.KeySize/8||
            !publicKey.VerifyData(payload,sig,HashAlgorithmName.SHA256,RSASignaturePadding.Pss))
            throw new CryptographicException("Invalid update signature");
        using var doc=JsonDocument.Parse(payload);
        var m=doc.RootElement;
        if(!ExactUpdateFields(m,"schema","product","channel","architecture","version","issuedAt","expiresAt","size","sha256","url")||
            m.GetProperty("schema").GetInt32()!=1||Field(m,"product")!="WOLF Browser"||
            Field(m,"channel")!=channel||Field(m,"architecture")!="win-x64")
            throw new InvalidDataException("Invalid update identity");
        var v=Field(m,"version");
        var issued=m.GetProperty("issuedAt").GetInt64();var expires=m.GetProperty("expiresAt").GetInt64();
        var size=m.GetProperty("size").GetInt64();var hash=Field(m,"sha256");var url=Field(m,"url");
        if(!ValidUpdateVersion(v)||issued<0||issued>now+300000||expires<=now||expires<=issued||expires-issued>(channel=="recovery"?31536000000L:604800000L)||
            size<1||size>NativeMaxSetup||!Regex.IsMatch(hash,@"^[a-f0-9]{64}$")||
            url!=NativeReleaseRoot+"download/v"+v+"/WOLF-Browser-Setup-x64.exe")throw new InvalidDataException("Invalid update fields");
        return Version.Parse(v)>Version.Parse(current)?new NativeRelease(v,size,hash,url):null;
    }
    static bool AllowedNativeUri(Uri u)=>u.Scheme=="https"&&u.IsDefaultPort&&u.UserInfo.Length==0&&u.Fragment.Length==0&&
        ((u.Host=="github.com"&&u.AbsolutePath.StartsWith("/ptgamingsk/wolf-browser/releases/",StringComparison.Ordinal))||
        u.Host=="release-assets.githubusercontent.com"||u.Host=="objects.githubusercontent.com");
    static async Task<HttpResponseMessage> NativeGet(HttpClient http,string url,CancellationToken ct)
    {
        var uri=new Uri(url);
        for(int i=0;i<5;i++){
            if(!AllowedNativeUri(uri))throw new InvalidDataException("Unsafe update origin");
            var res=await http.GetAsync(uri,HttpCompletionOption.ResponseHeadersRead,ct);
            if((int)res.StatusCode is 301 or 302 or 303 or 307 or 308){
                using(res){uri=new Uri(uri,res.Headers.Location??throw new InvalidDataException("Missing redirect"));}
                continue;
            }
            if(!res.IsSuccessStatusCode){res.Dispose();throw new HttpRequestException("Update download failed");}
            return res;
        }
        throw new InvalidDataException("Too many redirects");
    }
    static async Task<byte[]> NativeBounded(Stream input,int max,CancellationToken ct)
    {
        using var output=new MemoryStream();
        var buf=new byte[8192];
        while(true){var n=await input.ReadAsync(buf,ct);if(n==0)break;if(output.Length+n>max)throw new InvalidDataException("Metadata too large");output.Write(buf,0,n);}
        return output.ToArray();
    }
    static async Task<string> StageNative(Stream input,NativeRelease release,string dir,CancellationToken ct,Action<int>? progress=null)
    {
        Directory.CreateDirectory(dir);
        if((File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0)throw new IOException("Unsafe staging directory");
        var path=Path.Combine(dir,"wolf-"+release.Version+"-"+Guid.NewGuid().ToString("N")+".pending");
        bool created=false,ok=false;
        try{
            await using(var file=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None,65536,true)){
                created=true;using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                var buf=new byte[65536];long size=0;int last=0;
                progress?.Invoke(0);
                while(true){var n=await input.ReadAsync(buf,ct);if(n==0)break;size+=n;if(size>release.Size)throw new InvalidDataException("Installer size mismatch");
                    hash.AppendData(buf,0,n);await file.WriteAsync(buf.AsMemory(0,n),ct);
                    int percent=(int)Math.Min(99,size*100/release.Size);
                    if(percent!=last){last=percent;progress?.Invoke(percent);}}
                if(size!=release.Size||Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant()!=release.Sha256)throw new InvalidDataException("Installer integrity mismatch");
                file.Flush(true);
            }
            ok=true;progress?.Invoke(100);return path;
        }finally{if(created&&!ok)try{File.Delete(path);}catch{}}
    }
    // A recovery authorization is signed separately and valid only for the
    // exact installed version. It is never accepted as an upgrade manifest.
    static async Task<PendingNativeUpdate> EnsureNativeRollback(string dir,RSA key,string current,long now,
        Func<string,CancellationToken,Task<byte[]>> manifest,
        Func<NativeRelease,string,CancellationToken,Task<string>> stage,CancellationToken ct)
    {
        if(!ValidUpdateVersion(current)||current=="0.0.0")throw new InvalidDataException("Invalid rollback version");
        if((File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0)throw new IOException("Unsafe staging directory");
        var backup=Path.Combine(dir,"Rollback");
        Directory.CreateDirectory(backup);
        if((File.GetAttributes(backup)&FileAttributes.ReparsePoint)!=0)throw new IOException("Unsafe recovery directory");
        if(File.Exists(PendingReceipt(backup))){
            var existing=await ReadPendingReceipt(backup,key,"0.0.0",now,ct,"recovery");
            if(existing==null||existing.Release.Version!=current)throw new InvalidDataException("Recovery version mismatch");
            return existing;
        }
        if(Directory.EnumerateFiles(backup,"*.pending").Any())throw new IOException("Unreviewed recovery files");
        var envelope=await manifest(NativeReleaseRoot+"download/v"+current+"/wolf-recovery-native.json",ct);
        var release=VerifyNativeManifest(envelope,key,"0.0.0",now,"recovery");
        if(release==null||release.Version!=current)throw new InvalidDataException("Recovery authorization mismatch");
        var staged=await stage(release,backup,ct);
        try{WritePendingReceipt(backup,staged,envelope);}catch{File.Delete(staged);throw;}
        return await ReadPendingReceipt(backup,key,"0.0.0",now,ct,"recovery")
            ??throw new InvalidDataException("Recovery receipt missing");
    }
    static async Task<int> NativeUpdateCheck(string root,Action<string,int,string>? status=null)
    {
        void Report(string state,int percent=-1,string version=""){try{status?.Invoke(state,percent,version);}catch{}}
        int Finish(string state,int code,string version=""){Report(state,-1,version);return code;}
        if(!NativeUpdateEnabled(root))return Finish("disabled",0);
        var current=InstalledUpdateVersion();if(current==null)return Finish("error",2);
        try{
            if(UpdateRecoveryRequired(root))return Finish("blocked",2);
            using var gate=TryAcquireNativeCheckGate(root);if(gate==null)return Finish("busy",0);
            if(UpdateRecoveryRequired(root))return Finish("blocked",2);
            if(NativeControllerRunning())return Finish("busy",0);
            Report("checking");
            CleanNativeWorkerCopies(root);
            var dir=NativeStageDirectory(root,current);
            using var key=RSA.Create();key.ImportFromPem(NativeUpdatePublicKeyPem);
            using var ct=new CancellationTokenSource(TimeSpan.FromMinutes(10));
            using var http=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false}){Timeout=TimeSpan.FromSeconds(30)};
            async Task<byte[]> Manifest(string url,CancellationToken token){
                using var response=await NativeGet(http,url,token);
                return await NativeBounded(await response.Content.ReadAsStreamAsync(token),32768,token);
            }
            async Task<string> Stage(NativeRelease release,string target,CancellationToken token){
                var phase=target==dir?"download":"recovery";
                Report(phase,0,release.Version);
                using var response=await NativeGet(http,release.Url,token);
                return await StageNative(await response.Content.ReadAsStreamAsync(token),release,target,token,p=>Report(phase,p,release.Version));
            }
            var now=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            // The updater never hands off a package until it has verified both
            // an upgrade and the owner-authorized recovery for this version.
            if(File.Exists(PendingReceipt(dir))){
                try {
                    var existing=await ReadPendingReceipt(dir,key,current,now,ct.Token);
                    if(existing==null)throw new InvalidDataException("Missing receipt");
                    if(NativeUpdatePreviouslyFailed(root,existing.Release.Version))return Finish("blocked",0,existing.Release.Version);
                    await EnsureNativeRollback(dir,key,current,now,Manifest,Stage,ct.Token);
                    if(UpdateRecoveryRequired(root))return Finish("blocked",2);
                    return StartExternalUpdateController(root,false)?Finish("ready",0,existing.Release.Version):Finish("error",2);
                }catch(InvalidDataException){if(!ClearNativeStage(root,dir))return Finish("error",2);}
                catch(CryptographicException){if(!ClearNativeStage(root,dir))return Finish("error",2);}
            }
            if(Directory.EnumerateFiles(dir,"*.pending").Any()&&!ClearNativeStage(root,dir))return Finish("error",2);
            var bytes=await Manifest(NativeManifestUrl,ct.Token);
            var release=VerifyNativeManifest(bytes,key,current,DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
            if(release==null)return Finish("current",0,current);
            if(NativeUpdatePreviouslyFailed(root,release.Version))return Finish("blocked",0,release.Version);
            await EnsureNativeRollback(dir,key,current,now,Manifest,Stage,ct.Token);
            var staged=await Stage(release,dir,ct.Token);
            try{WritePendingReceipt(dir,staged,bytes);}catch{File.Delete(staged);throw;}
            Report("verifying");
            if(await ReadPendingReceipt(dir,key,current,DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),ct.Token)==null)return Finish("error",2);
            if(UpdateRecoveryRequired(root))return Finish("blocked",2);
            return StartExternalUpdateController(root,false)?Finish("ready",0,release.Version):Finish("error",2);
        }catch{return Finish("error",2);}
    }
    static async Task<bool> RollbackProvisionSelfTest(string root,RSA key,long now)
    {
        var dir=Path.Combine(root,"rollback-provision");Directory.CreateDirectory(dir);
        var data=Encoding.UTF8.GetBytes("synthetic recovery package");
        byte[] Envelope(string channel,string version,long expires){
            var payload=JsonSerializer.SerializeToUtf8Bytes(new{schema=1,product="WOLF Browser",channel,architecture="win-x64",
                version,issuedAt=now-1000,expiresAt=expires,size=data.Length,
                sha256=Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant(),
                url=NativeReleaseRoot+"download/v"+version+"/WOLF-Browser-Setup-x64.exe"});
            return JsonSerializer.SerializeToUtf8Bytes(new{payload=Convert.ToBase64String(payload),
                signature=Convert.ToBase64String(key.SignData(payload,HashAlgorithmName.SHA256,RSASignaturePadding.Pss))});
        }
        var good=Envelope("recovery","0.4.1",now+86400000L*180);
        var manifestCalls=0;var stageCalls=0;
        Task<byte[]> Manifest(string url,CancellationToken ct){
            if(url!=NativeReleaseRoot+"download/v0.4.1/wolf-recovery-native.json")throw new InvalidDataException("Unexpected recovery origin");
            manifestCalls++;return Task.FromResult(good);
        }
        Task<string> Stage(NativeRelease release,string target,CancellationToken ct){
            stageCalls++;return StageNative(new MemoryStream(data),release,target,ct);
        }
        async Task<bool> Reject(byte[] invalid,string name){
            var test=Path.Combine(dir,name);Directory.CreateDirectory(test);
            try{await EnsureNativeRollback(test,key,"0.4.1",now,(_,_)=>Task.FromResult(invalid),Stage,CancellationToken.None);return false;}
            catch(InvalidDataException){return !File.Exists(PendingReceipt(Path.Combine(test,"Rollback")));}
        }
        if(!await Reject(Envelope("experimental","0.4.1",now+60000),"upgrade-not-recovery"))return false;
        if(!await Reject(Envelope("recovery","0.4.2",now+60000),"wrong-version"))return false;
        if(!await Reject(Envelope("recovery","0.4.1",now-1),"expired"))return false;
        if(!await Reject(Envelope("recovery","0.4.1",now+86400000L*366),"too-long"))return false;
        if(stageCalls!=0)return false;
        try{VerifyNativeManifest(good,key,"0.4.0",now);return false;}catch(InvalidDataException){}
        var first=await EnsureNativeRollback(dir,key,"0.4.1",now,Manifest,Stage,CancellationToken.None);
        var second=await EnsureNativeRollback(dir,key,"0.4.1",now,Manifest,Stage,CancellationToken.None);
        if(first.Path!=second.Path||manifestCalls!=1||stageCalls!=1)return false;
        File.WriteAllText(first.Path,"tampered");
        try{await EnsureNativeRollback(dir,key,"0.4.1",now,Manifest,Stage,CancellationToken.None);return false;}
        catch(InvalidDataException){return manifestCalls==1&&stageCalls==1;}
    }
    static bool ConsumeUpdateNotice(string root,string? installed)
    {
        if(!ValidUpdateVersion(installed))return false;
        var p=Path.Combine(root,"wolf-update-notice.txt");var consumed=p+"."+Guid.NewGuid().ToString("N")+".consumed";
        try{
            if(!File.Exists(p)||new FileInfo(p).Length>32||(File.GetAttributes(p)&FileAttributes.ReparsePoint)!=0)return false;
            File.Move(p,consumed);
            return File.ReadAllText(consumed).Trim()==installed;
        }catch{return false;}finally{try{File.Delete(consumed);}catch{}}
    }
    static void ShowUpdateNotice(string root)
    {
        var installed=InstalledUpdateVersion();
        if(!ConsumeUpdateNotice(root,installed))return;
        try{MessageBox.Show("WOLF Browser bol aktualizovaný\n\nVerzia "+installed+"\nPTGamingSK","WOLF Update",MessageBoxButtons.OK,MessageBoxIcon.Information);}catch{}
    }
    static async Task<bool> NativeUpdateSelfTest()
    {
        var root=Path.Combine(Path.GetTempPath(),"wolf-native-test-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
        try{
            using var pinned=RSA.Create();pinned.ImportFromPem(NativeUpdatePublicKeyPem);
            if(pinned.KeySize!=3072||Convert.ToHexString(SHA256.HashData(pinned.ExportSubjectPublicKeyInfo())).ToLowerInvariant()!="d28362d3ee8549b353bf087dcfef0b3e28e78cb5fdff661f1bff0e24fc4cfb34")return false;
            using var key=RSA.Create(3072);
            var bytes=Encoding.UTF8.GetBytes("synthetic setup, never executable");
            long now=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            var payload=JsonSerializer.SerializeToUtf8Bytes(new{schema=1,product="WOLF Browser",channel="experimental",architecture="win-x64",version="0.3.1",issuedAt=now-1000,expiresAt=now+60000,size=bytes.Length,sha256=Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant(),url=NativeReleaseRoot+"download/v0.3.1/WOLF-Browser-Setup-x64.exe"});
            var sig=key.SignData(payload,HashAlgorithmName.SHA256,RSASignaturePadding.Pss);
            byte[] Envelope(byte[] signature)=>JsonSerializer.SerializeToUtf8Bytes(new{payload=Convert.ToBase64String(payload),signature=Convert.ToBase64String(signature)});
            var envelope=Envelope(sig);
            var release=VerifyNativeManifest(envelope,key,"0.3.0",now);
            if(release==null||VerifyNativeManifest(envelope,key,"0.3.1",now)!=null)return false;
            if(!await HandoffSelfTest(root,key,envelope,release,bytes,now))return false;
            if(!await RollbackProvisionSelfTest(root,key,now))return false;
            sig[0]^=1;try{VerifyNativeManifest(Envelope(sig),key,"0.3.0",now);return false;}catch(CryptographicException){}
            var progress=new List<int>();
            var path=await StageNative(new MemoryStream(bytes),release,root,CancellationToken.None,progress.Add);
            if(!File.ReadAllBytes(path).SequenceEqual(bytes)||!progress.SequenceEqual(new[]{0,99,100}))return false;
            var badProgress=new List<int>();
            try{await StageNative(new MemoryStream(new byte[bytes.Length]),release,root,CancellationToken.None,badProgress.Add);return false;}catch(InvalidDataException){}
            if(badProgress.Contains(100))return false;
            try{await StageNative(new MemoryStream(new byte[bytes.Length]),release,root,CancellationToken.None);return false;}catch(InvalidDataException){}
            if(Directory.GetFiles(root,"*.pending").Length!=1)return false;
            File.WriteAllText(Path.Combine(root,"wolf-update-notice.txt"),"0.3.1");
            if(!ConsumeUpdateNotice(root,"0.3.1")||ConsumeUpdateNotice(root,"0.3.1"))return false;
            File.WriteAllText(Path.Combine(root,"wolf-update-notice.txt"),"0.3.0");
            if(ConsumeUpdateNotice(root,"0.3.1")||!NativeUpdateEnabled(root)||!NativeAutoInstallApproved)return false;
            var marker=Path.Combine(root,"wolf-update-enabled.txt");
            File.WriteAllText(marker,"0");if(NativeUpdateEnabled(root))return false;
            string? disabledState=null;
            if(await NativeUpdateCheck(root,(state,_,_)=>disabledState=state)!=0||disabledState!="disabled")return false;
            File.WriteAllText(marker,"1");if(!NativeUpdateEnabled(root))return false;
            File.WriteAllText(marker,"invalid");if(NativeUpdateEnabled(root))return false;
            return !AllowedNativeUri(new Uri("https://evil.example/"));
        }finally{Directory.Delete(root,true);}
    }
}
