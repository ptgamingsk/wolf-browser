using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

internal static partial class Program
{
    static bool ProcessesClosed(params string[] names)
    {
        try {
            foreach(var name in names)
                foreach(var p in Process.GetProcessesByName(name))
                    using(p){if(!p.HasExited)return false;}
            return true;
        }catch{return false;}
    }
    static bool BrowserClosed()=>ProcessesClosed("firefox","wolf-google");
    static bool SetupClosed()=>ProcessesClosed("wolf-apply","wolf-rollback","WOLF-Browser-Setup-x64","verified-setup","wolf-apply.tmp","wolf-rollback.tmp");
    static void WriteDurableFlag(string path,byte[] content)
    {
        var temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try {
            using(var f=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                f.Write(content);f.Flush(true);
            }
            File.Move(temp,path,false);
        }finally{if(File.Exists(temp))File.Delete(temp);}
    }
    static string ReadInstalled(string dest)
    {
        var path=Path.Combine(dest,"wolf-update-version.txt");
        if(!File.Exists(path)||new FileInfo(path).Length>32||(File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)
            throw new InvalidDataException("Invalid installation marker");
        var v=File.ReadAllText(path).Trim();
        if(!ValidUpdateVersion(v))throw new InvalidDataException("Invalid version");
        return v;
    }
    static async Task RunChecked(ProcessStartInfo info,TimeSpan limit,CancellationToken ct)
    {
        using var p=Process.Start(info)??throw new IOException("Process failed to start");
        using var deadline=CancellationTokenSource.CreateLinkedTokenSource(ct);
        deadline.CancelAfter(limit);
        // Never kill Setup on timeout; leave transaction unresolved.
        await p.WaitForExitAsync(deadline.Token);
        if(p.ExitCode!=0)throw new IOException("Process exited with "+p.ExitCode);
    }
    static async Task ApplyPackage(string path,NativeRelease release,string dest,CancellationToken ct)
    {
        if(!BrowserClosed()||!SetupClosed())throw new IOException("Browser or installer still active");
        using var locked=await OpenVerified(new PendingNativeUpdate(path,release),ct);
        var start=new ProcessStartInfo(path){UseShellExecute=false,CreateNoWindow=true};
        foreach(var arg in new[]{"/VERYSILENT","/SUPPRESSMSGBOXES","/NORESTART","/WOLFAUTO=1","/LANG=slovak","/DIR="+dest,"/TASKS="})
            start.ArgumentList.Add(arg);
        await RunChecked(start,TimeSpan.FromMinutes(3),ct);
        if(ReadInstalled(dest)!=release.Version)throw new InvalidDataException("Installed version mismatch");
    }
    static async Task CheckHealth(string dest,string work,CancellationToken ct)
    {
        var dir=Path.Combine(work,"health-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);
        var shot=Path.Combine(dir,"health.png");
        var start=new ProcessStartInfo(Path.Combine(dest,"firefox.exe")){UseShellExecute=false,CreateNoWindow=true};
        foreach(var arg in new[]{"-headless","-no-remote","-profile",dir,"-screenshot",shot,"about:blank"})start.ArgumentList.Add(arg);
        await RunChecked(start,TimeSpan.FromSeconds(90),ct);
        if(!File.Exists(shot)||new FileInfo(shot).Length==0)throw new IOException("Health check failed");
    }
    // Only the disposable CI harness can call this execution candidate.
    static async Task<int> ExecutePlan(string root,string dest,string work,RSA key,bool injectFailure,CancellationToken ct,bool interruptAfterSetup=false)
    {
        using(var wait=CancellationTokenSource.CreateLinkedTokenSource(ct)){
            wait.CancelAfter(TimeSpan.FromHours(12));
            while(!BrowserClosed())await Task.Delay(500,wait.Token);
        }
        using var gate=TryAcquireUpdateLaunchGate(root);
        if(gate==null||!BrowserClosed()||!SetupClosed())return 12;
        using var check=TryAcquireNativeCheckGate(root);if(check==null)return 12;
        if(!BrowserClosed()||!SetupClosed())return 12;
        var current=ReadInstalled(dest);
        var startedAt=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        using var plan=await PreparePlan(root,key,current,startedAt,ct);
        var notice=Path.Combine(root,"wolf-update-notice.txt");
        var journal=Path.Combine(root,"wolf-update-transaction.json");
        if(File.Exists(notice))throw new IOException("Unconsumed notice");
        Directory.CreateDirectory(work);
        var upgrade=Path.Combine(work,"wolf-apply.exe");var rollback=Path.Combine(work,"wolf-rollback.exe");
        await plan.CopyPackage(false,upgrade,ct);await plan.CopyPackage(true,rollback,ct);
        using var upLock=await OpenVerified(new PendingNativeUpdate(upgrade,plan.Upgrade),ct);
        using var backLock=await OpenVerified(new PendingNativeUpdate(rollback,plan.Rollback),ct);
        WriteDurableFlag(journal,JsonSerializer.SerializeToUtf8Bytes(new{schema=1,channel="native-transaction",from=current,to=plan.Upgrade.Version,startedAt}));
        Console.WriteLine("Installing "+plan.Upgrade.Version);
        // Failed setup itself requires manual recovery until installer subprocess
        // coordination is proven. Only a completed setup with a health failure rolls back.
        await ApplyPackage(upgrade,plan.Upgrade,dest,ct);
        if(interruptAfterSetup)return 22; // CI fixture only; keep the journal.
        try {
            if(injectFailure)throw new InvalidDataException("Injected CI health failure");
            await CheckHealth(dest,work,ct);
        }catch(Exception e){
            Console.WriteLine("Health failed: "+e.GetType().Name);
            if(ct.IsCancellationRequested||e is OperationCanceledException||!BrowserClosed()||!SetupClosed())throw;
            Console.WriteLine("Restoring "+plan.Rollback.Version);
            await ApplyPackage(rollback,plan.Rollback,dest,ct);
            await CheckHealth(dest,work,ct);
            File.Delete(journal);return 20;
        }
        WriteDurableFlag(notice,Encoding.UTF8.GetBytes(plan.Upgrade.Version));
        File.Delete(journal);
        Console.WriteLine("Verified update complete");return 0;
    }
    static async Task<int> RunCiApplyTest()
    {
        if(Environment.GetEnvironmentVariable("GITHUB_ACTIONS")!="true"||Environment.GetEnvironmentVariable("RUNNER_OS")!="Windows")return 2;
        var temp=Environment.GetEnvironmentVariable("RUNNER_TEMP")??throw new IOException("Missing runner path");
        var root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PTGamingSK","WOLF Reborn Lab");
        var dest=Path.Combine(temp,"wolf-upgrade-fixture");
        if(ReadInstalled(dest)!="0.4.8")throw new InvalidDataException("Wrong initial fixture");
        var stage=NativeStageDirectory(root,"0.4.8");var back=Path.Combine(stage,"Rollback");
        if(File.Exists(PendingReceipt(stage)))throw new IOException("Unexpected staging receipt");
        Directory.CreateDirectory(back);
        using var key=RSA.Create(3072);
        using var ct=new CancellationTokenSource(TimeSpan.FromMinutes(28));
        var now=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        async Task StageFixture(string source,string dir,string version,string channel)
        {
            using var file=File.OpenRead(source);
            var size=file.Length;var digest=Convert.ToHexString(await SHA256.HashDataAsync(file,ct.Token)).ToLowerInvariant();file.Position=0;
            var payload=JsonSerializer.SerializeToUtf8Bytes(new{schema=1,product="WOLF Browser",channel,architecture="win-x64",version,issuedAt=now-1000,expiresAt=now+3600000,size,sha256=digest,url=NativeReleaseRoot+"download/v"+version+"/WOLF-Browser-Setup-x64.exe"});
            var sig=key.SignData(payload,HashAlgorithmName.SHA256,RSASignaturePadding.Pss);
            var envelope=JsonSerializer.SerializeToUtf8Bytes(new{payload=Convert.ToBase64String(payload),signature=Convert.ToBase64String(sig)});
            var release=VerifyNativeManifest(envelope,key,"0.0.0",now,channel)!;
            var path=await StageNative(file,release,dir,ct.Token);WritePendingReceipt(dir,path,envelope);
        }
        await StageFixture(Path.Combine(temp,"wolf-controller-packages","0.4.8.exe"),back,"0.4.8","recovery");
        await StageFixture(Path.Combine(temp,"wolf-controller-packages","0.4.9.exe"),stage,"0.4.9","experimental");
        var prefs=Path.Combine(root,"Profile-PTGamingSK","prefs.js");
        var sentinel=Path.Combine(root,"Profile-PTGamingSK","wolf-test-preserve.txt");
        var original=SHA256.HashData(File.ReadAllBytes(prefs));
        if(await ExecutePlan(root,dest,Path.Combine(temp,"wolf-native-fail"),key,true,ct.Token)!=20||
            ReadInstalled(dest)!="0.4.8"||UpdateRecoveryRequired(root)||File.Exists(Path.Combine(root,"wolf-update-notice.txt")))return 1;
        if(!original.SequenceEqual(SHA256.HashData(File.ReadAllBytes(prefs)))||File.ReadAllText(sentinel).Trim()!="synthetic profile data")return 1;
        // Simulate process interruption after Setup, before health and commit.
        if(await ExecutePlan(root,dest,Path.Combine(temp,"wolf-native-interrupt"),key,false,ct.Token,true)!=22||
            !UpdateRecoveryRequired(root)||ReadInstalled(dest)!="0.4.9")return 1;
        if(await RecoverTransaction(root,dest,Path.Combine(temp,"wolf-native-recover"),key,ct.Token)!=21||
            UpdateRecoveryRequired(root)||ReadInstalled(dest)!="0.4.8"||File.Exists(Path.Combine(root,"wolf-update-notice.txt")))return 1;
        if(!original.SequenceEqual(SHA256.HashData(File.ReadAllBytes(prefs)))||File.ReadAllText(sentinel).Trim()!="synthetic profile data")return 1;
        if(await ExecutePlan(root,dest,Path.Combine(temp,"wolf-native-ok"),key,false,ct.Token)!=0||ReadInstalled(dest)!="0.4.9"||UpdateRecoveryRequired(root))return 1;
        if(!original.SequenceEqual(SHA256.HashData(File.ReadAllBytes(prefs)))||File.ReadAllText(sentinel).Trim()!="synthetic profile data")return 1;
        if(!ConsumeUpdateNotice(root,"0.4.9")||ConsumeUpdateNotice(root,"0.4.9"))return 1;
        // Second independent update: no reset of the profile or first-stage directory.
        var secondStage=NativeStageDirectory(root,"0.4.9");
        var secondBack=Path.Combine(secondStage,"Rollback");Directory.CreateDirectory(secondBack);
        await StageFixture(Path.Combine(temp,"wolf-controller-packages","0.4.9.exe"),secondBack,"0.4.9","recovery");
        await StageFixture(Path.Combine(temp,"wolf-controller-packages","0.4.10.exe"),secondStage,"0.4.10","experimental");
        var browserProfile=Path.Combine(temp,"wolf-auto-open-profile");Directory.CreateDirectory(browserProfile);
        var start=new ProcessStartInfo(Path.Combine(dest,"firefox.exe")){UseShellExecute=false,CreateNoWindow=true};
        foreach(var arg in new[]{"-headless","-no-remote","-profile",browserProfile,"about:blank"})start.ArgumentList.Add(arg);
        using var browser=Process.Start(start)??throw new IOException("Fixture browser did not start");
        Task<int>? update=null;
        try{
            await Task.Delay(3000,ct.Token);
            if(browser.HasExited)return 1;
            update=ExecutePlan(root,dest,Path.Combine(temp,"wolf-native-second"),key,false,ct.Token);
            await Task.Delay(3000,ct.Token);
            if(update.IsCompleted||ReadInstalled(dest)!="0.4.9"||UpdateRecoveryRequired(root))return 1;
        }finally{
            // Disposable CI browser only; the updater itself never kills the browser.
            if(!browser.HasExited){browser.Kill(true);await browser.WaitForExitAsync(ct.Token);}
        }
        if(update==null||await update!=0||ReadInstalled(dest)!="0.4.10"||UpdateRecoveryRequired(root))return 1;
        if(!original.SequenceEqual(SHA256.HashData(File.ReadAllBytes(prefs)))||File.ReadAllText(sentinel).Trim()!="synthetic profile data")return 1;
        if(!ConsumeUpdateNotice(root,"0.4.10")||ConsumeUpdateNotice(root,"0.4.10"))return 1;
        Console.WriteLine("Real deferred consecutive installs, rollback, profile preservation and notices passed");return 0;
    }
}
