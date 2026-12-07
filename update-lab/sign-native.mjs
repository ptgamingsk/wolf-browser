// Offline release-owner tool. Never run with real private keys in GitHub CI.
// Requires Node 24, an RSA >=3072 bit private PEM outside the repository and a reviewed Setup.
import {createPrivateKey,createHash,sign,constants} from 'node:crypto';
import {readFile,writeFile,stat} from 'node:fs/promises';
import {createReadStream} from 'node:fs';
const [keyFile,setup,version,out]=process.argv.slice(2);
if(process.env.GITHUB_ACTIONS==='true'||!keyFile||!setup||!out||! /^(0|[1-9]\d{0,5})\.(0|[1-9]\d{0,5})\.(0|[1-9]\d{0,5})$/.test(version??''))throw Error('Offline usage: node sign-native.mjs PRIVATE.pem SETUP.exe VERSION OUTPUT.json');
const key=createPrivateKey(await readFile(keyFile));
if(key.asymmetricKeyType!=='rsa'||key.asymmetricKeyDetails.modulusLength<3072)throw Error('RSA 3072+ required');
const info=await stat(setup);if(!info.isFile()||info.size<1||info.size>1024**3)throw Error('Invalid Setup');
const h=createHash('sha256');let size=0;for await(const chunk of createReadStream(setup)){size+=chunk.length;if(size>1024**3)throw Error('Oversized Setup');h.update(chunk);}
if(size!==info.size)throw Error('Setup changed');
const now=Date.now();
const payload=Buffer.from(JSON.stringify({schema:1,product:'WOLF Browser',channel:'experimental',architecture:'win-x64',version,issuedAt:now,expiresAt:now+7*86400000,size,sha256:h.digest('hex'),url:'https://github.com/ptgamingsk/wolf-browser/releases/download/v'+version+'/WOLF-Browser-Setup-x64.exe'}));
const signature=sign('sha256',payload,{key,padding:constants.RSA_PKCS1_PSS_PADDING,saltLength:32});
await writeFile(out,JSON.stringify({payload:payload.toString('base64'),signature:signature.toString('base64')}),{flag:'wx'});
console.log('Signed native manifest written. No release published.');
