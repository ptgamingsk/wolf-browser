// Disposable CI only, not a production release publisher.
import { createHash, generateKeyPairSync, sign } from 'node:crypto';
import { readFile, mkdir, rename, writeFile } from 'node:fs/promises';
import { join, resolve } from 'node:path';
import { stageUpdate } from './update.mjs';
const [source,dir]=process.argv.slice(2);
if(!source||!dir||process.env.GITHUB_ACTIONS!=='true') throw Error('Disposable GitHub CI only');
const bytes=await readFile(source);
const {publicKey,privateKey}=generateKeyPairSync('ed25519'), now=Date.now();
const version='0.3.1', url='https://github.com/ptgamingsk/wolf-browser/releases/download/v0.3.1/WOLF-Browser-Setup-x64.exe';
const hash=createHash('sha256').update(bytes).digest('hex');
const payload=Buffer.from(JSON.stringify({schema:1,product:'WOLF Browser',channel:'experimental',architecture:'win-x64',version,
  issuedAt:now-1000,expiresAt:now+3600000,size:bytes.length,sha256:hash,url}));
const envelope={payload:payload.toString('base64'),signature:sign(null,payload,privateKey).toString('base64')};
await mkdir(dir,{recursive:true});
const staged=await stageUpdate({envelope,publicKey,currentVersion:'0.3.0',directory:resolve(dir),now,
  fetcher:async target=>{if(target!==url)throw Error('Unexpected request');return new Response(bytes);}});
await rename(staged.path,join(dir,'verified-setup.exe'));
await writeFile(join(dir,'sha256.txt'),hash,{flag:'wx'});
console.log('Real test installer staged and verified.');
