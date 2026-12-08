// Native settings actions. No cloud requests without explicit user action and configured provider.
import { Preferences } from "chrome://global/content/preferences/Preferences.mjs";
import { SettingGroupManager } from "chrome://browser/content/preferences/config/SettingGroupManager.mjs";
import { makeCloud } from "chrome://browser/content/preferences/config/wolf-cloud-core.mjs";
import { CLOUD_CONFIG } from "chrome://browser/content/preferences/config/wolf-cloud-config.mjs";
const { PlacesUtils } = ChromeUtils.importESModule("resource://gre/modules/PlacesUtils.sys.mjs");
const locale=Services.locale.appLocaleAsBCP47.split("-")[0];
const strings={
  sk:{
    unavailable:"Cloud zatiaľ nie je pripojený. Nezadávaj skutočné prihlasovacie údaje.",
    credentials:"Zadaj e-mail a heslo svojho WOLF Account. Pri registrácii použi nové unikátne heslo (min. 12 znakov).",
    registered:"Účet bol vytvorený. Over e-mail pomocou doručenej správy. Ak neprišla, použi opätovné odoslanie. Potom sa odhlás a prihlás znova.",
    verify:"E-mail ešte nie je overený. Over ho, potom sa odhlás a znova prihlás.",
    signedIn:"Prihlásený účet:",signedOut:"Nie si prihlásený.",sent:"Požiadavka na e-mail bola odoslaná.",
    email:"Zadaj e-mail účtu WOLF.",phrase:"Zadaj samostatnú šifrovaciu frázu (min. 20 znakov). Musí byť rovnaká na všetkých zariadeniach. Nepouži heslo účtu. Bez frázy sa záložky nedajú obnoviť.",
    consent:"Synchronizuje sa iba priečinok WOLF Sync (HTTP/S záložky). Prvýkrát sa vytvorí v Ostatných záložkách. Zmazania sa zatiaľ neprenášajú. Pokračovať?",
    prepared:"Priečinok WOLF Sync je pripravený v Ostatných záložkách. Pridaj doň testovacie záložky.",success:"Synchronizácia dokončená. Počet záložiek:",
    failure:"Operácia nebola dokončená. Skontroluj prihlásenie, sieť a šifrovaciu frázu. Žiadne heslo ani fráza sa neuložili.",
    different:"Tento profil už má priečinok priradený inému WOLF účtu. Použi samostatný profil.",
  },
  cs:{
    unavailable:"Cloud zatím není připojen. Nezadávej skutečné přihlašovací údaje.",
    credentials:"Zadej e-mail a heslo WOLF Account. Pro registraci použij nové unikátní heslo (min. 12 znaků).",
    registered:"Účet byl vytvořen. Ověř e-mail; případně odešli zprávu znovu. Potom se odhlas a znovu přihlas.",
    verify:"E-mail není ověřený. Ověř ho, odhlas se a znovu se přihlas.",
    signedIn:"Přihlášený účet:",signedOut:"Nejsi přihlášen.",sent:"Požadavek na e-mail byl odeslán.",
    email:"Zadej e-mail účtu WOLF.",phrase:"Zadej samostatnou šifrovací frázi (min. 20 znaků), stejnou na všech zařízeních. Nepoužívej heslo účtu. Bez fráze záložky nelze obnovit.",
    consent:"Synchronizuje se pouze složka WOLF Sync (HTTP/S záložky) v Ostatních záložkách. Smazání se zatím nepřenáší. Pokračovat?",
    prepared:"Složka WOLF Sync je připravena v Ostatních záložkách. Přidej testovací záložky.",success:"Synchronizace dokončena. Počet záložek:",
    failure:"Operace nebyla dokončena. Zkontroluj přihlášení, síť a šifrovací frázi. Heslo ani fráze nebyly uloženy.",
    different:"Tento profil již má složku pro jiný účet WOLF. Použij samostatný profil.",
  },
  en:{
    unavailable:"Cloud is not connected yet. Do not enter real credentials.",
    credentials:"Enter your WOLF Account email and password. For registration use a new unique password (at least 12 characters).",
    registered:"Account created. Verify your email; resend if necessary. Then sign out and sign in again.",
    verify:"Email is not verified. Verify it, sign out, then sign in again.",
    signedIn:"Signed-in account:",signedOut:"Not signed in.",sent:"Email request sent.",
    email:"Enter your WOLF Account email.",phrase:"Enter a separate encryption phrase (at least 20 characters), identical on all devices. Do not reuse the account password. Without this phrase bookmarks cannot be recovered.",
    consent:"Only the WOLF Sync folder in Other Bookmarks is synchronized (HTTP/S bookmarks). Deletions do not propagate yet. Continue?",
    prepared:"The WOLF Sync folder is ready in Other Bookmarks. Add test bookmarks there.",success:"Sync finished. Bookmark count:",
    failure:"Operation not completed. Check your account, network and encryption phrase. No password or phrase was stored.",
    different:"This profile is already bound to another WOLF account. Use a separate profile.",
  },
}[locale]??null;
const s=strings??{unavailable:"Cloud is not connected.",credentials:"WOLF Account email and password",registered:"Verify your email and sign in again.",verify:"Verify email and sign in again.",signedIn:"Account:",signedOut:"Not signed in.",sent:"Email requested.",email:"Email",phrase:"Separate encryption phrase, at least 20 characters.",consent:"Sync the dedicated WOLF Sync bookmark folder only?",prepared:"WOLF Sync folder created.",success:"Synced:",failure:"Operation failed.",different:"Use a separate profile."};
let cloud=null, pending=false;
function alert(message){ Services.prompt.alert(window,"WOLF Account / WOLF Sync",message); }
function client(){
  if(!CLOUD_CONFIG){alert(s.unavailable);return null;}
  if(!cloud)cloud=makeCloud(CLOUD_CONFIG,window.fetch.bind(window));
  return cloud;
}
function action(fn){return async()=>{
  if(pending)return;
  pending=true;
  try {const c=client();if(c)await fn(c);}
  catch{alert(s.failure);}
  finally{pending=false;}
};}
function status(c){const a=c.status();alert(a?s.signedIn+" "+a.email+(a.verified?"":"\n"+s.verify):s.signedOut);}
async function login(c,register){
  if(c.status()){status(c);return;}
  const email={value:""},password={value:""};
  try{
    if(!Services.prompt.promptUsernameAndPassword(window,"WOLF Account",s.credentials,email,password,null,{value:false}))return;
    const a=await (register?c.register(email.value,password.value):c.signIn(email.value,password.value));
    alert(register?s.registered:(a.verified?s.signedIn+" "+a.email:s.verify));
  }finally{password.value="";}
}
const GUID="wolfCloud___", BIND="wolf.cloud.folderOwner";
async function folder(c){
  const a=c.status();
  if(!a?.verified){alert(a?s.verify:s.signedOut);return null;}
  const owner=CLOUD_CONFIG.projectId+":"+a.uid;
  const previous=Services.prefs.getStringPref(BIND,"");
  if(previous&&previous!==owner){alert(s.different);return null;}
  const b=PlacesUtils.bookmarks;
  let f=await b.fetch(GUID);
  // An existing unbound folder is never automatically adopted.
  if((f&&!previous)||(f&&(f.type!==b.TYPE_FOLDER||f.parentGuid!==b.unfiledGuid||f.title!=="WOLF Sync")))throw Error("Unexpected folder");
  if(!previous)Services.prefs.setStringPref(BIND,owner);
  if(!f)f=await b.insert({guid:GUID,parentGuid:b.unfiledGuid,type:b.TYPE_FOLDER,title:"WOLF Sync"});
  return f;
}
async function localBookmarks(){
  const b=PlacesUtils.bookmarks,db=await PlacesUtils.promiseDBConnection();
  const rows=await db.executeCached("SELECT child.type AS kind, child.title AS title, place.url AS url FROM moz_bookmarks AS parent JOIN moz_bookmarks AS child ON child.parent=parent.id LEFT JOIN moz_places AS place ON place.id=child.fk WHERE parent.guid=:guid ORDER BY child.position",{guid:GUID});
  if(rows.length>2000)throw Error("Folder limit");
  return rows.map(row=>{
    if(Number(row.getResultByName("kind"))!==Number(b.TYPE_BOOKMARK))throw Error("Only flat bookmarks supported");
    return {url:row.getResultByName("url"),title:row.getResultByName("title")??""};
  });
}
async function sync(c){
  if(!Services.prompt.confirm(window,"WOLF Sync",s.consent))return;
  if(!await folder(c))return;
  const phrase={value:""};
  try{
    if(!Services.prompt.promptPassword(window,"WOLF Sync",s.phrase,phrase,null,{value:false}))return;
    const merged=await c.sync(await localBookmarks(),phrase.value);
    const b=PlacesUtils.bookmarks,seen=new Set((await localBookmarks()).map(x=>new URL(x.url).href));
    for(const entry of merged){
      if(!seen.has(entry.url)){
        await b.insert({parentGuid:GUID,url:entry.url,title:entry.title});
        seen.add(entry.url);
      }
    }
    Services.prefs.setStringPref("wolf.cloud.lastSync",new Date().toISOString());
    alert(s.success+" "+merged.length);
  }finally{phrase.value="";}
}
const actions=[
  ["wolfAccountSignIn","wolf-account-signin",action(c=>login(c,false))],
  ["wolfAccountRegister","wolf-account-register",action(c=>login(c,true))],
  ["wolfAccountStatus","wolf-account-status",action(c=>status(c))],
  ["wolfAccountVerify","wolf-account-verify",action(async c=>{await c.resendVerification();alert(s.sent);})],
  ["wolfAccountReset","wolf-account-reset",action(async c=>{const email={value:""};if(Services.prompt.prompt(window,"WOLF Account",s.email,email,null,{value:false})){await c.resetPassword(email.value);alert(s.sent);}})],
  ["wolfAccountSignOut","wolf-account-signout",action(c=>{c.signOut();alert(s.signedOut);})],
  ["wolfCloudFolder","wolf-cloud-folder",action(async c=>{if(Services.prompt.confirm(window,"WOLF Sync",s.consent)&&await folder(c))alert(s.prepared);})],
  ["wolfCloudSync","wolf-cloud-sync",action(sync)],
];
for(const [id,,onUserClick] of actions)Preferences.addSetting({id,onUserClick});
function links(entries){return entries.map(([id,l10nId])=>({id,control:"moz-box-link",l10nId}));}
Preferences.addSetting({id:"wolfAccountConnection"});
Preferences.addSetting({id:"wolfSyncConnectionStatus"});
Preferences.addSetting({id:"wolfSyncDataScope"});
SettingGroupManager.registerGroup("wolfAccountStatus",{
  l10nId:"wolf-account-group",headingLevel:2,card:"always",
  items:[{id:"wolfAccountConnection",control:"moz-box-item",l10nId:CLOUD_CONFIG?"wolf-cloud-configured":"wolf-cloud-unconfigured"},...links(actions.slice(0,6))],
});
SettingGroupManager.registerGroup("wolfSyncStatus",{
  l10nId:"wolf-sync-group",headingLevel:2,card:"always",
  items:[
    {id:"wolfSyncConnectionStatus",control:"moz-box-item",l10nId:"wolf-sync-connection"},
    {id:"wolfSyncDataScope",control:"moz-box-item",l10nId:"wolf-sync-scope"},
    ...links(actions.slice(6)),
  ],
});
