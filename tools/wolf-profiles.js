/* WOLF REBORN: two local, isolated Gecko profiles. Chrome UI only. */
function initWolfProfileMenu() {
  const button = document.getElementById("wolf-profile-menu");
  const defaultItem = document.getElementById("wolf-profile-default");
  const creatorItem = document.getElementById("wolf-profile-creator");
  if (!button || !defaultItem || !creatorItem) {
    return;
  }
  try {
    if (Services.appinfo.OS !== "WINNT" || PrivateBrowsingUtils.isWindowPrivate(window)) {
      return;
    }
    const root = Services.dirsvc.get("LocalAppData", Ci.nsIFile);
    root.append("PTGamingSK");
    root.append("WOLF Reborn Lab");
    const personal = root.clone();
    personal.append("Profile");
    const creator = root.clone();
    creator.append("Profile-PTGamingSK");
    const current = Services.dirsvc.get("ProfD", Ci.nsIFile);
    // Never open or change a profile outside the two WOLF lab directories.
    if (!current.equals(personal) && !current.equals(creator)) {
      return;
    }
    if (button.dataset.wolfInitialized === "true") {
      return;
    }
    const isCreator = current.equals(creator);
    const language = Services.locale.appLocaleAsBCP47.split("-")[0];
    const personalName = language === "cs" ? "Výchozí profil" : language === "en" ? "Default profile" : "Predvolený profil";
    const title = isCreator ? "PTGamingSK" : personalName;
    button.setAttribute("label", title);
    button.setAttribute("tooltiptext", (language === "cs" ? "Přepnout profil: " : language === "en" ? "Switch profile: " : "Prepnúť profil: ") + title);
    defaultItem.setAttribute("label", personalName);
    creatorItem.setAttribute("label", "PTGamingSK");
    (isCreator ? creatorItem : defaultItem).setAttribute("checked", "true");
    (isCreator ? creatorItem : defaultItem).setAttribute("disabled", "true");
    let launching = false;
    function openProfile(target, ev) {
      if (!ev.isTrusted || launching || current.equals(target)) {
        return;
      }
      launching = true;
      try {
        if (!target.exists()) {
          target.create(Ci.nsIFile.DIRECTORY_TYPE, 0o700);
        }
        if (!target.isDirectory()) {
          throw new Error("Not a profile directory");
        }
        const exe = Services.dirsvc.get("XREExeF", Ci.nsIFile);
        const proc = Cc["@mozilla.org/process/util;1"].createInstance(Ci.nsIProcess);
        proc.init(exe);
        // Gecko resolves the explicit profile before forwarding to an existing
        // instance. Do not force a second process against a locked profile.
        const args = ["-profile", target.path, "-new-window", "about:newtab"];
        proc.runwAsync(args, args.length);
      } catch (error) {
        console.error("WOLF profile launch failed", error);
        Services.prompt.alert(window, "WOLF Browser", language === "cs" ? "Profil se nepodařilo otevřít." : language === "en" ? "Could not open the profile." : "Profil sa nepodarilo otvoriť.");
      } finally {
        window.setTimeout(() => { launching = false; }, 1200);
      }
    }
    defaultItem.addEventListener("command", ev => openProfile(personal, ev));
    creatorItem.addEventListener("command", ev => openProfile(creator, ev));
    button.dataset.wolfInitialized = "true";
    button.hidden = false;
    button.removeAttribute("hidden");
  } catch (error) {
    console.error("WOLF profile menu initialization failed", error);
  }
}
// Run after native toolbar restoration, which can move or hide widgets.
(function scheduleWolfProfiles() {
  const topic = "browser-delayed-startup-finished";
  if (gBrowserInit.delayedStartupFinished) {
    initWolfProfileMenu();
    return;
  }
  function ready(subject) {
    if (subject !== window) return;
    Services.obs.removeObserver(ready, topic);
    window.removeEventListener("unload", cleanup);
    initWolfProfileMenu();
  }
  function cleanup() { Services.obs.removeObserver(ready, topic); }
  Services.obs.addObserver(ready, topic);
  window.addEventListener("unload", cleanup, { once: true });
})();
