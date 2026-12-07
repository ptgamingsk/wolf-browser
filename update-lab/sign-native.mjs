// Offline release-owner tool. Never run with real private keys in GitHub CI.
// Requires Node 24, an RSA >=3072 bit private PEM outside the repository and a reviewed Setup.
import {createPrivateKey,createPublicKey,createHash,sign,constants} from 'node:crypto';
import {readFile,writeFile,stat} from 'node:fs/promises';
import {createReadStream} from 'node:fs';
const [keyFile,setup,version,out,channel='experimental']=process.argv.slice(2);
if(!['experimental','recovery'].includes(channel))throw Error('Invalid manifest channel');
if(process.env.GITHUB_ACTIONS==='true'||!keyFile||!setup||!out||! /^(0|[1-9]\d{0,5})\.(0|[1-9]\d{0,5})\.(0|[1-9]\d{0,5})$/.test(version??''))throw Error('Offline usage: node sign-native.mjs PRIVATE.pem SETUP.exe VERSION OUTPUT.json');
// The generated private PEM is encrypted. Read the passphrase from local stdin,
// never command-line arguments, logs, environment variables or repository files.
if(process.stdin.isTTY)throw Error('Supply passphrase through a local secure prompt piped to stdin');
const chunks=[];let total=0;
for await(const chunk of process.stdin){total+=chunk.length;if(total>4096)throw Error('Passphrase input too long');chunks.push(chunk);}
const raw=Buffer.concat(chunks);
let key;
try {
  let end=raw.length;
  if(end&&raw[end-1]===10)end--;
  if(end&&raw[end-1]===13)end--;
  if(end<20)throw Error('Missing or too short passphrase');
  key=createPrivateKey({key:await readFile(keyFile),format:'pem',passphrase:raw.subarray(0,end)});
}finally{raw.fill(0);for(const chunk of chunks)chunk.fill(0);}
const fingerprint=createHash('sha256').update(createPublicKey(key).export({format:'der',type:'spki'})).digest('hex');
if(fingerprint!=='d28362d3ee8549b353bf087dcfef0b3e28e78cb5fdff661f1bff0e24fc4cfb34')throw Error('Private key does not match pinned WOLF public key');
if(key.asymmetricKeyType!=='rsa'||key.asymmetricKeyDetails.modulusLength<3072)throw Error('RSA 3072+ required');
const info=await stat(setup);if(!info.isFile()||info.size<1||info.size>1024**3)throw Error('Invalid Setup');
const h=createHash('sha256');let size=0;for await(const chunk of createReadStream(setup)){size+=chunk.length;if(size>1024**3)throw Error('Oversized Setup');h.update(chunk);}
if(size!==info.size)throw Error('Setup changed');
const now=Date.now();
const payload=Buffer.from(JSON.stringify({schema:1,product:'WOLF Browser',channel,architecture:'win-x64',version,issuedAt:now,expiresAt:now+(channel==='recovery'?365:7)*86400000,size,sha256:h.digest('hex'),url:'https://github.com/ptgamingsk/wolf-browser/releases/download/v'+version+'/WOLF-Browser-Setup-x64.exe'}));
const signature=sign('sha256',payload,{key,padding:constants.RSA_PKCS1_PSS_PADDING,saltLength:32});
await writeFile(out,JSON.stringify({payload:payload.toString('base64'),signature:signature.toString('base64')}),{flag:'wx'});
console.log('Signed native manifest written. No release published.');
