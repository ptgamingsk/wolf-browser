/* WOLF start-page UI. Web APIs only, no browser chrome privileges. */
(() => {
  "use strict";
  const $ = id => document.getElementById(id);
  const links = $("wolf-links");
  const opts = $("wolf-options");
  const sk = document.documentElement.lang !== "cs";
  const text = (a,b) => sk ? a : b;
  const KEY = "wolf.start.v1";
  const THEMES = ["wolf", "dark", "ice"];
  const defaults = Array.from(links.querySelectorAll("a"), a => ({
    name: a.textContent.trim().replace(/^[G▶KDfM]\s*(?=Google|YouTube|Kick|Discord|Facebook|Gmail)/,""),
    url: a.href
  }));
  function safeLink(raw) {
    if (!raw || typeof raw.name !== "string" || typeof raw.url !== "string") return null;
    const name = raw.name.trim().slice(0,40);
    if (!name || raw.url.length > 2048) return null;
    try {
      const url = new URL(raw.url);
      if (!["https:", "http:"].includes(url.protocol) || url.username || url.password) return null;
      return {name,url:url.href};
    } catch { return null; }
  }
  function clean(raw) {
    return {
      theme: THEMES.includes(raw?.theme) ? raw.theme : "wolf",
      links: Array.isArray(raw?.links) ? raw.links.slice(0,16).map(safeLink).filter(Boolean) : defaults.map(x=>({...x}))
    };
  }
  const internal = location.protocol === "about:";
  let state = clean(null);
  let pending = Promise.resolve();
  let saveRevision = 0;
  async function read() {
    try {
      const raw = internal
        ? await window.RPMSendQuery("WOLF:ReadStartSettings")
        : localStorage.getItem(KEY);
      return clean(JSON.parse(raw));
    } catch { return clean(null); }
  }
  function save() {
    const status = $("wolf-status");
    const revision = ++saveRevision;
    const snapshot = JSON.stringify(state);
    status.dataset.saved = "pending";
    status.textContent = text("Ukladám…","Ukládám…");
    pending = pending.then(async () => {
      try {
        if (internal) {
          if (await window.RPMSendQuery("WOLF:WriteStartSettings", snapshot) !== true) {
            throw new Error("Profile settings not writable");
          }
        } else {
          localStorage.setItem(KEY, snapshot);
        }
        if (revision !== saveRevision) return;
        status.dataset.saved = "true";
        status.textContent = text("Uložené v tomto profile.","Uloženo v tomto profilu.");
      } catch {
        if (revision !== saveRevision) return;
        status.dataset.saved = "false";
        status.textContent = text("Úložisko nie je dostupné. Zmena platí iba do zatvorenia stránky.","Úložiště není dostupné. Změna platí pouze do zavření stránky.");
      }
    });
  }
  function draw() {
    document.body.dataset.theme = state.theme;
    $("wolf-theme").value = state.theme;
    links.replaceChildren();
    const edit = $("wolf-edit-links");
    edit.replaceChildren();
    state.links.forEach((item,index)=>{
      const a = document.createElement("a");
      a.href=item.url;
      a.rel="noreferrer";
      const b=document.createElement("b");
      b.textContent=item.name.slice(0,1).toUpperCase();
      a.append(b,document.createTextNode(item.name));
      links.append(a);
      const li=document.createElement("li");
      const label=document.createElement("span");
      label.textContent=item.name;
      const remove=document.createElement("button");
      remove.type="button";
      remove.className="quiet";
      remove.textContent=text("Odstrániť","Odstranit");
      remove.setAttribute("aria-label",remove.textContent+" "+item.name);
      remove.addEventListener("click",()=>{state.links.splice(index,1);save();draw();});
      li.append(label,remove);
      edit.append(li);
    });
  }
  function tick() {
    const now=new Date();
    $("wolf-clock").dateTime=now.toISOString();
    $("wolf-clock").textContent=new Intl.DateTimeFormat(sk?"sk-SK":"cs-CZ",{weekday:"long",day:"numeric",month:"long",hour:"2-digit",minute:"2-digit"}).format(now);
  }
  $("wolf-settings").addEventListener("click",()=>opts.showModal());
  $("wolf-close").addEventListener("click",()=>opts.close());
  $("wolf-theme").addEventListener("change",()=>{state.theme=$("wolf-theme").value;save();draw();});
  $("wolf-reset").addEventListener("click",()=>{state=clean(null);save();draw();});
  $("wolf-add").addEventListener("submit",event=>{
    event.preventDefault();
    const item=safeLink({name:$("wolf-name").value,url:$("wolf-url").value});
    if(!item||state.links.length>=16){
      $("wolf-status").textContent=text("Použi platnú HTTP(S) adresu. Maximum je 16 odkazov.","Použij platnou HTTP(S) adresu. Maximum je 16 odkazů.");
      return;
    }
    state.links.push(item);
    $("wolf-add").reset();
    save();draw();
  });
  if (!internal) window.addEventListener("storage",async event=>{if(event.key===KEY){state=await read();draw();}});
  async function init() {
    state=await read();
    draw();tick();setInterval(tick,15000);
    $("wolf-settings").hidden=false;
    document.documentElement.dataset.wolfReady="true";
  }
  init();
})();
