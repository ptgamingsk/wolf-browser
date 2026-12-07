// WOLF Update lab: signed release metadata and bounded verified download.
// No installer execution, automatic activation, or production trust key.
import { verify, createHash, randomUUID } from 'node:crypto';
import { mkdir, open, unlink, lstat, realpath } from 'node:fs/promises';
import { join } from 'node:path';

const ROOT='https://github.com/ptgamingsk/wolf-browser/releases/';
export const MANIFEST_URL=ROOT+'latest/download/wolf-update.json';
const MAX_MANIFEST=32768, MAX_SETUP=1024*1024*1024;
const NAME='WOLF-Browser-Setup-x64.exe';
const VERSION=/^(0|[1-9]\d{0,5})\.(0|[1-9]\d{0,5})\.(0|[1-9]\d{0,5})$/;
function version(v) {
  if(typeof v!=='string'||!VERSION.test(v)) throw new Error('Invalid version');
  return v.split('.').map(Number);
}
export function compareVersions(a,b) {
  const x=version(a),y=version(b);
  for(let i=0;i<3;i++) if(x[i]!==y[i]) return Math.sign(x[i]-y[i]);
  return 0;
}
function exact(obj,keys) {
  return obj && typeof obj==='object' && !Array.isArray(obj) &&
    Object.keys(obj).sort().join(',')===keys.slice().sort().join(',');
}
function b64(s,max) {
  if(typeof s!=='string'||s.length>Math.ceil(max/3)*4||! /^[A-Za-z0-9+/]+={0,2}$/.test(s))
    throw new Error('Invalid encoding');
  const bytes=Buffer.from(s,'base64');
  if(bytes.length>max||bytes.toString('base64')!==s) throw new Error('Invalid encoding');
  return bytes;
}
export function verifyManifest(envelope,publicKey,currentVersion,now=Date.now()) {
  version(currentVersion);
  if(!exact(envelope,['payload','signature'])) throw new Error('Invalid envelope');
  if(publicKey?.type!=='public'||publicKey.asymmetricKeyType!=='ed25519') throw new Error('Invalid trust key');
  const bytes=b64(envelope.payload,16384), sig=b64(envelope.signature,64);
  if(sig.length!==64||!verify(null,bytes,publicKey,sig)) throw new Error('Invalid signature');
  const m=JSON.parse(bytes.toString('utf8'));
  if(!exact(m,['schema','product','channel','architecture','version','issuedAt','expiresAt','size','sha256','url'])||
    m.schema!==1||m.product!=='WOLF Browser'||m.channel!=='experimental'||m.architecture!=='win-x64')
    throw new Error('Invalid release identity');
  version(m.version);
  if(!Number.isSafeInteger(m.issuedAt)||!Number.isSafeInteger(m.expiresAt)||m.issuedAt>now+300000||
    m.expiresAt<=now||m.expiresAt<=m.issuedAt||m.expiresAt-m.issuedAt>7*86400000) throw new Error('Expired or invalid release');
  if(!Number.isSafeInteger(m.size)||m.size<1||m.size>MAX_SETUP||typeof m.sha256!=='string'||! /^[a-f0-9]{64}$/.test(m.sha256))
    throw new Error('Invalid installer metadata');
  if(m.url!==ROOT+'download/v'+m.version+'/'+NAME) throw new Error('Invalid installer URL');
  if(compareVersions(m.version,currentVersion)<=0) return null;
  return Object.freeze({...m});
}
function allowed(url) {
  return url.protocol==='https:'&&!url.username&&!url.password&&!url.port&&!url.hash&&
    (url.hostname==='github.com'&&url.pathname.startsWith('/ptgamingsk/wolf-browser/releases/')||
    ['release-assets.githubusercontent.com','objects.githubusercontent.com'].includes(url.hostname));
}
async function request(url,fetcher,signal) {
  let target=new URL(url);
  for(let i=0;i<5;i++) {
    if(!allowed(target)) throw new Error('Unsafe download endpoint');
    const res=await fetcher(target.href,{redirect:'manual',signal,credentials:'omit',cache:'no-store'});
    if([301,302,303,307,308].includes(res.status)) {
      const location=res.headers.get('location');
      await res.body?.cancel();
      if(!location) throw new Error('Missing redirect target');
      target=new URL(location,target); continue;
    }
    if(!res.ok||!res.body) { await res.body?.cancel(); throw new Error('Download rejected'); }
    return res;
  }
  throw new Error('Too many redirects');
}
async function bounded(res,max) {
  const reader=res.body.getReader(), chunks=[];
  let size=0;
  try {
    while(true) {
      const {done,value}=await reader.read();
      if(done) break;
      size+=value.length;
      if(size>max) throw new Error('Manifest too large');
      chunks.push(Buffer.from(value));
    }
    return Buffer.concat(chunks,size);
  } finally { await reader.cancel().catch(()=>{}); }
}
export async function fetchSignedUpdate({publicKey,currentVersion,fetcher=fetch,now=Date.now()}) {
  const res=await request(MANIFEST_URL,fetcher,AbortSignal.timeout(30000));
  const envelope=JSON.parse((await bounded(res,MAX_MANIFEST)).toString('utf8'));
  const release=verifyManifest(envelope,publicKey,currentVersion,now);
  return release ? {envelope,release} : null;
}
export async function checkForUpdate(options) {
  return (await fetchSignedUpdate(options))?.release ?? null;
}
// Verify signature again before downloading. Only create a unique .pending file;
// never execute it or overwrite an installed file. Caller must supply a private lab directory.
export async function stageUpdate({envelope,publicKey,currentVersion,directory,fetcher=fetch,now=Date.now()}) {
  const release=verifyManifest(envelope,publicKey,currentVersion,now);
  if(!release) return null;
  await mkdir(directory,{recursive:true,mode:0o700});
  const stat=await lstat(directory);
  if(!stat.isDirectory()||stat.isSymbolicLink()) throw new Error('Invalid staging directory');
  const root=await realpath(directory);
  const target=join(root,'wolf-'+release.version+'-'+randomUUID()+'.pending');
  let file,reader,created=false,ok=false;
  try {
    const res=await request(release.url,fetcher,AbortSignal.timeout(10*60*1000));
    reader=res.body.getReader();
    file=await open(target,'wx',0o600); created=true;
    const hash=createHash('sha256'); let size=0;
    while(true) {
      const {done,value}=await reader.read();
      if(done) break;
      size+=value.length;
      if(size>release.size) throw new Error('Installer size mismatch');
      hash.update(value);
      let offset=0;
      while(offset<value.length) {
        const {bytesWritten}=await file.write(value,offset,value.length-offset,null);
        if(!bytesWritten) throw new Error('Incomplete file write');
        offset+=bytesWritten;
      }
    }
    if(size!==release.size||hash.digest('hex')!==release.sha256) throw new Error('Installer integrity mismatch');
    await file.sync(); await file.close();file=undefined;
    ok=true;
    return {path:target,version:release.version,sha256:release.sha256};
  } finally {
    if(reader) await reader.cancel().catch(()=>{});
    if(file) await file.close().catch(()=>{});
    if(created&&!ok) await unlink(target).catch(()=>{});
  }
}
