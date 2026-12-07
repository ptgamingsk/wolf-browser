// Experimental local-only WOLF Sync storage API. One vault, synthetic data only.
// TLS, remote hosting, account enrollment and production security are not provided.
import { createServer } from 'node:http';
import { createHash, timingSafeEqual, randomUUID } from 'node:crypto';
import { mkdir, lstat, open, rename, unlink, readdir, realpath } from 'node:fs/promises';
import { join } from 'node:path';

export const MAX_SNAPSHOT = 2 * 1024 * 1024 + 48;
const ID = /^[a-f0-9]{32}$/;
const HEX = /^[a-f0-9]{64}$/;
const hash = value => createHash('sha256').update(value).digest();
export const digestToken = value => hash(value).toString('hex');
function error(status) { return Object.assign(new Error('Request rejected'), {status}); }
function send(res, status, body, type='application/json') {
  res.writeHead(status, {'Content-Type':type, 'Cache-Control':'no-store',
    'X-Content-Type-Options':'nosniff', 'Content-Length':body.length});
  res.end(body);
}
const json = (res,status,value) => send(res,status,Buffer.from(JSON.stringify(value)));
function validSnapshot(buf) {
  return buf.length >= 50 && buf.length <= MAX_SNAPSHOT && buf.subarray(0,4).toString() === 'WBS1';
}
async function readFileBounded(path) {
  const stat = await lstat(path);
  if (!stat.isFile() || stat.isSymbolicLink() || stat.size > MAX_SNAPSHOT) throw error(500);
  const fd = await open(path,'r');
  try {
    const bytes = Buffer.alloc(MAX_SNAPSHOT+1);
    let used = 0;
    while (used < bytes.length) {
      const {bytesRead} = await fd.read(bytes,used,bytes.length-used,used);
      if (!bytesRead) break;
      used += bytesRead;
    }
    const result = bytes.subarray(0,used);
    if (!validSnapshot(result)) throw error(500);
    return result;
  } finally { await fd.close(); }
}
async function body(req) {
  const length = req.headers['content-length'];
  if (typeof length !== 'string' || !/^[0-9]{1,8}$/.test(length)) throw error(411);
  const size = Number(length);
  if (size > MAX_SNAPSHOT) throw error(413);
  if (size < 50 || req.headers['content-type'] !== 'application/octet-stream') throw error(400);
  const chunks = [];
  let used = 0;
  for await (const chunk of req) {
    used += chunk.length;
    if (used > size || used > MAX_SNAPSHOT) throw error(413);
    chunks.push(chunk);
  }
  const bytes = Buffer.concat(chunks,used);
  if (used !== size || !validSnapshot(bytes)) throw error(400);
  return bytes;
}
export async function createVault({directory, devices}) {
  if (!devices || typeof devices !== 'object' || Array.isArray(devices)) throw new Error('Invalid credentials');
  const records = Object.entries(devices);
  if (!records.length || records.length > 16 || records.some(([id,hex])=>!ID.test(id)||typeof hex!=='string'||!HEX.test(hex)) ||
      new Set(records.map(([,hex])=>hex)).size !== records.length) throw new Error('Invalid device credentials');
  const credentials = records.map(([id,hex])=>[id,Buffer.from(hex,'hex')]);
  await mkdir(directory,{recursive:true,mode:0o700});
  const info = await lstat(directory);
  if (!info.isDirectory() || info.isSymbolicLink()) throw new Error('Invalid vault directory');
  const root = await realpath(directory);
  const active = new Set();
  const server = createServer({requestTimeout:15000,headersTimeout:10000,maxHeaderSize:8192}, async (req,res)=>{
    try {
      // Only a private local lab. No cross-origin browser requests.
      if (req.headers.origin || req.headers.host !== server.address()?.address+':'+server.address()?.port) throw error(403);
      const auth = req.headers.authorization;
      if (typeof auth !== 'string' || !/^Bearer [a-f0-9]{64}$/.test(auth)) throw error(401);
      const digest = hash(auth.slice(7));
      let device;
      for (const [id,secret] of credentials) if (timingSafeEqual(digest,secret)) device=id;
      if (!device) throw error(401);
      if (req.method==='GET' && req.url==='/v1/snapshots') {
        const files = await readdir(root,{withFileTypes:true});
        const ids = files.filter(f=>f.isFile() && /^[a-f0-9]{32}\.wbs$/.test(f.name))
          .map(f=>f.name.slice(0,32)).filter(id=>credentials.some(([known])=>known===id)).sort();
        return json(res,200,{devices:ids});
      }
      const match = /^\/v1\/snapshots\/([a-f0-9]{32})$/.exec(req.url);
      if (!match) throw error(404);
      const id = match[1];
      if (!credentials.some(([known])=>known===id)) throw error(404);
      const path = join(root,id+'.wbs');
      if (req.method==='GET') {
        try { return send(res,200,await readFileBounded(path),'application/octet-stream'); }
        catch(e) { if(e.code==='ENOENT') throw error(404); throw e; }
      }
      if(req.method!=='PUT') throw error(405);
      if(device!==id) throw error(403);
      if(active.has(id)) throw error(409);
      active.add(id);
      let tmp, fd;
      try {
        const bytes=await body(req);
        tmp=join(root,'.'+randomUUID()+'.tmp');
        fd=await open(tmp,'wx',0o600);
        await fd.writeFile(bytes);
        await fd.sync();
        await fd.close(); fd=undefined;
        await rename(tmp,path); tmp=undefined;
        return json(res,200,{stored:true});
      } finally {
        active.delete(id);
        if(fd) await fd.close().catch(()=>{});
        if(tmp) await unlink(tmp).catch(()=>{});
      }
    } catch(e) {
      if(!res.headersSent && !res.destroyed) {
        res.setHeader('Connection','close');
        json(res,e.status || 500,{error:'Request rejected'});
      }
    }
  });
  server.maxConnections=32;
  // This deliberately cannot bind a public interface.
  await new Promise((resolve,reject)=>{
    server.once('error',reject);
    server.listen(0,'127.0.0.1',()=>{server.removeListener('error',reject);resolve();});
  });
  return {server, endpoint:'http://127.0.0.1:'+server.address().port};
}
