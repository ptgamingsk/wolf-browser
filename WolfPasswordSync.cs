using System.IO;
using System.Security.Cryptography;
using System.Text.Json;

namespace WolfBrowser;
internal sealed partial class Browser
{
    sealed record SyncRevision(string Site,string User,string? Password,long Revision,string ChangeId,bool Deleted);
    int SyncPasswordVault(AutoSyncConfig cfg,string phrase)
    {
        int count=0;
        WithVaultLock(()=>{
            if(AutoSyncRead()!=cfg)return;
            var records=ReadVaultRecords().ToDictionary(x=>(x.Site,x.User));
            foreach(var pair in records.ToArray())
                if(pair.Value.Revision==0)records[pair.Key]=pair.Value with{Revision=1,ChangeId=Guid.NewGuid().ToString("N")};
            var local=records.Values.Select(x=>new SyncRevision(x.Site,x.User,x.Deleted?null:UnprotectLocal(x.Secret),x.Revision,x.ChangeId,x.Deleted)).ToDictionary(x=>(x.Site,x.User));
            var merged=new Dictionary<(string Site,string User),SyncRevision>(local);
            var files=Directory.EnumerateFiles(cfg.Directory,"WOLF-vault-*.wolfsync").Where(path=>Guid.TryParseExact(Path.GetFileNameWithoutExtension(path)["WOLF-vault-".Length..],"N",out _)).Take(51).ToArray();
            if(files.Length>50)throw new IOException("Priveľa zariadení WOLF Sync.");
            var target=Path.Combine(cfg.Directory,"WOLF-vault-"+cfg.Device+".wolfsync");
            SyncPayload? own=null;
            foreach(var path in files){
                if(new FileInfo(path).Length>SyncLimit)throw new IOException("Súbor hesiel je príliš veľký.");
                var p=DecryptSync(File.ReadAllBytes(path),phrase);
                if(p.Schema!=3||p.VaultChanges==null)throw new IOException("Neplatný súbor automatickej synchronizácie hesiel.");
                if(string.Equals(path,target,StringComparison.OrdinalIgnoreCase))own=p;
                if(p.VaultChanges.GroupBy(x=>(x.Site,x.User)).Any(g=>g.Count()>1))throw new IOException("Duplicitná revízia.");
                foreach(var remote in p.VaultChanges){
                    var key=(remote.Site,remote.User);
                    if(!merged.TryGetValue(key,out var current)||remote.Revision>current.Revision){merged[key]=remote;continue;}
                    if(remote.Revision<current.Revision)continue;
                    if(remote.Deleted!=current.Deleted){if(remote.Deleted)merged[key]=remote;continue;}
                    if(!remote.Deleted&&remote.Password!=current.Password)throw new IOException("Konflikt hesiel: na jednom zariadení ulož správne heslo znova (najprv vypni synchronizáciu na ostatných zariadeniach).");
                    if(string.CompareOrdinal(remote.ChangeId,current.ChangeId)>0)merged[key]=remote;
                }
                if(merged.Count>20000)throw new IOException("Limit revízií trezora.");
            }
            var ordered=merged.Values.OrderBy(x=>x.Site,StringComparer.Ordinal).ThenBy(x=>x.User,StringComparer.Ordinal).ToList();
            if(ordered.Count(x=>!x.Deleted)>10000)throw new IOException("Limit hesiel trezora.");
            if(AutoSyncRead()!=cfg)return;
            var next=new List<VaultEntry>(ordered.Count);
            foreach(var item in ordered){
                var key=(item.Site,item.User);
                if(records.TryGetValue(key,out var old)&&local.TryGetValue(key,out var l)&&l.Password==item.Password&&l.Deleted==item.Deleted)
                    next.Add(old with{Revision=item.Revision,ChangeId=item.ChangeId,Deleted=item.Deleted});
                else next.Add(new VaultEntry(item.Site,item.User,item.Deleted?"":ProtectLocal(item.Password!),item.Revision,item.ChangeId,item.Deleted));
            }
            WriteVaultRecords(next);
            count=next.Count(x=>!x.Deleted);
            if(own?.VaultChanges!=null&&own.VaultChanges.SequenceEqual(ordered))return;
            var data=EncryptSync(new SyncPayload(3,new(),null,null,null,ordered),phrase);
            if(AutoSyncRead()!=cfg)return;
            string temp=target+"."+Guid.NewGuid().ToString("N")+".tmp";
            try{File.WriteAllBytes(temp,data);File.Move(temp,target,true);}finally{try{File.Delete(temp);}catch{}}
        });
        return count;
    }
}
