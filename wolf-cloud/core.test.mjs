import test from "node:test";
import assert from "node:assert/strict";
import {makeCloud,seal,openSnapshot,merge} from "./core.mjs";
const projectId="wolf-cloud-test", apiKey="AIza"+"A".repeat(35), phrase="synthetic encryption phrase only";
const A={url:"https://example.com/",title:"one"},B={url:"https://example.org/",title:"two"};
const json=(data,status=200)=>new Response(JSON.stringify(data),{status,headers:{"Content-Type":"application/json"}});
function fake(){
  let doc=null,revision=0,conflict=false;
  const calls=[];
  const transport=async(url,options)=>{
    const u=new URL(url), body=options.body?JSON.parse(options.body):null;
    calls.push({url,method:options.method,body,auth:options.headers.Authorization});
    assert.equal(options.credentials,"omit");assert.equal(options.redirect,"error");
    if(u.host==="identitytoolkit.googleapis.com"){
      if(u.pathname.endsWith(":signInWithPassword")&&body.password==="wrong")return json({error:{}},400);
      if(u.pathname.endsWith(":signInWithPassword")||u.pathname.endsWith(":signUp"))
        return json({localId:body.email.startsWith("other")?"other":"owner",idToken:"token."+body.email.split("@")[0]+".".padEnd(40,"x"),expiresIn:"3600"});
      if(u.pathname.endsWith(":lookup"))return json({users:[{localId:body.idToken.includes("other")?"other":"owner",email:body.idToken.includes("other")?"other@example.com":"owner@example.com",emailVerified:!body.idToken.includes("unverified")}]});
      if(u.pathname.endsWith(":sendOobCode"))return json({});
    }
    assert.equal(u.host,"firestore.googleapis.com");
    const uid=u.pathname.split("/").at(-1);
    if(uid!=="owner"||!options.headers.Authorization?.startsWith("Bearer token.owner."))return json({error:{}},403);
    if(options.method==="GET")return doc?json(doc):json({error:{}},404);
    if(options.method==="DELETE"){
      if(conflict){conflict=false;return json({error:{}},412);}
      if(!doc||u.searchParams.get("currentDocument.updateTime")!==doc.updateTime)return json({error:{}},412);
      doc=null;return json({});
    }
    if(options.method==="PATCH"){
      if(conflict){conflict=false;return json({error:{}},412);}
      if(doc?u.searchParams.get("currentDocument.updateTime")!==doc.updateTime:u.searchParams.get("currentDocument.exists")!=="false")return json({error:{}},412);
      doc={fields:body.fields,updateTime:"2026-01-01T00:00:"+String(++revision).padStart(2,"0")+"Z"};
      return json(doc);
    }
    throw Error("Unexpected request");
  };
  return {transport,calls,get doc(){return doc;},conflict(){conflict=true;}};
}
test("encrypted snapshot authenticates account and project, rejects wrong phrase and corruption",async()=>{
  const s=await seal([A],phrase,projectId,"owner");
  assert.deepEqual(await openSnapshot(s,phrase,projectId,"owner"),[A]);
  assert.notEqual(s.cipher,(await seal([A],phrase,projectId,"owner")).cipher);
  await assert.rejects(openSnapshot(s,"incorrect long synthetic phrase",projectId,"owner"));
  await assert.rejects(openSnapshot(s,phrase,projectId,"other"));
  await assert.rejects(openSnapshot({...s,cipher:"AAAA"},phrase,projectId,"owner"));
  assert.deepEqual(merge([A],[A,B]),[A,B]);
});
test("two sessions exchange encrypted bookmarks, conditional retry, wrong phrase prevents writes",async()=>{
  const mock=fake(),one=makeCloud({projectId,apiKey},mock.transport),two=makeCloud({projectId,apiKey},mock.transport);
  await one.signIn("owner@example.com","synthetic-password");
  assert.deepEqual(await one.sync([A],phrase),[A]);
  await two.signIn("owner@example.com","synthetic-password");
  mock.conflict();assert.deepEqual(await two.sync([B],phrase),[B,A]);
  assert.deepEqual(await one.sync([A],phrase),[A,B]);
  const before=JSON.stringify(mock.doc);
  await assert.rejects(two.sync([B],"incorrect long synthetic phrase"));
  assert.equal(JSON.stringify(mock.doc),before);
  assert(!JSON.stringify(mock.doc).includes("example.com"));
  assert(!JSON.stringify(mock.calls.filter(c=>c.url.includes("firestore"))).includes(phrase));
  two.signOut();await assert.rejects(two.sync([],phrase),/Sign in/);
});
test("verified account required, no cross-user data, no silent reauthentication",async()=>{
  const mock=fake();let now=1000;
  const one=makeCloud({projectId,apiKey},mock.transport,()=>now);
  await one.register("unverified@example.com","synthetic-password");
  await one.resendVerification();
  await assert.rejects(one.sync([A],phrase),/Verify email/);
  one.signOut();await one.signIn("other@example.com","synthetic-password");
  await assert.rejects(one.sync([A],phrase),/403/);
  now+=3600000;assert.equal(one.status(),null);
  await assert.rejects(one.sync([],phrase),/Sign in/);
  assert.throws(()=>makeCloud(null,mock.transport),/not configured/);
});

test("cloud snapshot deletion requires fresh password and exact revision; no retry on conflict",async()=>{
  const mock=fake(),c=makeCloud({projectId,apiKey},mock.transport);
  await c.signIn("owner@example.com","synthetic-password");
  await c.sync([A],phrase);
  const original=JSON.stringify(mock.doc);
  await assert.rejects(c.deleteCloudCopy("wrong"),/400/);
  assert.equal(JSON.stringify(mock.doc),original);
  mock.conflict();await assert.rejects(c.deleteCloudCopy("synthetic-password"),/412/);
  assert.equal(JSON.stringify(mock.doc),original);
  assert.equal(await c.deleteCloudCopy("synthetic-password"),true);
  assert.equal(mock.doc,null);
  assert.equal(await c.deleteCloudCopy("synthetic-password"),false);
  c.signOut();await assert.rejects(c.deleteCloudCopy("synthetic-password"),/Sign in/);
});
