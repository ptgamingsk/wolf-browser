/* WOLF local profiles. Only trusted browser chrome commands may launch them. */
function initWolfProfileMenu() {
  const button = document.getElementById("wolf-profile-menu");
  const popup = document.getElementById("wolf-profile-popup");
  const panel = document.getElementById("PanelUI-button");
  const mainMenu = document.getElementById("PanelUI-menu-button");
  if (!button || !popup || !panel || !mainMenu) return;
  try {
    if (Services.appinfo.OS !== "WINNT" || PrivateBrowsingUtils.isWindowPrivate(window)) return;
    if (button.dataset.wolfInitialized === "true") return;
    const root = Services.dirsvc.get("LocalAppData", Ci.nsIFile);
    root.append("PTGamingSK");
    root.append("WOLF Reborn Lab");
    const current = Services.dirsvc.get("ProfD", Ci.nsIFile);
    const language = Services.locale.appLocaleAsBCP47.split("-")[0];
    const tr = (sk,cs,en) => language === "cs" ? cs : language === "en" ? en : sk;
    const standardName = tr("Predvolený profil","Výchozí profil","Default profile");
    const prefix = "Profile-WOLF-";
    const validName = name => /^[\p{L}\p{N}][\p{L}\p{N} _-]{0,39}$/u.test(name) && name.trim() === name;
    function known(leaf) {
      return leaf === "Profile" || leaf === "Profile-PTGamingSK" ||
        (leaf.startsWith(prefix) && validName(leaf.slice(prefix.length)));
    }
    function nameFor(leaf) {
      return leaf === "Profile" ? standardName : leaf === "Profile-PTGamingSK" ? "PTGamingSK" : leaf.slice(prefix.length);
    }
    function targetFor(leaf) {
      if (!known(leaf)) throw new Error("Unknown profile");
      const target = root.clone();
      target.append(leaf);
      if (target.exists() && (!target.isDirectory() || target.isSymlink())) throw new Error("Invalid profile directory");
      return target;
    }
    if (!current.parent?.equals(root) || !known(current.leafName)) return;
    const isCurrent = leaf => current.equals(targetFor(leaf));
    const lastProfile = root.clone();
    lastProfile.append("wolf-last-profile.txt");
    async function rememberProfile(leaf) {
      if (!known(leaf)) return;
      try {
        const target = targetFor(leaf);
        if (!target.exists()) return;
        await IOUtils.writeUTF8(lastProfile.path,leaf,{tmpPath:lastProfile.path+"."+crypto.randomUUID()+".tmp"});
      } catch (_) { console.warn("WOLF could not save last selected profile"); }
    }
    let launching = false;
    async function launch(leaf, ev) {
      if (!ev.isTrusted || launching || isCurrent(leaf)) return;
      launching = true;
      try {
        const target = targetFor(leaf);
        if (!target.exists()) target.create(Ci.nsIFile.DIRECTORY_TYPE, 0o700);
        const exe = Services.dirsvc.get("XREExeF", Ci.nsIFile);
        const proc = Cc["@mozilla.org/process/util;1"].createInstance(Ci.nsIProcess);
        proc.init(exe);
        const args = ["-profile", target.path, "-new-window", "about:newtab"];
        proc.runwAsync(args, args.length);
        await rememberProfile(leaf);
      } catch (error) {
        console.error("WOLF profile launch failed", error);
        Services.prompt.alert(window,"WOLF Browser",tr("Profil sa nepodarilo otvoriť.","Profil se nepodařilo otevřít.","Could not open profile."));
      } finally {
        window.setTimeout(()=>{launching=false;},1200);
      }
    }
    function addProfile(ev) {
      if (!ev.isTrusted) return;
      const result = {value:""};
      if (!Services.prompt.prompt(window,"WOLF Browser",tr("Názov nového profilu (najviac 40 znakov)","Název nového profilu (nejvýše 40 znaků)","New profile name (up to 40 characters)"),result,null,{value:false})) return;
      const name = result.value.trim();
      if (!validName(name)) {
        Services.prompt.alert(window,"WOLF Browser",tr("Použi písmená, čísla, medzery, pomlčky alebo podčiarkovníky.","Použij písmena, čísla, mezery, pomlčky nebo podtržítka.","Use letters, numbers, spaces, hyphens or underscores."));
        return;
      }
      try {
        const leaf = prefix+name;
        const target = targetFor(leaf);
        if (target.exists()) {
          Services.prompt.alert(window,"WOLF Browser",tr("Profil už existuje.","Profil již existuje.","Profile already exists."));
          return;
        }
        target.create(Ci.nsIFile.DIRECTORY_TYPE,0o700);
        launch(leaf,ev);
      } catch (error) {
        console.error("WOLF profile creation failed",error);
        Services.prompt.alert(window,"WOLF Browser",tr("Profil sa nepodarilo vytvoriť.","Profil se nepodařilo vytvořit.","Could not create profile."));
      }
    }
    // The local Google identity is not a WOLF Sync or website login session.
    const brandIcon = "chrome://browser/content/wolf-brand.ico";
    function identityFor(leaf) {
      const file=targetFor(leaf);
      file.append("wolf-google-profile.json");
      return file;
    }
    let googleBusy = false;
    let googleIdentity = null;
    async function readGoogleIdentity(leaf) {
      let identity = null;
      try {
        const identityFile=identityFor(leaf);
        if (identityFile.exists() && !identityFile.isSymlink() && identityFile.fileSize <= 800000) {
          const value = await IOUtils.readJSON(identityFile.path);
          if (value?.provider === "google" && typeof value.name === "string" && value.name.length <= 100) {
            identity = {name:value.name,avatar:""};
            if (typeof value.avatar === "string" && value.avatar.length <= 700000 &&
                /^data:image\/(?:jpeg|png|webp);base64,[A-Za-z0-9+/]+={0,2}$/.test(value.avatar)) identity.avatar=value.avatar;
          }
        }
      } catch (_) {}
      return identity;
    }
    async function refreshGoogle() {
      const identity=await readGoogleIdentity(current.leafName);
      googleIdentity=identity;
      const title=identity?.name || nameFor(current.leafName);
      button.setAttribute("label",title);
      const avatar=identity?.avatar || brandIcon;
      button.setAttribute("image",avatar);
      button.style.setProperty("--wolf-profile-avatar",'url("'+avatar+'")');
      button.setAttribute("tooltiptext","WOLF: "+title);
      button.setAttribute("aria-label","WOLF: "+title);
    }
    function googleCommand(action,ev) {
      if (!ev.isTrusted || googleBusy) return;
      if (action === "login") {
        const config=root.clone();
        config.append("google-client.json");
        if (!config.exists()) {
          Services.prompt.alert(window,"WOLF Browser",tr("Chýba lokálny súbor google-client.json. Nastav OAuth podľa návodu. ","Chybí místní soubor google-client.json. Nastav OAuth podle návodu.","Local google-client.json missing. Configure OAuth using the guide."));
          return;
        }
        if (!Services.prompt.confirm(window,"WOLF Browser",tr("Vývojová verzia: použi samostatný testovací Google účet v inom predvolenom prehliadači. WOLF uloží iba meno a fotografiu. Pokračovať?","Vývojová verze: použij samostatný testovací účet Google v jiném výchozím prohlížeči. WOLF uloží pouze jméno a fotografii. Pokračovat?","Development build: use a separate test Google account in another default browser. WOLF saves only name and photo. Continue?"))) return;
      }
      googleBusy=true;
      try {
        const helper=Services.dirsvc.get("XREExeF",Ci.nsIFile).parent;
        helper.append("wolf-google");
        helper.append("wolf-google.exe");
        const proc=Cc["@mozilla.org/process/util;1"].createInstance(Ci.nsIProcess);
        proc.init(helper);
        const args=[action,current.path];
        proc.runwAsync(args,args.length,{observe(subject,topic) {
          googleBusy=false;
          if (topic!=="process-finished" || proc.exitValue!==0) {
            Services.prompt.alert(window,"WOLF Browser",tr("Google operácia sa nepodarila alebo bola zrušená. Skontroluj konfiguráciu a testovací účet.","Operace Google se nezdařila nebo byla zrušena. Zkontroluj konfiguraci a testovací účet.","Google operation failed or was cancelled. Check configuration and test account."));
          } else if (action==="login") {
            void rememberProfile(current.leafName);
          }
          void refreshGoogle();
        }},false);
      } catch (_) {
        googleBusy=false;
        Services.prompt.alert(window,"WOLF Browser",tr("Google pomocníka sa nepodarilo spustiť.","Pomocníka Google se nepodařilo spustit.","Could not start Google helper."));
      }
    }
    function render() {
      const leaves = ["Profile-PTGamingSK"];
      const entries = root.directoryEntries;
      try {
        while (entries.hasMoreElements()) {
          const entry = entries.getNext().QueryInterface(Ci.nsIFile);
          if (entry.leafName.startsWith(prefix) && known(entry.leafName) && entry.isDirectory() && !entry.isSymlink()) leaves.push(entry.leafName);
        }
      } finally { entries.close?.(); }
      popup.replaceChildren();
      for (const leaf of leaves) {
        const item = document.createXULElement("menuitem");
        item.id = leaf === "Profile" ? "wolf-profile-default" : leaf === "Profile-PTGamingSK" ? "wolf-profile-creator" : "wolf-profile-"+leaf.slice(prefix.length);
        item.setAttribute("label",nameFor(leaf));
        void readGoogleIdentity(leaf).then(identity=>{
          if (identity && item.isConnected) item.setAttribute("label",nameFor(leaf)+" — "+identity.name);
        });
        item.setAttribute("type","radio");
        item.setAttribute("name","wolf-profiles");
        if (isCurrent(leaf)) {
          item.setAttribute("checked","true");
          item.setAttribute("disabled","true");
        }
        item.addEventListener("command",ev=>launch(leaf,ev));
        popup.append(item);
      }
      popup.append(document.createXULElement("menuseparator"));
      const add = document.createXULElement("menuitem");
      add.id="wolf-profile-add";
      add.setAttribute("label",tr("Pridať nový profil","Přidat nový profil","Add new profile"));
      add.addEventListener("command",addProfile);
      popup.append(add);
      const picker=document.createXULElement("menuitem");
      picker.id="wolf-profile-picker";
      picker.setAttribute("label",tr("Vybrať profil…","Vybrat profil…","Choose profile…"));
      picker.addEventListener("command",ev=>{
        if (!ev.isTrusted) return;
        try {
          const helper=Services.dirsvc.get("XREExeF",Ci.nsIFile).parent;
          helper.append("wolf-google");helper.append("wolf-google.exe");
          const proc=Cc["@mozilla.org/process/util;1"].createInstance(Ci.nsIProcess);
          proc.init(helper);proc.runwAsync(["picker"],1);
        } catch (_) {
          Services.prompt.alert(window,"WOLF Browser",tr("Výber profilov sa nepodarilo otvoriť.","Výběr profilů se nepodařilo otevřít.","Could not open profile picker."));
        }
      });
      popup.append(picker);
      popup.append(document.createXULElement("menuseparator"));
      const login=document.createXULElement("menuitem");
      login.id="wolf-google-login";
      login.setAttribute("label",tr("Prihlásiť / zmeniť Google účet (test)","Přihlásit / změnit účet Google (test)","Sign in / change Google account (test)"));
      login.addEventListener("command",ev=>googleCommand("login",ev));
      if(googleBusy) login.setAttribute("disabled","true");
      popup.append(login);
      const disconnect=document.createXULElement("menuitem");
      disconnect.id="wolf-google-disconnect";
      disconnect.setAttribute("label",tr("Odpojiť Google profil z WOLF","Odpojit profil Google z WOLF","Disconnect Google profile from WOLF"));
      disconnect.addEventListener("command",ev=>googleCommand("disconnect",ev));
      if(googleBusy || !googleIdentity) disconnect.setAttribute("disabled","true");
      popup.append(disconnect);
    }
    // Keep legacy sync available in Settings; WOLF profiles take its place in
    // the main menu. The menu may be lazily instantiated, so delegate events.
    function appMenuShowing() {
      const item=document.getElementById("appMenu-wolf-profiles");
      if(item) {
        item.hidden=false;
        item.setAttribute("label",tr("WOLF profily","WOLF profily","WOLF profiles"));
      }
      const support=document.getElementById("appMenu-wolf-support");
      if(support) support.setAttribute("label",tr("WOLF Browser – podpora","WOLF Browser – podpora","WOLF Browser – project and support"));
    }
    document.addEventListener("popupshowing",appMenuShowing,true);
    document.addEventListener("ViewShowing",appMenuShowing,true);
    document.addEventListener("command",ev=>{
      if(!ev.isTrusted)return;
      if(ev.target?.id==="appMenu-wolf-profiles") {
        try {
          const helper=Services.dirsvc.get("XREExeF",Ci.nsIFile).parent;
          helper.append("wolf-google");helper.append("wolf-google.exe");
          const proc=Cc["@mozilla.org/process/util;1"].createInstance(Ci.nsIProcess);
          proc.init(helper);proc.runwAsync(["picker"],1);
        } catch (_) { Services.prompt.alert(window,"WOLF Browser",tr("Výber profilov sa nepodarilo otvoriť.","Výběr profilů se nepodařilo otevřít.","Could not open profile picker.")); }
      } else if(ev.target?.id==="appMenu-wolf-support") {
        openTrustedLinkIn("https://github.com/ptgamingsk/wolf-browser/issues","tab");
      }
    },true);
    appMenuShowing();
    const title = nameFor(current.leafName);
    button.setAttribute("label",title);
    button.setAttribute("tooltiptext",tr("WOLF profily: ","WOLF profily: ","WOLF profiles: ")+title);
    button.setAttribute("aria-label",tr("WOLF profily: ","WOLF profily: ","WOLF profiles: ")+title);
    // Keep inside the permanent app-menu toolbar item, outside customizable widgets.
    panel.insertBefore(button,mainMenu);
    render();
    popup.addEventListener("popupshowing",()=>{render();void refreshGoogle();});
    void refreshGoogle();
    button.dataset.wolfInitialized="true";
    button.hidden=false;
    button.removeAttribute("hidden");
    button.removeAttribute("collapsed");
    document.documentElement.setAttribute("wolf-profiles-active","true");
  } catch(error) { console.error("WOLF profile menu initialization failed",error); }
}
(function scheduleWolfProfiles(){
  const topic="browser-delayed-startup-finished";
  function ready(subject){
    if(subject!==window)return;
    Services.obs.removeObserver(ready,topic);
    window.removeEventListener("unload",cleanup);
    initWolfProfileMenu();
  }
  function cleanup(){Services.obs.removeObserver(ready,topic);}
  if(gBrowserInit.delayedStartupFinished){initWolfProfileMenu();return;}
  Services.obs.addObserver(ready,topic);
  window.addEventListener("unload",cleanup,{once:true});
})();
