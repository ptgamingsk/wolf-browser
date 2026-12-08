// WOLF Cloud v1. No persistence of account password, refresh token or encryption phrase.
// Firebase Auth and Firestore REST; explicit manual sync, encrypted dedicated bookmarks only.
const MAX_TEXT=384*1024, MAX_CIPHER=MAX_TEXT+16, MAX_BOOKMARKS=2000;
const encoder=new TextEncoder(), decoder=new TextDecoder("utf-8",{fatal:true});
const UID=/^[A-Za-z0-9_-]{1,128}$/;
const TIME=/^\d{4}-\d\d-\d\dT\d\d:\d\d:\d\d(?:\.\d{1,9})?Z$/;
function fail(message) { throw new Error(message); }
function config(c) {
  if (!c || !/^[a-z][a-z0-9-]{4,28}[a-z0-9]$/.test(c.projectId) ||
      !/^AIza[A-Za-z0-9_-]{35}$/.test(c.apiKey)) fail("Cloud not configured");
  return {projectId:c.projectId,apiKey:c.apiKey};
}
export function normalize(items) {
  if (!Array.isArray(items)||items.length>MAX_BOOKMARKS) fail("Bookmark limit");
  return items.map(x=>{
    if(!x||typeof x.url!=="string"||typeof x.title!=="string"||x.url.length>4096||x.title.length>1024) fail("Invalid bookmark");
    const u=new URL(x.url);
    if(!["https:","http:"].includes(u.protocol)||u.username||u.password||u.href.length>4096) fail("Unsupported bookmark");
    return {url:u.href,title:x.title};
  });
}
export function merge(local,remote) {
  const found=new Map();
  for(const entry of [...normalize(local),...normalize(remote)]) if(!found.has(entry.url)) found.set(entry.url,entry);
  return normalize([...found.values()]);
}
function b64(bytes) {
  let s="";
  for(let i=0;i<bytes.length;i+=8192) s+=String.fromCharCode(...bytes.subarray(i,i+8192));
  return btoa(s);
}
function un64(value,max) {
  if(typeof value!=="string"||value.length>Math.ceil(max/3)*4||! /^(?:[A-Za-z0-9+/]{4})*(?:[A-Za-z0-9+/]{2}==|[A-Za-z0-9+/]{3}=)?$/.test(value)) fail("Invalid ciphertext");
  const out=Uint8Array.from(atob(value),c=>c.charCodeAt(0));
  if(out.length>max||b64(out)!==value) fail("Invalid ciphertext");
  return out;
}
function aad(project,uid) {
  if(!UID.test(uid)||!/^[a-z][a-z0-9-]{4,28}[a-z0-9]$/.test(project)) fail("Invalid identity");
  return encoder.encode("WOLF Cloud bookmarks v1:"+project+":"+uid);
}
async function derive(phrase,salt) {
  if(typeof phrase!=="string"||phrase.length<20||phrase.length>512) fail("Encryption phrase must have at least 20 characters");
  const bytes=encoder.encode(phrase);
  try {
    const input=await crypto.subtle.importKey("raw",bytes,"PBKDF2",false,["deriveKey"]);
    return await crypto.subtle.deriveKey({name:"PBKDF2",salt,iterations:600000,hash:"SHA-256"},input,{name:"AES-GCM",length:256},false,["encrypt","decrypt"]);
  } finally {bytes.fill(0);}
}
export async function seal(items,phrase,project,uid) {
  const data=encoder.encode(JSON.stringify(normalize(items)));
  if(data.length>MAX_TEXT) fail("Bookmark snapshot too large");
  const salt=crypto.getRandomValues(new Uint8Array(16)), iv=crypto.getRandomValues(new Uint8Array(12));
  try {
    const key=await derive(phrase,salt);
    const cipher=new Uint8Array(await crypto.subtle.encrypt({name:"AES-GCM",iv,additionalData:aad(project,uid),tagLength:128},key,data));
    return {schema:1,salt:b64(salt),iv:b64(iv),cipher:b64(cipher)};
  } finally {data.fill(0);}
}
export async function openSnapshot(snapshot,phrase,project,uid) {
  if(!snapshot||Object.keys(snapshot).sort().join(",")!=="cipher,iv,salt,schema"||snapshot.schema!==1) fail("Invalid snapshot");
  const salt=un64(snapshot.salt,16),iv=un64(snapshot.iv,12),cipher=un64(snapshot.cipher,MAX_CIPHER);
  if(salt.length!==16||iv.length!==12||cipher.length<18) fail("Invalid snapshot");
  const key=await derive(phrase,salt);
  const bytes=new Uint8Array(await crypto.subtle.decrypt({name:"AES-GCM",iv,additionalData:aad(project,uid),tagLength:128},key,cipher));
  try {return normalize(JSON.parse(decoder.decode(bytes)));}
  finally {bytes.fill(0);}
}
async function boundedJSON(response,max) {
  if(!response.body) fail("Missing response");
  const reader=response.body.getReader(), chunks=[];
  let length=0;
  try {
    while(true) {
      const {done,value}=await reader.read();
      if(done) break;
      length+=value.length;
      if(length>max) fail("Response too large");
      chunks.push(value);
    }
    const bytes=new Uint8Array(length);let off=0;
    for(const chunk of chunks){bytes.set(chunk,off);off+=chunk.length;}
    return JSON.parse(decoder.decode(bytes));
  } finally {await reader.cancel().catch(()=>{});}
}
export function makeCloud(configuration, transport=globalThis.fetch.bind(globalThis), clock=Date.now) {
  const c=config(configuration);
  const authRoot="https://identitytoolkit.googleapis.com/v1/accounts:";
  const root="https://firestore.googleapis.com/v1/projects/"+c.projectId+"/databases/(default)/documents/wolfCloud/";
  let session=null, busy=false;
  async function request(url,method,body,token,allowed=[]) {
    const headers={"Accept":"application/json"};
    if(body!==undefined) headers["Content-Type"]="application/json";
    if(token) headers.Authorization="Bearer "+token;
    const controller=new AbortController();
    const timer=setTimeout(()=>controller.abort(),30000);
    try {
      const response=await transport(url,{method,headers,body:body===undefined?undefined:JSON.stringify(body),credentials:"omit",cache:"no-store",redirect:"error",referrerPolicy:"no-referrer",signal:controller.signal});
      if(!response.ok&&!allowed.includes(response.status)){
        await response.body?.cancel().catch(()=>{});
        fail("Cloud HTTP "+response.status);
      }
      return {status:response.status,data:await boundedJSON(response,900*1024)};
    } finally {clearTimeout(timer);}
  }
  async function auth(action,body) {
    return (await request(authRoot+action+"?key="+encodeURIComponent(c.apiKey),"POST",body)).data;
  }
  function current(verified=true) {
    if(!session||session.expires<=clock()){session=null;fail("Sign in again");}
    if(verified&&!session.verified) fail("Verify email and sign in again");
    return session;
  }
  async function exclusive(fn) {
    if(busy) fail("Operation in progress");
    busy=true;
    try{return await fn();}
    finally{busy=false;}
  }
  async function login(email,password,register) {
    return exclusive(async()=>{
      if(session&&session.expires<=clock())session=null;
      if(session) fail("Sign out before switching accounts");
      if(typeof email!=="string"||email.length>254||!email.includes("@")||typeof password!=="string"||password.length<1||password.length>512||(register&&password.length<12)) fail("Invalid credentials");
      const data=await auth(register?"signUp":"signInWithPassword",{email,password,returnSecureToken:true});
      if(!UID.test(data.localId)||typeof data.idToken!=="string"||data.idToken.length>8192||data.idToken.length<32||!/^[A-Za-z0-9_.-]+$/.test(data.idToken)) fail("Invalid account response");
      const expires=Number(data.expiresIn);
      if(!Number.isFinite(expires)||expires<=60||expires>3600) fail("Invalid expiry");
      const result=await auth("lookup",{idToken:data.idToken});
      const account=result.users?.[0];
      if(!account||account.localId!==data.localId||typeof account.email!=="string"||account.email.length>254) fail("Invalid account identity");
      session={uid:data.localId,email:account.email,token:data.idToken,verified:account.emailVerified===true,expires:clock()+expires*1000-30000};
      if(register) {
        try{await auth("sendOobCode",{requestType:"VERIFY_EMAIL",idToken:session.token});}
        catch{ /* Account exists; user can explicitly resend. */ }
      }
      return {uid:session.uid,email:session.email,verified:session.verified};
    });
  }
  async function sync(local,phrase) {
    return exclusive(async()=>{
      const s=current(), url=root+s.uid;
      // Only the explicit dedicated-folder data is accepted. No background sync.
      let merged=normalize(local);
      for(let attempt=0;attempt<3;attempt++){
        const read=await request(url,"GET",undefined,s.token,[404]);
        let precondition="currentDocument.exists=false";
        if(read.status!==404){
          const d=read.data;
          if(typeof d.updateTime!=="string"||!TIME.test(d.updateTime)||Object.keys(d.fields??{}).sort().join(",")!=="cipher,iv,salt,schema") fail("Invalid cloud document");
          merged=merge(local,await openSnapshot({schema:Number(d.fields.schema.integerValue),salt:d.fields.salt.stringValue,iv:d.fields.iv.stringValue,cipher:d.fields.cipher.stringValue},phrase,c.projectId,s.uid));
          precondition="currentDocument.updateTime="+encodeURIComponent(d.updateTime);
        }
        const snap=await seal(merged,phrase,c.projectId,s.uid);
        const write=await request(url+"?"+precondition,"PATCH",{fields:{schema:{integerValue:"1"},salt:{stringValue:snap.salt},iv:{stringValue:snap.iv},cipher:{stringValue:snap.cipher}}},s.token,[409,412]);
        if(write.status===200) return merged;
        if(![409,412].includes(write.status)) fail("Unexpected cloud response");
      }
      fail("Concurrent update; try again");
    });
  }
  async function deleteCloudCopy(password) {
    return exclusive(async()=>{
      const s=current(), url=root+s.uid;
      if(typeof password!=="string"||password.length<1||password.length>512)fail("Invalid password");
      // Authenticate again for this destructive action; never persist the fresh token.
      const fresh=await auth("signInWithPassword",{email:s.email,password,returnSecureToken:true});
      if(fresh.localId!==s.uid||typeof fresh.idToken!=="string"||fresh.idToken.length<32||fresh.idToken.length>8192||!/^[A-Za-z0-9_.-]+$/.test(fresh.idToken))fail("Account mismatch");
      const lookup=await auth("lookup",{idToken:fresh.idToken});
      if(lookup.users?.[0]?.localId!==s.uid||lookup.users[0].emailVerified!==true)fail("Verify email");
      const read=await request(url,"GET",undefined,fresh.idToken,[404]);
      if(read.status===404)return false;
      if(typeof read.data.updateTime!=="string"||!TIME.test(read.data.updateTime))fail("Invalid revision");
      // No automatic retry: concurrent changes require a fresh user confirmation.
      await request(url+"?currentDocument.updateTime="+encodeURIComponent(read.data.updateTime),"DELETE",undefined,fresh.idToken);
      return true;
    });
  }
  return Object.freeze({
    signIn:(email,password)=>login(email,password,false),
    register:(email,password)=>login(email,password,true),
    status:()=>{try{const s=current(false);return {uid:s.uid,email:s.email,verified:s.verified};}catch{return null;}},
    resendVerification:()=>exclusive(async()=>{await auth("sendOobCode",{requestType:"VERIFY_EMAIL",idToken:current(false).token});}),
    resetPassword:email=>exclusive(async()=>{if(typeof email!=="string"||email.length>254||!email.includes("@"))fail("Invalid email");await auth("sendOobCode",{requestType:"PASSWORD_RESET",email});}),
    signOut:()=>{if(busy)fail("Operation in progress");session=null;},
    sync,deleteCloudCopy,
  });
}
