import test from 'node:test';
import assert from 'node:assert/strict';
import { exportFolder, importFolder } from './gecko-bookmarks.mjs';
import { sealBookmarks, openBookmarks } from './bookmarks.mjs';
const a={url:'https://example.com/',title:'A'};
const b={url:'https://example.org/',title:'B'};
const secret='synthetic-integration-passphrase';
function profile(initial) {
  const nodes=initial.map((item,i)=>({...item,id:'b'+i,type:'bookmark'}));
  const api={
    get:async id=>[{id,type:'folder',title:id==='test-folder'?'WOLF Sync Lab':'Other',parentId:'toolbar_____'}],
    getChildren:async()=>nodes.map(x=>({...x})),
    create:async item=>{assert.equal(item.parentId,'test-folder'); nodes.push({...item,type:'bookmark'});}
  };
  return {nodes,api};
}
test('two synthetic API profiles exchange encrypted bookmarks without deletion',async()=>{
  const one=profile([a]), two=profile([b]);
  const wire=sealBookmarks(await exportFolder(one.api,'test-folder'),secret);
  assert.equal(await importFolder(two.api,'test-folder',openBookmarks(wire,secret)),1);
  assert.equal(await importFolder(two.api,'test-folder',openBookmarks(wire,secret)),0);
  const back=sealBookmarks(await exportFolder(two.api,'test-folder'),secret);
  assert.equal(await importFolder(one.api,'test-folder',openBookmarks(back,secret)),1);
  assert.deepEqual(await exportFolder(one.api,'test-folder'),[a,b]);
  assert.deepEqual(await exportFolder(two.api,'test-folder'),[b,a]);
});
test('invalid inputs never write; unrelated folders rejected',async()=>{
  const p=profile([a]);
  await assert.rejects(importFolder(p.api,'test-folder',[b,{url:'javascript:alert(1)',title:'Bad'}]));
  await assert.rejects(importFolder(p.api,'other-folder',[b]));
  await assert.rejects(importFolder(p.api,'toolbar_____',[b]));
  assert.equal(p.nodes.length,1);
});
test('existing titles and unsupported local entries remain unchanged',async()=>{
  const p=profile([a,{url:'file:///test',title:'Local only'}]);
  assert.deepEqual(await exportFolder(p.api,'test-folder'),[a]);
  assert.equal(await importFolder(p.api,'test-folder',[{...a,title:'Changed'},b,b]),1);
  assert.equal(p.nodes[0].title,'A');
  assert.equal(p.nodes[1].title,'Local only');
});
