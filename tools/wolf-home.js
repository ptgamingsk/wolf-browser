/* WOLF local homepage. No webpage privileges or remote scripts. */
window.addEventListener("DOMContentLoaded", function initWolfHome(event) {
  if (event.target !== document) {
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
    if (!current.equals(personal) && !current.equals(creator)) {
      return;
    }
    const page = Services.dirsvc.get("XREExeF", Ci.nsIFile).parent;
    page.append("wolf-home");
    page.append("index.html");
    if (!page.exists() || !page.isFile()) {
      return;
    }
    const url = Services.io.newFileURI(page).spec;
    const button = document.getElementById("wolf-brand-badge");
    if (button) {
      button.addEventListener("command", ev => {
        if (ev.isTrusted) {
          openTrustedLinkIn(url, "tab");
        }
      });
    }
    // Only initialize once, and never overwrite a user or policy preference.
    const marker = "wolf.homepage.initialized";
    const pref = "browser.startup.homepage";
    if (!Services.prefs.getBoolPref(marker, false)) {
      if (!Services.prefs.prefHasUserValue(pref) &&
          !Services.prefs.prefIsLocked(pref) &&
          !Services.prefs.getBoolPref("browser.startup.homepage_override.extensionControlled", false) &&
          Services.prefs.getStringPref(pref, "") === "about:home") {
        Services.prefs.setStringPref(pref, url);
      }
      Services.prefs.setBoolPref(marker, true);
    }
  } catch (error) {
    console.error("WOLF homepage initialization failed", error);
  }
}, { once: true });
