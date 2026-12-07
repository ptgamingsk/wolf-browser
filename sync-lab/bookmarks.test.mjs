import test from 'node:test';
import assert from 'node:assert/strict';
import { mergeBookmarks, sealBookmarks, openBookmarks } from './bookmarks.mjs';

const pass = 'synthetic-only-test-passphrase';
const a = {url:'https://example.com/', title:'Local'};
const b = {url:'https://example.org/', title:'Remote'};

test('encrypted round trip and randomized snapshots', () => {
  const first = sealBookmarks([a,b],pass);
  const second = sealBookmarks([a,b],pass);
  assert.deepEqual(openBookmarks(first,pass),[a,b]);
  assert.notDeepEqual(first,second);
  assert.equal(first.includes(Buffer.from(a.url)),false);
  assert.deepEqual(openBookmarks(sealBookmarks([],pass),pass),[]);
});
test('wrong password and modified ciphertext fail closed', () => {
  const encrypted = sealBookmarks([a],pass);
  assert.throws(()=>openBookmarks(encrypted,'different-test-passphrase'));
  const modified = Buffer.from(encrypted);
  modified[modified.length-1] ^= 1;
  assert.throws(()=>openBookmarks(modified,pass));
  assert.throws(()=>openBookmarks(encrypted.subarray(0,20),pass));
});
test('merge is additive, retains local titles and does not mutate input', () => {
  const local = [a], remote = [{...a,title:'Changed elsewhere'},b,b];
  assert.deepEqual(mergeBookmarks(local,remote),[a,b]);
  assert.deepEqual(local,[a]);
  assert.deepEqual(mergeBookmarks(mergeBookmarks(local,remote),remote),[a,b]);
});
test('reject invalid and dangerous inputs', () => {
  for (const url of ['javascript:alert(1)','file:///tmp/test','https://user:pass@example.com/'])
    assert.throws(()=>sealBookmarks([{url,title:'Test'}],pass));
  assert.throws(()=>sealBookmarks([a],'short'));
  assert.throws(()=>mergeBookmarks([],Array(5001).fill(a)));
  assert.throws(()=>openBookmarks(Buffer.alloc(2*1024*1024+49),pass));
});
