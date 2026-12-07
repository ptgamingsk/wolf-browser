// Experimental adapter for the standard Firefox WebExtensions bookmarks API.
// Not registered, installed or invoked by WOLF Browser. Caller supplies a test API.
const LIMIT = 5000;
function validate(entry) {
  if (!entry || typeof entry.url !== 'string' || typeof entry.title !== 'string' ||
      entry.url.length > 4096 || entry.title.length > 1024) throw new Error('Invalid bookmark');
  const url = new URL(entry.url);
  if (!['http:', 'https:'].includes(url.protocol) || url.username || url.password)
    throw new Error('Unsupported bookmark URL');
  return {url:url.href, title:entry.title};
}
function folderId(id) {
  if (typeof id !== 'string' || !id || id.length > 256 ||
      ['root________','toolbar_____','menu________','unfiled_____','mobile______'].includes(id))
    throw new Error('Select a dedicated WOLF Sync folder');
}
async function folderChildren(api, id) {
  folderId(id);
  const nodes = await api.get(id);
  if (nodes.length !== 1 || nodes[0].type !== 'folder' ||
      nodes[0].title !== 'WOLF Sync Lab' || !nodes[0].parentId)
    throw new Error('Expected explicitly selected WOLF Sync Lab folder');
  const children = await api.getChildren(id);
  if (!Array.isArray(children) || children.length > LIMIT) throw new Error('Invalid folder size');
  return children;
}
export async function exportFolder(api, id) {
  const children = await folderChildren(api,id);
  const result = [];
  for (const node of children) {
    if (node.type !== 'bookmark') continue;
    try { result.push(validate(node)); } catch { /* Unsupported local URL stays local. */ }
  }
  return result;
}
export async function importFolder(api, id, entries) {
  if (!Array.isArray(entries) || entries.length > LIMIT) throw new Error('Invalid snapshot');
  const incoming = entries.map(validate); // Validate whole payload before any write.
  const children = await folderChildren(api,id);
  const urls = new Set((await exportFolder(api,id)).map(x=>x.url));
  const pending = [];
  for (const entry of incoming) {
    if (urls.has(entry.url)) continue;
    urls.add(entry.url);
    pending.push(entry);
  }
  if (children.length + pending.length > LIMIT) throw new Error('Folder would exceed limit');
  let added = 0;
  for (const entry of pending) {
    // Revalidate the chosen folder before each write. No update/remove calls.
    const current = await folderChildren(api,id);
    if (current.length >= LIMIT) throw new Error('Folder limit reached');
    if (current.some(node => {
      try { return node.type === 'bookmark' && validate(node).url === entry.url; }
      catch { return false; }
    })) continue;
    await api.create({parentId:id, title:entry.title, url:entry.url});
    added++;
  }
  return added;
}
