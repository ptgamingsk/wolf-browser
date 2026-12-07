using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

internal static partial class Program
{
    // Stable lock outside installed binaries and profiles. Never delete the lock file:
    // Windows releases the exclusive handle when the owner exits, including a crash.
    static FileStream? TryAcquireUpdateLaunchGate(string root)
    {
        try {
            Directory.CreateDirectory(root);
            if((File.GetAttributes(root)&FileAttributes.ReparsePoint)!=0)return null;
            var path=Path.Combine(root,"wolf-update-launch.lock");
            if(File.Exists(path)&&(File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)return null;
            return new FileStream(path,FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);
        }catch{return null;}
    }
    // An unresolved installer transaction is never permission to launch potentially
    // mixed binaries. A malformed or inaccessible journal also blocks launch.
    static bool UpdateRecoveryRequired(string root)
    {
        try {
            var p=Path.Combine(root,"wolf-update-transaction.json");
            try{File.GetAttributes(p);return true;}
            catch(FileNotFoundException){return false;}
            catch(DirectoryNotFoundException){return false;}
        }catch{return true;}
    }
    static FileStream? TryAcquireNativeCheckGate(string root)
    {
        try {
            if(!Directory.Exists(root)||(File.GetAttributes(root)&FileAttributes.ReparsePoint)!=0)return null;
            var path=Path.Combine(root,"wolf-update-check.lock");
            if(File.Exists(path)&&(File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)return null;
            return new FileStream(path,FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);
        }catch{return null;}
    }
    static string NativeStageDirectory(string root,string current)
    {
        if(!ValidUpdateVersion(current))throw new InvalidDataException("Invalid staging version");
        var parent=Path.Combine(root,"UpdateLab");Directory.CreateDirectory(parent);
        if((File.GetAttributes(parent)&FileAttributes.ReparsePoint)!=0)throw new IOException("Unsafe staging root");
        var dir=Path.Combine(parent,"from-"+current);Directory.CreateDirectory(dir);
        if((File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0)throw new IOException("Unsafe staging directory");
        return dir;
    }
    static bool NativeControllerRunning()
    {
        try {
            var processes=System.Diagnostics.Process.GetProcessesByName("wolf-update-controller");
            try{return processes.Any(p=>!p.HasExited);}finally{foreach(var p in processes)p.Dispose();}
        }catch{return true;}
    }
    static bool NativeUpdatePreviouslyFailed(string root,string version)
    {
        var path=Path.Combine(root,"wolf-update-failed-version.txt");
        try {
            if(!File.Exists(path))return false;
            if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0||new FileInfo(path).Length>32)return true;
            var v=File.ReadAllText(path).Trim();
            return !ValidUpdateVersion(v)||Version.Parse(version)<=Version.Parse(v);
        }catch{return true;}
    }
    // Call only under the check gate, after all verified file handles are released.
    // Only delete our receipt and exact generated filenames, never arbitrary content.
    static bool ClearNativeStage(string root,string dir)
    {
        try {
            if(UpdateRecoveryRequired(root))return false;
            var parent=Path.Combine(root,"UpdateLab");
            if(!string.Equals(Path.GetDirectoryName(dir),parent,StringComparison.OrdinalIgnoreCase)||
               !Path.GetFileName(dir).StartsWith("from-",StringComparison.Ordinal)||
               !ValidUpdateVersion(Path.GetFileName(dir).Substring(5)))return false;
            foreach(var d in new[]{root,parent,dir,Path.Combine(dir,"Rollback")}){
                if(!Directory.Exists(d))continue;
                if((File.GetAttributes(d)&FileAttributes.ReparsePoint)!=0)return false;
                if(d!=dir&&d!=Path.Combine(dir,"Rollback"))continue;
                foreach(var f in Directory.EnumerateFiles(d)){
                    var name=Path.GetFileName(f);
                    if(name!="pending.json"&&!Regex.IsMatch(name,@"^wolf-\d+\.\d+\.\d+-[a-f0-9]{32}\.pending$")&&
                        !Regex.IsMatch(name,@"^pending\.json\.[a-f0-9]{32}\.tmp$"))continue;
                    if((File.GetAttributes(f)&FileAttributes.ReparsePoint)!=0)return false;
                    File.Delete(f);
                }
            }
            return true;
        }catch{return false;}
    }
    static void CleanNativeWorkerCopies(string root)
    {
        try {
            var dir=Path.Combine(root,"UpdateWorkers");
            if(!Directory.Exists(dir)||(File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0||NativeControllerRunning())return;
            foreach(var worker in Directory.EnumerateDirectories(dir)){
                if(!Regex.IsMatch(Path.GetFileName(worker),@"^worker-[a-f0-9]{32}$")||(File.GetAttributes(worker)&FileAttributes.ReparsePoint)!=0)continue;
                try {
                    var exe=Path.Combine(worker,"wolf-update-controller.exe");
                    if(File.Exists(exe)&&(File.GetAttributes(exe)&FileAttributes.ReparsePoint)==0)File.Delete(exe);
                    Directory.Delete(worker,false);
                }catch(IOException){}catch(UnauthorizedAccessException){}
            }
        }catch{}
    }
    sealed record PendingNativeUpdate(string Path, NativeRelease Release);
    static string PendingReceipt(string dir)=>Path.Combine(dir,"pending.json");
    // Receipt is only a locator. The release signature and the staged file are reverified
    // using the pinned key, never a key, version or hash taken on trust from this receipt.
    static void WritePendingReceipt(string dir,string staged,byte[] envelope)
    {
        var name=Path.GetFileName(staged);
        if(!Regex.IsMatch(name,@"^wolf-\d+\.\d+\.\d+-[a-f0-9]{32}\.pending$"))throw new InvalidDataException("Invalid staged filename");
        if(envelope.Length>32768)throw new InvalidDataException("Manifest too large");
        var target=PendingReceipt(dir);
        var temp=target+"."+Guid.NewGuid().ToString("N")+".tmp";
        try {
            using(var file=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                JsonSerializer.Serialize(file,new{file=name,envelope=Convert.ToBase64String(envelope)});
                file.Flush(true);
            }
            File.Move(temp,target,false);
        }finally{if(File.Exists(temp))File.Delete(temp);}
    }
    static async Task<PendingNativeUpdate?> ReadPendingReceipt(string dir,RSA key,string current,long now,CancellationToken ct,string channel="experimental")
    {
        var path=PendingReceipt(dir);
        if(!File.Exists(path))return null;
        if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException("Unsafe receipt");
        byte[] raw;
        using(var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read))
            raw=await NativeBounded(file,65536,ct);
        using var doc=JsonDocument.Parse(raw);
        var e=doc.RootElement;
        if(!ExactUpdateFields(e,"file","envelope"))throw new InvalidDataException("Invalid receipt");
        var name=Field(e,"file");
        if(!Regex.IsMatch(name,@"^wolf-\d+\.\d+\.\d+-[a-f0-9]{32}\.pending$"))throw new InvalidDataException("Unsafe staged path");
        var envelope=Convert.FromBase64String(Field(e,"envelope"));
        var release=VerifyNativeManifest(envelope,key,current,now,channel);
        if(release==null)throw new InvalidDataException("Stale staged update");
        if(!name.StartsWith("wolf-"+release.Version+"-",StringComparison.Ordinal))throw new InvalidDataException("Wrong staged version");
        var staged=Path.Combine(dir,name);
        if((File.GetAttributes(staged)&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException("Unsafe staged file");
        using var bytes=new FileStream(staged,FileMode.Open,FileAccess.Read,FileShare.Read,65536,true);
        if(bytes.Length!=release.Size)throw new InvalidDataException("Staged size mismatch");
        var digest=await SHA256.HashDataAsync(bytes,ct);
        if(Convert.ToHexString(digest).ToLowerInvariant()!=release.Sha256)throw new InvalidDataException("Staged integrity mismatch");
        return new PendingNativeUpdate(staged,release);
    }
    static async Task<bool> HandoffSelfTest(string root,RSA key,byte[] envelope,NativeRelease release,byte[] data,long now)
    {
        var dir=Path.Combine(root,"handoff");
        Directory.CreateDirectory(dir);
        using(var first=TryAcquireUpdateLaunchGate(root)){
            if(first==null)return false;
            using var blocked=TryAcquireUpdateLaunchGate(root);
            if(blocked!=null)return false;
        }
        using(var next=TryAcquireUpdateLaunchGate(root)){if(next==null)return false;}
        using(var check=TryAcquireNativeCheckGate(root)){
            if(check==null)return false;
            using var blocked=TryAcquireNativeCheckGate(root);if(blocked!=null)return false;
        }
        var a=NativeStageDirectory(root,"0.4.4");var b=NativeStageDirectory(root,"0.4.5");
        if(a==b||!Directory.Exists(a)||!Directory.Exists(b))return false;
        var marker=Path.Combine(a,"unrelated.txt");File.WriteAllText(marker,"preserve");
        if(!ClearNativeStage(root,a)||!File.Exists(marker))return false;
        if(UpdateRecoveryRequired(root))return false;
        var journal=Path.Combine(root,"wolf-update-transaction.json");
        File.WriteAllText(journal,"interrupted");
        if(!UpdateRecoveryRequired(root))return false;
        File.Delete(journal);
        if(UpdateRecoveryRequired(root))return false;
        var staged=await StageNative(new MemoryStream(data),release,dir,CancellationToken.None);
        WritePendingReceipt(dir,staged,envelope);
        var result=await ReadPendingReceipt(dir,key,"0.3.0",now,CancellationToken.None);
        if(result==null||result.Path!=staged||result.Release.Version!=release.Version)return false;
        File.WriteAllBytes(staged,new byte[data.Length]);
        try{await ReadPendingReceipt(dir,key,"0.3.0",now,CancellationToken.None);return false;}catch(InvalidDataException){}
        File.WriteAllBytes(staged,data);
        var receipt=PendingReceipt(dir);
        File.WriteAllText(receipt,JsonSerializer.Serialize(new{file="../outside.exe",envelope=Convert.ToBase64String(envelope)}));
        try{await ReadPendingReceipt(dir,key,"0.3.0",now,CancellationToken.None);return false;}catch(InvalidDataException){}
        return true;
    }
}
