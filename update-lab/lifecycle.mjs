// Experimental lifecycle for a DISPOSABLE installation fixture only.
// No executable launch, process termination, installer invocation or real profile access.
import { mkdtemp, readFile, writeFile, rename, rm, lstat, open } from 'node:fs/promises';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { randomUUID, createHash } from 'node:crypto';
import { fetchSignedUpdate, stageUpdate, verifyManifest, compareVersions } from './update.mjs';

export const UPDATED='WOLF Browser bol aktualizovaný';
const CAP=16*1024*1024; // lab fixture limit, not a production installer limit
async function atomicJson(path,data) {
  const temp=path+'.'+randomUUID()+'.tmp';
  try {
    const fd=await open(temp,'wx',0o600);
    try { await fd.writeFile(JSON.stringify(data)); await fd.sync(); }
    finally { await fd.close(); }
    await rename(temp,path);
  } finally { await rm(temp,{force:true}); }
}
async function verifiedBytes(path,release) {
  const info=await lstat(path);
  if(!info.isFile()||info.isSymbolicLink()||info.size!==release.size||info.size>CAP)
    throw Error('Staged installer size mismatch');
  const fd=await open(path,'r');
  try {
    const buf=Buffer.alloc(release.size+1);
    let used=0;
    while(used<buf.length) {
      const {bytesRead}=await fd.read(buf,used,buf.length-used,used);
      if(!bytesRead) break;
      used+=bytesRead;
    }
    const bytes=buf.subarray(0,used);
    if(bytes.length!==release.size||createHash('sha256').update(bytes).digest('hex')!==release.sha256)
      throw Error('Staged installer integrity mismatch');
    return bytes;
  } finally { await fd.close(); }
}
// Create only our own temporary fixture. A caller cannot point this lab at a real installation.
// State, active fixture and backup are one atomic JSON transaction; recovery is modeled, not OS-level rollback.
export async function createUpdateLab({version,initialBytes,publicKey,fetcher,clock=Date.now}) {
  compareVersions(version,version);
  if(!Buffer.isBuffer(initialBytes)||initialBytes.length>CAP) throw Error('Invalid fixture');
  const directory=await mkdtemp(join(tmpdir(),'wolf-lifecycle-'));
  const statePath=join(directory,'state.json');
  const profilePath=join(directory,'synthetic-profile.txt');
  await writeFile(profilePath,'synthetic profile stays unchanged',{flag:'wx'});
  await atomicJson(statePath,{active:{version,bytes:initialBytes.toString('base64')},backup:null,
    pending:null,notice:null,phase:'idle'});
  let busy=false;
  async function exclusive(work) {
    if(busy) throw Error('Update operation already running');
    busy=true;
    try{return await work();}finally{busy=false;}
  }
  const load=async()=>JSON.parse(await readFile(statePath,'utf8'));
  const save=state=>atomicJson(statePath,state);
  async function rollback(state) {
    if(state.phase==='applying'&&state.backup) {
      const path=state.pending?.path;
      state.active=state.backup;state.backup=null;state.pending=null;state.phase='idle';state.notice=null;
      await save(state);
      if(path) await rm(path,{force:true});
      return true;
    }
    return false;
  }
  return {
    directory,profilePath,
    inspect:load,
    // Called at modeled browser startup; opt-in is required before any network request.
    startup({enabled=false}={}) {return exclusive(async()=>{
      const state=await load();
      if(await rollback(state)) return {status:'recovered'};
      // Notice is delivered once, only after successful health verification.
      if(state.notice) {
        const notice=state.notice;state.notice=null;await save(state);
        return {status:'updated',notice,version:state.active.version};
      }
      if(!enabled) return {status:'disabled'};
      if(state.pending) return {status:'pending',version:state.pending.version};
      const currentVersion=state.active.version,now=clock();
      const found=await fetchSignedUpdate({publicKey,currentVersion,fetcher,now});
      if(!found) return {status:'current'};
      if(found.release.size>CAP) throw Error('Lab installer exceeds fixture limit');
      const staged=await stageUpdate({envelope:found.envelope,publicKey,currentVersion,directory,fetcher,now});
      state.pending={...staged,envelope:found.envelope};
      try{await save(state);}catch(e){await rm(staged.path,{force:true});throw e;}
      return {status:'pending',version:staged.version};
    });},
    // The supplied count is a TEST INPUT, not real process enumeration.
    // Never install with an open browser or when process state is unknown.
    onBrowserExit({openWindows,healthCheck,simulateInterruption=false}={}) {return exclusive(async()=>{
      const state=await load();
      if(openWindows!==0) return {status:'waiting'};
      if(state.phase==='applying') {await rollback(state);return {status:'recovered'};}
      if(!state.pending) return {status:'nothing'};
      if(typeof healthCheck!=='function') throw Error('Health check required');
      const pending=state.pending;
      let release,bytes;
      try {
        release=verifyManifest(pending.envelope,publicKey,state.active.version,clock());
        if(!release||release.version!==pending.version) throw Error('Stale staged update');
        bytes=await verifiedBytes(pending.path,release);
      } catch(e) {
        state.pending=null;await save(state);await rm(pending.path,{force:true});
        throw e;
      }
      state.backup=state.active;state.phase='applying';
      state.active={version:release.version,bytes:bytes.toString('base64')};
      await save(state);
      // A modeled abrupt stop leaves a journal for startup recovery.
      if(simulateInterruption) return {status:'interrupted'};
      let healthy=false;
      try {healthy=await healthCheck(Object.freeze({...state.active}))===true;} catch {}
      if(!healthy) {await rollback(state);return {status:'rolled-back'};}
      state.backup=null;state.phase='idle';state.pending=null;state.notice=UPDATED;
      await save(state);
      await rm(pending.path,{force:true});
      return {status:'installed',version:state.active.version};
    });},
    dispose(){return exclusive(()=>rm(directory,{recursive:true,force:true}));}
  };
}
