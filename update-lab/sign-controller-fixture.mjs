// CI-only ephemeral RSA key. No private key written, no release published.
import {generateKeyPairSync,sign,constants,createHash} from 'node:crypto';
import {createReadStream} from 'node:fs';
import {writeFile} from 'node:fs/promises';
import {join} from 'node:path';
if(process.env.GITHUB_ACTIONS!=='true')throw Error('Disposable CI only');
const [base,update,dir]=process.argv.slice(2);
const {publicKey,privateKey}=generateKeyPairSync('rsa',{modulusLength:3072});
await writeFile(join(dir,'controller-public.json'),JSON.stringify(publicKey.export({format:'jwk'})),{flag:'wx'});
for(const [file,version,purpose] of [[base,'0.3.0','rollback'],[update,'0.3.1','upgrade']]){
  const h=createHash('sha256');let size=0;
  for await(const chunk of createReadStream(file)){size+=chunk.length;if(size>1024**3)throw Error('Setup exceeds limit');h.update(chunk);}
  const now=Date.now();
  const payload=Buffer.from(JSON.stringify({schema:1,product:'WOLF Browser',channel:'ci-only',architecture:'win-x64',version,purpose,size,sha256:h.digest('hex'),issuedAt:now,expiresAt:now+3600000}));
  const signature=sign('sha256',payload,{key:privateKey,padding:constants.RSA_PKCS1_PSS_PADDING,saltLength:32});
  await writeFile(join(dir,purpose+'.json'),JSON.stringify({payload:payload.toString('base64'),signature:signature.toString('base64')}),{flag:'wx'});
}
