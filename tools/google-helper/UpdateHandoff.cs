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
