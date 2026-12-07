using System.Security.Cryptography;
using System.Text.Json;

internal static partial class Program
{
    // Never use a path, executable or key supplied by the transaction journal.
    // Recovery requires both exact signed receipts, still within validity.
    static async Task<int> RecoverTransaction(string root,string dest,string work,RSA key,CancellationToken ct)
    {
        using var gate=TryAcquireUpdateLaunchGate(root);
        if(gate==null||!BrowserClosed()||!SetupClosed())return 12;
        using var check=TryAcquireNativeCheckGate(root);if(check==null)return 12;
        if(!BrowserClosed()||!SetupClosed())return 12;
        var journal=Path.Combine(root,"wolf-update-transaction.json");
        if(!UpdateRecoveryRequired(root))return 0;
        if((File.GetAttributes(journal)&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException("Unsafe journal");
        byte[] raw;
        using(var file=new FileStream(journal,FileMode.Open,FileAccess.Read,FileShare.Read))
            raw=await NativeBounded(file,1024,ct);
        using var doc=JsonDocument.Parse(raw);
        var e=doc.RootElement;
        if(!ExactUpdateFields(e,"schema","channel","from","to","startedAt")||
            e.GetProperty("schema").GetInt32()!=1||Field(e,"channel")!="native-transaction")
            throw new InvalidDataException("Unknown journal");
        var from=Field(e,"from");var to=Field(e,"to");
        if(!ValidUpdateVersion(from)||!ValidUpdateVersion(to)||Version.Parse(to)<=Version.Parse(from))
            throw new InvalidDataException("Invalid journal versions");
        // A missing or corrupt marker requires manual recovery. Never guess.
        var installed=ReadInstalled(dest);
        if(installed!=from&&installed!=to)throw new InvalidDataException("Unexpected installed version");
        var stage=NativeStageDirectory(root,from);var back=Path.Combine(stage,"Rollback");
        foreach(var dir in new[]{root,stage,back})
            if((File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException("Unsafe recovery directory");
        var now=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var startedAt=e.GetProperty("startedAt").GetInt64();
        if(startedAt<0||startedAt>now+300000||now-startedAt>31536000000L)throw new InvalidDataException("Invalid transaction time");
        // Forward installer is never executed in recovery. Verify its historical authorization.
        var upgrade=await ReadPendingReceipt(stage,key,from,startedAt,ct)??throw new InvalidDataException("Missing upgrade");
        var rollback=await ReadPendingReceipt(back,key,"0.0.0",now,ct,"recovery")??throw new InvalidDataException("Missing rollback");
        if(upgrade.Release.Version!=to||rollback.Release.Version!=from)throw new InvalidDataException("Journal does not match signed packages");
        using var source=await OpenVerified(rollback,ct);
        Directory.CreateDirectory(work);
        var filePath=Path.Combine(work,"wolf-rollback.exe");
        using(var file=new FileStream(filePath,FileMode.CreateNew,FileAccess.Write,FileShare.None,65536,true)){
            await source.CopyToAsync(file,ct);file.Flush(true);
        }
        using var verified=await OpenVerified(new PendingNativeUpdate(filePath,rollback.Release),ct);
        await ApplyPackage(filePath,rollback.Release,dest,ct);
        await CheckHealth(dest,work,ct);
        // No success notice for a rollback, including a crash between notice and commit.
        var notice=Path.Combine(root,"wolf-update-notice.txt");if(File.Exists(notice))File.Delete(notice);
        File.Delete(journal);
        Console.WriteLine("Interrupted update restored to "+from);return 21;
    }
    static async Task<int> RunGatedController(string command)
    {
        var local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var root=Path.Combine(local,"PTGamingSK","WOLF Reborn Lab");
        // Both explicit activation and local opt-out policy are enforced.
        if(!NativeAutoInstallApproved||!NativeUpdateEnabled(root))return 0;
        var dest=Path.Combine(local,"Programs","PTGamingSK","WOLF Reborn Lab");
        var workers=Path.Combine(root,"UpdateWorkers");
        var instance=Path.GetFullPath(AppContext.BaseDirectory).TrimEnd(Path.DirectorySeparatorChar);
        if(!string.Equals(Path.GetDirectoryName(instance),workers,StringComparison.OrdinalIgnoreCase)||
            !System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(instance),@"^worker-[a-f0-9]{32}$"))return 2;
        foreach(var dir in new[]{root,dest,workers,instance})
            if((File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0)return 2;
        var work=Path.Combine(root,"UpdateLab","run-"+Guid.NewGuid().ToString("N"));
        using var key=RSA.Create();key.ImportFromPem(NativeUpdatePublicKeyPem);
        using var ct=new CancellationTokenSource(TimeSpan.FromHours(13));
        var from=ReadInstalled(dest);
        if(command=="--recover"){
            // The launcher may still be releasing its gate. Never force it closed.
            for(var i=0;i<20;i++){
                var recovered=await RecoverTransaction(root,dest,work,key,ct.Token);
                if(recovered!=12)return recovered;
                await Task.Delay(500,ct.Token);
            }
            return 12;
        }
        var stage=NativeStageDirectory(root,from);
        var pending=await ReadPendingReceipt(stage,key,from,DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),ct.Token);
        if(pending==null||NativeUpdatePreviouslyFailed(root,pending.Release.Version))return 0;
        var result=await ExecutePlan(root,dest,work,key,false,ct.Token);
        if(result==0||result==20){
            using var launch=TryAcquireUpdateLaunchGate(root);
            using var check=TryAcquireNativeCheckGate(root);
            if(launch!=null&&check!=null&&!UpdateRecoveryRequired(root)){
                if(result==20){
                    var failed=Path.Combine(root,"wolf-update-failed-version.txt");
                    if(!File.Exists(failed))WriteDurableFlag(failed,System.Text.Encoding.UTF8.GetBytes(pending.Release.Version));
                    else if((File.GetAttributes(failed)&FileAttributes.ReparsePoint)==0)
                        File.WriteAllText(failed,pending.Release.Version);
                }
                ClearNativeStage(root,stage);
            }
        }
        return result;
    }
}
