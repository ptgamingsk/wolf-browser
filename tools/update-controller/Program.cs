using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

internal static partial class Program
{
    static string Field(JsonElement obj,string key) =>
        obj.TryGetProperty(key,out var v)&&v.ValueKind==JsonValueKind.String?v.GetString()!:"";
    // Standalone controller candidate: validates an upgrade AND a signed recovery
    // package before planning any installation. Execution is CI-only for now.
    sealed class InstallPlan : IDisposable
    {
        public readonly NativeRelease Upgrade, Rollback;
        readonly FileStream upgradeFile, rollbackFile;
        public InstallPlan(NativeRelease upgrade,NativeRelease rollback,FileStream u,FileStream r)
        { Upgrade=upgrade;Rollback=rollback;upgradeFile=u;rollbackFile=r; }
        public async Task CopyPackage(bool rollback,string output,CancellationToken ct)
        {
            var source=rollback?rollbackFile:upgradeFile;
            source.Position=0;
            using var target=new FileStream(output,FileMode.CreateNew,FileAccess.Write,FileShare.None,65536,true);
            await source.CopyToAsync(target,ct);target.Flush(true);
        }
        public void Dispose(){rollbackFile.Dispose();upgradeFile.Dispose();}
    }
    static async Task<FileStream> OpenVerified(PendingNativeUpdate pending,CancellationToken ct)
    {
        if((File.GetAttributes(pending.Path)&FileAttributes.ReparsePoint)!=0)
            throw new InvalidDataException("Unsafe package");
        var stream=new FileStream(pending.Path,FileMode.Open,FileAccess.Read,FileShare.Read,65536,true);
        try {
            if(stream.Length!=pending.Release.Size||
               Convert.ToHexString(await SHA256.HashDataAsync(stream,ct)).ToLowerInvariant()!=pending.Release.Sha256)
                throw new InvalidDataException("Package changed");
            stream.Position=0;return stream;
        }catch{stream.Dispose();throw;}
    }
    static async Task<InstallPlan> PreparePlan(string root,RSA key,string current,long now,CancellationToken ct)
    {
        if(!ValidUpdateVersion(current)||current=="0.0.0")throw new InvalidDataException("Invalid installed version");
        if(UpdateRecoveryRequired(root))throw new InvalidDataException("Unresolved transaction; recovery required");
        // Inspection must not create missing staging directories.
        var parent=Path.Combine(root,"UpdateLab");
        var stage=Path.Combine(parent,"from-"+current);var backup=Path.Combine(stage,"Rollback");
        foreach(var dir in new[]{root,parent,stage,backup}){
            if(!Directory.Exists(dir))throw new InvalidDataException("Missing package directory");
            if((File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException("Unsafe package directory");
        }
        var upgrade=await ReadPendingReceipt(stage,key,current,now,ct)??throw new InvalidDataException("No signed upgrade");
        var rollback=await ReadPendingReceipt(backup,key,"0.0.0",now,ct,"recovery")??throw new InvalidDataException("No signed recovery package");
        if(rollback.Release.Version!=current)throw new InvalidDataException("Recovery does not match installed version");
        var u=await OpenVerified(upgrade,ct);
        try {
            var r=await OpenVerified(rollback,ct);
            return new InstallPlan(upgrade.Release,rollback.Release,u,r);
        }catch{u.Dispose();throw;}
    }
    static async Task<bool> PlanSelfTest()
    {
        var root=Path.Combine(Path.GetTempPath(),"wolf-controller-"+Guid.NewGuid().ToString("N"));
        var stage=NativeStageDirectory(root,"0.3.1");var backup=Path.Combine(stage,"Rollback");
        Directory.CreateDirectory(backup);
        try {
            using var rsa=RSA.Create(3072);
            var now=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            async Task<string> Fixture(string dir,string version)
            {
                var bytes=Encoding.UTF8.GetBytes("synthetic package "+version);
                var hash=Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
                var payload=JsonSerializer.SerializeToUtf8Bytes(new{schema=1,product="WOLF Browser",channel=dir==backup?"recovery":"experimental",architecture="win-x64",version,issuedAt=now-1000,expiresAt=now+60000,size=bytes.Length,sha256=hash,url=NativeReleaseRoot+"download/v"+version+"/WOLF-Browser-Setup-x64.exe"});
                var sig=rsa.SignData(payload,HashAlgorithmName.SHA256,RSASignaturePadding.Pss);
                var envelope=JsonSerializer.SerializeToUtf8Bytes(new{payload=Convert.ToBase64String(payload),signature=Convert.ToBase64String(sig)});
                var release=VerifyNativeManifest(envelope,rsa,"0.0.0",now,dir==backup?"recovery":"experimental")!;
                var file=await StageNative(new MemoryStream(bytes),release,dir,CancellationToken.None);
                WritePendingReceipt(dir,file,envelope);return file;
            }
            var upgrade=await Fixture(stage,"0.3.2");var rollback=await Fixture(backup,"0.3.1");
            using(var plan=await PreparePlan(root,rsa,"0.3.1",now,CancellationToken.None)){
                if(plan.Upgrade.Version!="0.3.2"||plan.Rollback.Version!="0.3.1")return false;
                try{using var mutate=File.Open(upgrade,FileMode.Open,FileAccess.Write,FileShare.ReadWrite);return false;}catch(IOException){}
            }
            try{using var wrong=await PreparePlan(root,rsa,"0.3.0",now,CancellationToken.None);return false;}catch(InvalidDataException){}
            if(Directory.Exists(Path.Combine(root,"UpdateLab","from-0.3.0")))return false;
            Console.WriteLine("Missing version directory rejected without creating it.");
            var journal=Path.Combine(root,"wolf-update-transaction.json");
            File.WriteAllText(journal,"interrupted");
            try{using var blocked=await PreparePlan(root,rsa,"0.3.1",now,CancellationToken.None);return false;}catch(InvalidDataException){}
            File.Delete(journal);
            File.WriteAllText(rollback,"tampered");
            try{using var bad=await PreparePlan(root,rsa,"0.3.1",now,CancellationToken.None);return false;}catch(InvalidDataException){}
            File.Delete(PendingReceipt(backup));
            try{using var missing=await PreparePlan(root,rsa,"0.3.1",now,CancellationToken.None);return false;}catch(InvalidDataException){}
            return true;
        }finally{Directory.Delete(root,true);}
    }
    static async Task<int> Main(string[] args)
    {
        try {
            if(args.Length==1&&args[0]=="--self-test"){
                var ok=await PlanSelfTest();
                Console.WriteLine(ok?"Controller self-test passed":"Controller self-test assertion failed");
                return ok?0:1;
            }
            if(args.Length==1&&args[0]=="--ci-apply-test")return await RunCiApplyTest();
            if(args.Length==1&&(args[0]=="--apply"||args[0]=="--recover"))return await RunGatedController(args[0]);
            if(args.Length!=1||args[0]!="--inspect")return 2;
            var local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            var root=Path.Combine(local,"PTGamingSK","WOLF Reborn Lab");
            var marker=Path.Combine(local,"Programs","PTGamingSK","WOLF Reborn Lab","wolf-update-version.txt");
            if(!File.Exists(marker)||new FileInfo(marker).Length>32||(File.GetAttributes(marker)&FileAttributes.ReparsePoint)!=0)return 2;
            var current=File.ReadAllText(marker).Trim();
            using var gate=TryAcquireUpdateLaunchGate(root);if(gate==null)return 12;
            using var key=RSA.Create();key.ImportFromPem(NativeUpdatePublicKeyPem);
            using var timeout=new CancellationTokenSource(TimeSpan.FromMinutes(2));
            using var plan=await PreparePlan(root,key,current,DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),timeout.Token);
            Console.WriteLine("Verified plan: "+current+" -> "+plan.Upgrade.Version+"; recovery: "+plan.Rollback.Version);
            Console.WriteLine("Inspection only. No installation performed.");return 0;
        }catch(Exception e){Console.Error.WriteLine("Controller refused: "+e.GetType().Name);
            if(args.Length==1&&args[0]=="--self-test")Console.Error.WriteLine(e.Message);return 2;}
    }
}
