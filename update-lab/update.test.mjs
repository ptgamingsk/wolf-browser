import test from 'node:test';
import assert from 'node:assert/strict';
import {generateKeyPairSync,sign,createHash} from 'node:crypto';
import {mkdtemp,readFile,readdir,rm} from 'node:fs/promises';
import {tmpdir} from 'node:os';
import {join} from 'node:path';
import {verifyManifest,compareVersions,checkForUpdate,stageUpdate,MANIFEST_URL} from './update.mjs';
const {publicKey,privateKey}=generateKeyPairSync('ed25519');
const now=Date.now(), data=Buffer.from('synthetic installer bytes, never executable');
const base={schema:1,product:'WOLF Browser',channel:'experimental',architecture:'win-x64',version:'0.3.1',
  issuedAt:now-1000,expiresAt:now+3600000,size:data.length,sha256:createHash('sha256').update(data).digest('hex'),
  url:'https://github.com/ptgamingsk/wolf-browser/releases/download/v0.3.1/WOLF-Browser-Setup-x64.exe'};
function envelope(changes={},key=privateKey) {
  const bytes=Buffer.from(JSON.stringify({...base,...changes}));
  return {payload:bytes.toString('base64'),signature:sign(null,bytes,key).toString('base64')};
}
test('signed metadata: strict version, signature, expiration, identity and origin',()=>{
  assert.equal(compareVersions('0.10.0','0.9.9'),1);
  assert.equal(verifyManifest(envelope(),publicKey,'0.3.0',now).version,'0.3.1');
  assert.equal(verifyManifest(envelope(),publicKey,'0.3.1',now),null);
  assert.equal(verifyManifest(envelope(),publicKey,'0.4.0',now),null);
  const other=generateKeyPairSync('ed25519');
  assert.throws(()=>verifyManifest(envelope({},other.privateKey),publicKey,'0.3.0',now),/signature/);
  const altered=envelope();altered.payload=Buffer.from(JSON.stringify({...base,size:99})).toString('base64');
  assert.throws(()=>verifyManifest(altered,publicKey,'0.3.0',now),/signature/);
  for(const changes of [{expiresAt:now},{issuedAt:now+600000},{url:'https://example.com/a.exe'},
    {architecture:'win-arm64'},{channel:'stable'},{size:0},{sha256:'bad'},{version:'0.03.1'},{extra:true}])
    assert.throws(()=>verifyManifest(envelope(changes),publicKey,'0.3.0',now));
});
test('check/download: redirects, exact hash/size, cleanup, no execution',async t=>{
  const directory=await mkdtemp(join(tmpdir(),'wolf-update-'));
  t.after(()=>rm(directory,{recursive:true,force:true}));
  const signed=envelope(), opts={envelope:signed,publicKey,currentVersion:'0.3.0',directory,now};
  const fetcher=async url=>{
    if(url===MANIFEST_URL) return new Response(JSON.stringify(signed));
    if(url===base.url) return new Response(null,{status:302,headers:{location:'https://release-assets.githubusercontent.com/synthetic'}});
    if(url==='https://release-assets.githubusercontent.com/synthetic') return new Response(data);
    throw new Error('Unexpected request');
  };
  assert.equal((await checkForUpdate({...opts,fetcher})).version,'0.3.1');
  const result=await stageUpdate({...opts,fetcher});
  assert.deepEqual(await readFile(result.path),data);
  const before=await readdir(directory);
  for(const invalid of [Buffer.alloc(data.length),Buffer.alloc(data.length+1),Buffer.alloc(data.length-1)])
    await assert.rejects(stageUpdate({...opts,fetcher:async()=>new Response(invalid)}),/mismatch/);
  await assert.rejects(stageUpdate({...opts,fetcher:async()=>new Response(null,{status:302,headers:{location:'https://evil.example/evil.exe'}})}),/Unsafe/);
  await assert.rejects(checkForUpdate({...opts,fetcher:async()=>new Response('x'.repeat(32769))}),/too large/);
  assert.deepEqual(await readdir(directory),before);
  assert.equal(await stageUpdate({...opts,currentVersion:'0.3.1',fetcher:()=>{throw Error('Must not download');}}),null);
});
