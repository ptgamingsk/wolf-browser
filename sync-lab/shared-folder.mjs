// WOLF Sync Lab: encrypted snapshots in a user-selected, trusted shared directory.
// No cloud login, no profile access, no background tasks. Test data only.
import { randomUUID } from 'node:crypto';
import { lstat, readdir, open, rename, unlink, realpath } from 'node:fs/promises';
import { join } from 'node:path';
import { mergeBookmarks, sealBookmarks, openBookmarks } from './bookmarks.mjs';

const MAX_FILE = 2 * 1024 * 1024 + 48;
const MAX_DEVICES = 16;
const DEVICE = /^[a-f0-9]{32}$/;
const SNAPSHOT = /^wolf-([a-f0-9]{32})\.wbs$/;
export function newDeviceId() { return randomUUID().replaceAll('-', ''); }

async function readSnapshot(path, passphrase) {
  const info = await lstat(path);
  if (!info.isFile() || info.isSymbolicLink() || info.size > MAX_FILE) throw new Error('Invalid snapshot file');
  const handle = await open(path, 'r');
  try {
    const stat = await handle.stat();
    if (!stat.isFile() || stat.size > MAX_FILE) throw new Error('Invalid snapshot size');
    // Read a bounded buffer even if a cloud client replaces/grows a file.
    const bytes = Buffer.alloc(MAX_FILE + 1);
    let used = 0;
    while (used < bytes.length) {
      const {bytesRead} = await handle.read(bytes, used, bytes.length-used, used);
      if (!bytesRead) break;
      used += bytesRead;
    }
    if (used > MAX_FILE) throw new Error('Snapshot too large');
    return openBookmarks(bytes.subarray(0,used),passphrase);
  } finally { await handle.close(); }
}

export async function exchangeBookmarks({directory, deviceId, passphrase, local}) {
  if (typeof deviceId !== 'string' || !DEVICE.test(deviceId)) throw new Error('Invalid device ID');
  if (typeof directory !== 'string' || !directory) throw new Error('Select a dedicated directory');
  const root = await realpath(directory);
  if (!(await lstat(root)).isDirectory()) throw new Error('Not a directory');
  const entries = await readdir(root,{withFileTypes:true});
  const files = entries.filter(entry=>SNAPSHOT.test(entry.name));
  const filename = 'wolf-'+deviceId+'.wbs';
  if (files.length > MAX_DEVICES || (files.length === MAX_DEVICES && !files.some(x=>x.name===filename)))
    throw new Error('Too many device snapshots');
  let merged = mergeBookmarks(local,[]);
  // Authenticate all snapshots, including our own, before writing anything.
  for (const entry of files.sort((a,b)=>a.name.localeCompare(b.name))) {
    if (!entry.isFile() || entry.isSymbolicLink()) throw new Error('Unexpected snapshot type');
    merged = mergeBookmarks(merged,await readSnapshot(join(root,entry.name),passphrase));
  }
  const encrypted = sealBookmarks(merged,passphrase);
  const target = join(root,filename);
  const temp = join(root,'.wolf-'+randomUUID()+'.tmp');
  let handle;
  let created = false;
  try {
    handle = await open(temp,'wx',0o600);
    created = true;
    await handle.writeFile(encrypted);
    await handle.sync();
    await handle.close();
    handle = undefined;
    // Local filesystem atomic replacement; cloud clients may still have conflicts.
    // Never delete another device's snapshot or unrelated files.
    await rename(temp,target);
    created = false;
  } finally {
    if (handle) await handle.close();
    if (created) await unlink(temp).catch(()=>{});
  }
  return merged;
}
