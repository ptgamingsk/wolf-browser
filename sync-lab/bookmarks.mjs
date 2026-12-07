// Experimental WOLF Sync core. Synthetic bookmarks only, no Gecko integration.
// Node.js standard library; no network, profile access or third-party dependency.
import { randomBytes, scryptSync, createCipheriv, createDecipheriv } from 'node:crypto';

const MAX_BYTES = 2 * 1024 * 1024;
const MAX_BOOKMARKS = 5000;
const AAD = Buffer.from('WOLF Sync Lab bookmarks v1');
function normalize(items) {
  if (!Array.isArray(items) || items.length > MAX_BOOKMARKS) throw new Error('Invalid bookmark list');
  return items.map(item => {
    if (!item || typeof item.url !== 'string' || typeof item.title !== 'string' ||
        item.url.length > 4096 || item.title.length > 1024) throw new Error('Invalid bookmark');
    const url = new URL(item.url);
    if (!['http:', 'https:'].includes(url.protocol) || url.username || url.password)
      throw new Error('Unsupported bookmark URL');
    return { url: url.href, title: item.title };
  });
}
function key(passphrase, salt) {
  if (typeof passphrase !== 'string' || passphrase.length < 16 || passphrase.length > 512)
    throw new Error('Invalid passphrase length');
  return scryptSync(passphrase, salt, 32, { N: 32768, r: 8, p: 1, maxmem: 64 * 1024 * 1024 });
}
export function mergeBookmarks(local, remote) {
  // Add-only: existing local titles win. No deletion or profile writes.
  const result = new Map();
  for (const entry of [...normalize(local), ...normalize(remote)]) {
    if (!result.has(entry.url)) result.set(entry.url, entry);
    if (result.size > MAX_BOOKMARKS) throw new Error('Too many merged bookmarks');
  }
  return [...result.values()];
}
export function sealBookmarks(items, passphrase) {
  const payload = Buffer.from(JSON.stringify(normalize(items)), 'utf8');
  if (payload.length > MAX_BYTES) throw new Error('Payload too large');
  const salt = randomBytes(16), nonce = randomBytes(12);
  const secret = key(passphrase, salt);
  try {
    const cipher = createCipheriv('aes-256-gcm', secret, nonce);
    cipher.setAAD(AAD);
    const encrypted = Buffer.concat([cipher.update(payload), cipher.final()]);
    return Buffer.concat([Buffer.from('WBS1'), salt, nonce, cipher.getAuthTag(), encrypted]);
  } finally { secret.fill(0); }
}
export function openBookmarks(snapshot, passphrase) {
  if (!Buffer.isBuffer(snapshot) || snapshot.length < 50 || snapshot.length > MAX_BYTES + 48 ||
      snapshot.subarray(0, 4).toString() !== 'WBS1') throw new Error('Invalid snapshot');
  const secret = key(passphrase, snapshot.subarray(4, 20));
  try {
    const decipher = createDecipheriv('aes-256-gcm', secret, snapshot.subarray(20, 32));
    decipher.setAAD(AAD);
    decipher.setAuthTag(snapshot.subarray(32, 48));
    const plaintext = Buffer.concat([decipher.update(snapshot.subarray(48)), decipher.final()]);
    try { return normalize(JSON.parse(plaintext.toString('utf8'))); }
    finally { plaintext.fill(0); }
  } finally { secret.fill(0); }
}
