/* WOLF start-page UI. Web APIs only, no browser chrome privileges. */
(() => {
  "use strict";
  const $ = id => document.getElementById(id);
  const links = $("wolf-links");
  const opts = $("wolf-options");
  const language = document.documentElement.lang;
  const text = (a,b,c) => language === "cs" ? b : language === "en" ? c : a;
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
    status.textContent = text("Ukladám…","Ukládám…","Saving…");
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
        status.textContent = text("Uložené v tomto profile.","Uloženo v tomto profilu.","Saved in this profile.");
      } catch {
        if (revision !== saveRevision) return;
        status.dataset.saved = "false";
        status.textContent = text("Úložisko nie je dostupné. Zmena platí iba do zatvorenia stránky.","Úložiště není dostupné. Změna platí pouze do zavření stránky.","Storage is unavailable. Changes last only until the page closes.");
      }
    });
  }
  // Bundled brand symbols: Simple Icons (c2026b83a303ae69fbc3b685ef4edaa82968c53b); no network requests.
  const svgIcons = {
  "www.google.com": "<svg role=\"img\" viewBox=\"0 0 24 24\" xmlns=\"http://www.w3.org/2000/svg\"><title>Google</title><path fill=\"#4285F4\" d=\"M12.48 10.92v3.28h7.84c-.24 1.84-.853 3.187-1.787 4.133-1.147 1.147-2.933 2.4-6.053 2.4-4.827 0-8.6-3.893-8.6-8.72s3.773-8.72 8.6-8.72c2.6 0 4.507 1.027 5.907 2.347l2.307-2.307C18.747 1.44 16.133 0 12.48 0 5.867 0 .307 5.387.307 12s5.56 12 12.173 12c3.573 0 6.267-1.173 8.373-3.36 2.16-2.16 2.84-5.213 2.84-7.667 0-.76-.053-1.467-.173-2.053H12.48z\"/></svg>",
  "www.youtube.com": "<svg role=\"img\" viewBox=\"0 0 24 24\" xmlns=\"http://www.w3.org/2000/svg\"><title>YouTube</title><path fill=\"#FF0033\" d=\"M23.498 6.186a3.016 3.016 0 0 0-2.122-2.136C19.505 3.545 12 3.545 12 3.545s-7.505 0-9.377.505A3.017 3.017 0 0 0 .502 6.186C0 8.07 0 12 0 12s0 3.93.502 5.814a3.016 3.016 0 0 0 2.122 2.136c1.871.505 9.376.505 9.376.505s7.505 0 9.377-.505a3.015 3.015 0 0 0 2.122-2.136C24 15.93 24 12 24 12s0-3.93-.502-5.814zM9.545 15.568V8.432L15.818 12l-6.273 3.568z\"/></svg>",
  "kick.com": "<svg role=\"img\" viewBox=\"0 0 24 24\" xmlns=\"http://www.w3.org/2000/svg\"><title>Kick</title><path fill=\"#53FC18\" d=\"M1.333 0h8v5.333H12V2.667h2.667V0h8v8H20v2.667h-2.667v2.666H20V16h2.667v8h-8v-2.667H12v-2.666H9.333V24h-8Z\"/></svg>",
  "discord.com": "<svg role=\"img\" viewBox=\"0 0 24 24\" xmlns=\"http://www.w3.org/2000/svg\"><title>Discord</title><path fill=\"#8791FF\" d=\"M20.317 4.3698a19.7913 19.7913 0 00-4.8851-1.5152.0741.0741 0 00-.0785.0371c-.211.3753-.4447.8648-.6083 1.2495-1.8447-.2762-3.68-.2762-5.4868 0-.1636-.3933-.4058-.8742-.6177-1.2495a.077.077 0 00-.0785-.037 19.7363 19.7363 0 00-4.8852 1.515.0699.0699 0 00-.0321.0277C.5334 9.0458-.319 13.5799.0992 18.0578a.0824.0824 0 00.0312.0561c2.0528 1.5076 4.0413 2.4228 5.9929 3.0294a.0777.0777 0 00.0842-.0276c.4616-.6304.8731-1.2952 1.226-1.9942a.076.076 0 00-.0416-.1057c-.6528-.2476-1.2743-.5495-1.8722-.8923a.077.077 0 01-.0076-.1277c.1258-.0943.2517-.1923.3718-.2914a.0743.0743 0 01.0776-.0105c3.9278 1.7933 8.18 1.7933 12.0614 0a.0739.0739 0 01.0785.0095c.1202.099.246.1981.3728.2924a.077.077 0 01-.0066.1276 12.2986 12.2986 0 01-1.873.8914.0766.0766 0 00-.0407.1067c.3604.698.7719 1.3628 1.225 1.9932a.076.076 0 00.0842.0286c1.961-.6067 3.9495-1.5219 6.0023-3.0294a.077.077 0 00.0313-.0552c.5004-5.177-.8382-9.6739-3.5485-13.6604a.061.061 0 00-.0312-.0286zM8.02 15.3312c-1.1825 0-2.1569-1.0857-2.1569-2.419 0-1.3332.9555-2.4189 2.157-2.4189 1.2108 0 2.1757 1.0952 2.1568 2.419 0 1.3332-.9555 2.4189-2.1569 2.4189zm7.9748 0c-1.1825 0-2.1569-1.0857-2.1569-2.419 0-1.3332.9554-2.4189 2.1569-2.4189 1.2108 0 2.1757 1.0952 2.1568 2.419 0 1.3332-.946 2.4189-2.1568 2.4189Z\"/></svg>",
  "www.facebook.com": "<svg role=\"img\" viewBox=\"0 0 24 24\" xmlns=\"http://www.w3.org/2000/svg\"><title>Facebook</title><path fill=\"#1877F2\" d=\"M9.101 23.691v-7.98H6.627v-3.667h2.474v-1.58c0-4.085 1.848-5.978 5.858-5.978.401 0 .955.042 1.468.103a8.68 8.68 0 0 1 1.141.195v3.325a8.623 8.623 0 0 0-.653-.036 26.805 26.805 0 0 0-.733-.009c-.707 0-1.259.096-1.675.309a1.686 1.686 0 0 0-.679.622c-.258.42-.374.995-.374 1.752v1.297h3.919l-.386 2.103-.287 1.564h-3.246v8.245C19.396 23.238 24 18.179 24 12.044c0-6.627-5.373-12-12-12s-12 5.373-12 12c0 5.628 3.874 10.35 9.101 11.647Z\"/></svg>",
  "mail.google.com": "<svg role=\"img\" viewBox=\"0 0 24 24\" xmlns=\"http://www.w3.org/2000/svg\"><title>Gmail</title><path fill=\"#EA4335\" d=\"M24 5.457v13.909c0 .904-.732 1.636-1.636 1.636h-3.819V11.73L12 16.64l-6.545-4.91v9.273H1.636A1.636 1.636 0 0 1 0 19.366V5.457c0-2.023 2.309-3.178 3.927-1.964L5.455 4.64 12 9.548l6.545-4.91 1.528-1.145C21.69 2.28 24 3.434 24 5.457z\"/></svg>"
};
  const globe = "<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 24 24\" fill=\"none\" stroke=\"#a8b8b0\" stroke-width=\"1.7\" stroke-linecap=\"round\"><circle cx=\"12\" cy=\"12\" r=\"9\"/><ellipse cx=\"12\" cy=\"12\" rx=\"4\" ry=\"9\"/><path d=\"M3 12h18\"/></svg>";
  const asData = svg => "data:image/svg+xml," + encodeURIComponent(svg);
  function siteIcon(url) {
    const host = new URL(url).hostname;
    const normalized = host === "google.com" ? "www.google.com" : host === "youtube.com" ? "www.youtube.com" : host === "facebook.com" ? "www.facebook.com" : host === "www.kick.com" ? "kick.com" : host;
    const wolf = host === "ptgamingsk.github.io";
    const brand = Object.hasOwn(svgIcons,normalized) ? asData(svgIcons[normalized]) : null;
    const fallback = wolf ? document.querySelector(".logo").src : brand || asData(globe);
    const img = document.createElement("img");
    img.className = "site-icon";
    img.alt = "";
    img.width = 28;
    img.height = 28;
    img.src = fallback;
    // Read existing profile cache only, never contact a site for its icon.
    if (!wolf && !brand && internal) {
      window.RPMSendQuery("WOLF:ReadFavicon",url).then(data=>{
        if (typeof data === "string" && /^data:image\/(?:png|jpeg|gif|webp|x-icon|vnd\.microsoft\.icon|svg\+xml)[;,]/i.test(data)) {
          img.addEventListener("error",()=>{img.src=fallback;},{once:true});
          img.src=data;
        }
      }).catch(()=>{});
    }
    return img;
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
      b.append(siteIcon(item.url));
      a.append(b,document.createTextNode(item.name));
      links.append(a);
      const li=document.createElement("li");
      const label=document.createElement("span");
      label.className="edit-site";
      label.append(siteIcon(item.url),document.createTextNode(item.name));
      const remove=document.createElement("button");
      remove.type="button";
      remove.className="quiet";
      remove.textContent=text("Odstrániť","Odstranit","Remove");
      remove.setAttribute("aria-label",remove.textContent+" "+item.name);
      remove.addEventListener("click",()=>{state.links.splice(index,1);save();draw();});
      li.append(label,remove);
      edit.append(li);
    });
  }
  function tick() {
    const now=new Date();
    $("wolf-clock").dateTime=now.toISOString();
    $("wolf-clock").textContent=new Intl.DateTimeFormat(language==="cs"?"cs-CZ":language==="en"?"en-US":"sk-SK",{weekday:"long",day:"numeric",month:"long",hour:"2-digit",minute:"2-digit"}).format(now);
  }
  $("wolf-settings").addEventListener("click",()=>{opts.showModal();opts.scrollTop=0;});
  $("wolf-close").addEventListener("click",()=>opts.close());
  $("wolf-theme").addEventListener("change",()=>{state.theme=$("wolf-theme").value;save();draw();});
  $("wolf-reset").addEventListener("click",()=>{state=clean(null);save();draw();});
  $("wolf-add").addEventListener("submit",event=>{
    event.preventDefault();
    const item=safeLink({name:$("wolf-name").value,url:$("wolf-url").value});
    if(!item||state.links.length>=16){
      $("wolf-status").textContent=text("Použi platnú HTTP(S) adresu. Maximum je 16 odkazov.","Použij platnou HTTP(S) adresu. Maximum je 16 odkazů.","Use a valid HTTP(S) address. Maximum 16 links.");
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
