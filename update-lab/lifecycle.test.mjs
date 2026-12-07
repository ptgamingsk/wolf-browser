import test from 'node:test';
import assert from 'node:assert/strict';
import { generateKeyPairSync,sign,createHash } from 'node:crypto';
import { readFile,writeFile } from 'node:fs/promises';
import { createUpdateLab,UPDATED } from './lifecycle.mjs';
import { MANIFEST_URL } from './update.mjs';

const {publicKey,privateKey}=generateKeyPairSync('ed25519');
const now=Date.now(), initialBytes=Buffer.from('old fake install'), bytes=Buffer.from('new fake install');
const version='0.3.1', url='https://github.com/ptgamingsk/wolf-browser/releases/download/v0.3.1/WOLF-Browser-Setup-x64.exe';
const metadata={schema:1,product:'WOLF Browser',channel:'experimental',architecture:'win-x64',version,
  issuedAt:now-1000,expiresAt:now+3600000,size:bytes.length,sha256:createHash('sha256').update(bytes).digest('hex'),url};
const payload=Buffer.from(JSON.stringify(metadata));
const envelope={payload:payload.toString('base64'),signature:sign(null,payload,privateKey).toString('base64')};
async function fixture(t) {
  let calls=0;
  const lab=await createUpdateLab({version:'0.3.0',initialBytes,publicKey,clock:()=>now,fetcher:async target=>{
    calls++;
    if(target===MANIFEST_URL)return new Response(JSON.stringify(envelope));
    if(target===url)return new Response(bytes);
    throw Error('Unexpected request');
  }});
  t.after(()=>lab.dispose());
  return {lab,calls:()=>calls};
}
test('opt-in startup checks and stages; last exit installs; next start shows one notice',async t=>{
  const {lab,calls}=await fixture(t);
  assert.deepEqual(await lab.startup(),{status:'disabled'});
  assert.equal(calls(),0);
  assert.deepEqual(await lab.startup({enabled:true}),{status:'pending',version});
  assert.equal(calls(),2);
  assert.equal((await lab.inspect()).active.version,'0.3.0');
  assert.equal((await lab.onBrowserExit({openWindows:2})).status,'waiting');
  assert.equal((await lab.onBrowserExit({})).status,'waiting');
  assert.equal((await lab.onBrowserExit({openWindows:0,healthCheck:()=>true})).status,'installed');
  assert.equal((await lab.inspect()).active.bytes,bytes.toString('base64'));
  assert.equal((await lab.startup()).notice,UPDATED);
  assert.equal((await lab.startup()).status,'disabled');
  assert.equal(await readFile(lab.profilePath,'utf8'),'synthetic profile stays unchanged');
});
test('failed health check and interrupted transaction recover previous fixture',async t=>{
  const {lab}=await fixture(t);
  await lab.startup({enabled:true});
  assert.equal((await lab.onBrowserExit({openWindows:0,healthCheck:()=>false})).status,'rolled-back');
  assert.equal((await lab.inspect()).active.bytes,initialBytes.toString('base64'));
  assert.equal((await lab.inspect()).notice,null);
  await lab.startup({enabled:true});
  assert.equal((await lab.onBrowserExit({openWindows:0,healthCheck:()=>true,simulateInterruption:true})).status,'interrupted');
  assert.equal((await lab.startup()).status,'recovered');
  assert.equal((await lab.inspect()).active.version,'0.3.0');
  assert.equal((await lab.inspect()).backup,null);
});
test('tampered staged file rejected before applying and no notification',async t=>{
  const {lab}=await fixture(t);
  await lab.startup({enabled:true});
  const state=await lab.inspect();
  await writeFile(state.pending.path,Buffer.alloc(bytes.length));
  await assert.rejects(lab.onBrowserExit({openWindows:0,healthCheck:()=>true}),/integrity/);
  assert.equal((await lab.inspect()).active.version,'0.3.0');
  assert.equal((await lab.inspect()).notice,null);
  assert.equal((await lab.inspect()).pending,null);
});
