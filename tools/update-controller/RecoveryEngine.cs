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
        var journal=Path.Combine(root,"wolf-update-transaction.json");
        if(!UpdateRecoveryRequired(root))return 0;
        if((File.GetAttributes(journal)&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException("Unsafe journal");
        byte[] raw;
        using(var file=new FileStream(journal,FileMode.Open,FileAccess.Read,FileShare.Read))
            raw=await NativeBounded(file,1024,ct);
        using var doc=JsonDocument.Parse(raw);
        var e=doc.RootElement;
        if(!ExactUpdateFields(e,"schema","channel","from","to")||
            e.GetProperty("schema").GetInt32()!=1||Field(e,"channel")!="native-transaction")
            throw new InvalidDataException("Unknown journal");
        var from=Field(e,"from");var to=Field(e,"to");
        if(!ValidUpdateVersion(from)||!ValidUpdateVersion(to)||Version.Parse(to)<=Version.Parse(from))
            throw new InvalidDataException("Invalid journal versions");
        // A missing or corrupt marker requires manual recovery. Never guess.
        var installed=ReadInstalled(dest);
        if(installed!=from&&installed!=to)throw new InvalidDataException("Unexpected installed version");
        var stage=Path.Combine(root,"UpdateLab");var back=Path.Combine(stage,"Rollback");
        foreach(var dir in new[]{root,stage,back})
            if((File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException("Unsafe recovery directory");
        var now=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var upgrade=await ReadPendingReceipt(stage,key,from,now,ct)??throw new InvalidDataException("Missing upgrade");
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
        // No success notice for a rollback. A flag left after a crash is conservative.
        File.Delete(journal);
        Console.WriteLine("Interrupted update restored to "+from);return 21;
    }
    static async Task<int> RunGatedController(string command)
    {
        var local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var root=Path.Combine(local,"PTGamingSK","WOLF Reborn Lab");
        // Download/check activation does not authorize unattended installation.
        if(!NativeAutoInstallApproved||!NativeUpdateEnabled(root))return 0;
        var dest=Path.Combine(local,"Programs","PTGamingSK","WOLF Reborn Lab");
        var controllerDir=Path.Combine(root,"UpdateController");
        if(!string.Equals(Path.GetFullPath(AppContext.BaseDirectory).TrimEnd(Path.DirectorySeparatorChar),
            controllerDir,StringComparison.OrdinalIgnoreCase))return 2;
        foreach(var dir in new[]{root,dest,controllerDir})
            if((File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0)return 2;
        var work=Path.Combine(root,"UpdateLab","run-"+Guid.NewGuid().ToString("N"));
        using var key=RSA.Create();key.ImportFromPem(NativeUpdatePublicKeyPem);
        using var ct=new CancellationTokenSource(TimeSpan.FromMinutes(15));
        return command=="--recover"?await RecoverTransaction(root,dest,work,key,ct.Token):
            await ExecutePlan(root,dest,work,key,false,ct.Token);
    }
}
