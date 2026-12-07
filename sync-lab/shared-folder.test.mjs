import test from 'node:test';
import assert from 'node:assert/strict';
import { mkdtemp, rm, readdir, readFile, writeFile } from 'node:fs/promises';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { exchangeBookmarks, newDeviceId } from './shared-folder.mjs';
import { exportFolder, importFolder } from './gecko-bookmarks.mjs';
const a={url:'https://example.com/',title:'A'};
const b={url:'https://example.org/',title:'B'};
const secret='synthetic-shared-directory-passphrase';
async function fixture(t) {
  const directory=await mkdtemp(join(tmpdir(),'wolf-sync-lab-'));
  t.after(()=>rm(directory,{recursive:true,force:true}));
  return directory;
}
function profile(initial) {
  const nodes=initial.map(x=>({...x,type:'bookmark'}));
  return {
    get:async()=>[{id:'test-folder',type:'folder',title:'WOLF Sync Lab',parentId:'toolbar_____'}],
    getChildren:async()=>nodes.map(x=>({...x})),
    create:async item=>{assert.equal(item.parentId,'test-folder');nodes.push({...item,type:'bookmark'});}
  };
}
async function cycle(directory,deviceId,api) {
  const local=await exportFolder(api,'test-folder');
  const merged=await exchangeBookmarks({directory,deviceId,passphrase:secret,local});
  return importFolder(api,'test-folder',merged);
}
test('two simulated Gecko profiles exchange encrypted files in a real directory',async t=>{
  const directory=await fixture(t), d1=newDeviceId(), d2=newDeviceId();
  const one=profile([a]), two=profile([b]);
  assert.equal(await cycle(directory,d1,one),0);
  assert.equal(await cycle(directory,d2,two),1);
  assert.equal(await cycle(directory,d1,one),1);
  assert.equal(await cycle(directory,d2,two),0);
  assert.deepEqual(await exportFolder(one,'test-folder'),[a,b]);
  assert.deepEqual(await exportFolder(two,'test-folder'),[b,a]);
  const files=await readdir(directory);
  assert.equal(files.length,2);
  for(const file of files) assert.equal((await readFile(join(directory,file))).includes(Buffer.from(a.url)),false);
});
test('wrong phrase or corruption leaves all snapshot files unchanged',async t=>{
  const directory=await fixture(t), d1=newDeviceId(), d2=newDeviceId();
  await exchangeBookmarks({directory,deviceId:d1,passphrase:secret,local:[a]});
  const filename='wolf-'+d1+'.wbs', path=join(directory,filename);
  const original=await readFile(path);
  await assert.rejects(exchangeBookmarks({directory,deviceId:d2,passphrase:'different-test-passphrase',local:[b]}));
  assert.deepEqual(await readdir(directory),[filename]);
  assert.deepEqual(await readFile(path),original);
  const damaged=Buffer.from(original);damaged[damaged.length-1]^=1;
  await writeFile(path,damaged);
  await assert.rejects(exchangeBookmarks({directory,deviceId:d2,passphrase:secret,local:[b]}));
  assert.deepEqual(await readdir(directory),[filename]);
  assert.deepEqual(await readFile(path),damaged);
});
test('rejects traversal device IDs and preserves unrelated files',async t=>{
  const directory=await fixture(t);
  await writeFile(join(directory,'keep.txt'),'keep');
  await assert.rejects(exchangeBookmarks({directory,deviceId:'../escape',passphrase:secret,local:[a]}));
  await exchangeBookmarks({directory,deviceId:newDeviceId(),passphrase:secret,local:[a]});
  assert.equal(await readFile(join(directory,'keep.txt'),'utf8'),'keep');
});
