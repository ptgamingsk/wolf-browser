// Lab client; the encryption passphrase never enters an HTTP request.
import { mergeBookmarks, sealBookmarks, openBookmarks } from './bookmarks.mjs';
import { MAX_SNAPSHOT } from './vault-server.mjs';
const ID=/^[a-f0-9]{32}$/;
async function bounded(response,max) {
  const reader=response.body.getReader();
  const chunks=[]; let size=0;
  try {
    while(true) {
      const {done,value}=await reader.read();
      if(done) break;
      size+=value.length;
      if(size>max) throw new Error('Response too large');
      chunks.push(Buffer.from(value));
    }
    return Buffer.concat(chunks,size);
  } finally { await reader.cancel().catch(()=>{}); }
}
export async function exchangeVault({endpoint,deviceId,token,passphrase,local}) {
  const url=new URL(endpoint);
  if(url.protocol!=='http:'||url.hostname!=='127.0.0.1'||!url.port||url.username||url.password||
     url.pathname!=='/'||url.search||url.hash) throw new Error('Local lab endpoint required');
  if(!ID.test(deviceId)||typeof token!=='string'||! /^[a-f0-9]{64}$/.test(token)) throw new Error('Invalid device credentials');
  async function request(path,options={}) {
    const response=await fetch(url.origin+path,{...options,redirect:'error',signal:AbortSignal.timeout(15000),
      headers:{...options.headers,Authorization:'Bearer '+token}});
    if(!response.ok) { await response.body?.cancel(); throw new Error('Vault HTTP '+response.status); }
    return response;
  }
  const listing=JSON.parse((await bounded(await request('/v1/snapshots'),4096)).toString('utf8'));
  if(!Array.isArray(listing.devices)||listing.devices.length>16||listing.devices.some(id=>typeof id!=='string'||!ID.test(id))||
    new Set(listing.devices).size!==listing.devices.length) throw new Error('Invalid vault listing');
  let merged=mergeBookmarks(local,[]);
  for(const id of listing.devices) {
    const bytes=await bounded(await request('/v1/snapshots/'+id),MAX_SNAPSHOT);
    merged=mergeBookmarks(merged,openBookmarks(bytes,passphrase));
  }
  const snapshot=sealBookmarks(merged,passphrase);
  const result=await request('/v1/snapshots/'+deviceId,{method:'PUT',headers:{'Content-Type':'application/octet-stream'},body:snapshot});
  await bounded(result,4096);
  return merged;
}
