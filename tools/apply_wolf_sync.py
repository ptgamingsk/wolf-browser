"""Add native WOLF Account and WOLF Sync settings; unconfigured by default."""
from pathlib import Path
import argparse

PREFS = "browser/components/preferences"
NAV_ANCHOR = '      <html:moz-page-nav-button id="category-home"'
NAV = '''      <html:moz-page-nav-button id="category-wolf-account"
        view="paneWolfAccount"
        iconsrc="chrome://browser/skin/sync.svg"
        data-l10n-id="wolf-account-nav">
      </html:moz-page-nav-button>
      <html:moz-page-nav-button id="category-wolf-sync"
        view="paneWolfSync"
        iconsrc="chrome://browser/skin/sync.svg"
        data-l10n-id="wolf-sync-nav">
      </html:moz-page-nav-button>
'''
PANE_ANCHOR = "\n  sync: {\n"
PANE = '''
  wolfAccount: {
    l10nId: "wolf-account-heading",
    iconSrc: "chrome://browser/skin/sync.svg",
    groupIds: ["wolfAccountStatus"],
    module: "chrome://browser/content/preferences/config/wolf-sync.mjs",
  },
  wolfSync: {
    l10nId: "wolf-sync-heading",
    iconSrc: "chrome://browser/skin/sync.svg",
    groupIds: ["wolfSyncStatus"],
    module: "chrome://browser/content/preferences/config/wolf-sync.mjs",
  },
'''
LEGACY_LABEL = 'data-l10n-id="pane-account-sync-title2"'
LEGACY_WOLF_LABEL = 'data-l10n-id="wolf-legacy-mozilla"'
JAR_ANCHOR = "   content/browser/preferences/config/account-sync.mjs"
JAR = "   content/browser/preferences/config/wolf-sync.mjs                  (config/wolf-sync.mjs)\n   content/browser/preferences/config/wolf-cloud-core.mjs            (config/wolf-cloud-core.mjs)\n   content/browser/preferences/config/wolf-cloud-config.mjs          (config/wolf-cloud-config.mjs)\n"
CLOUD = Path(__file__).resolve().parents[1] / "wolf-cloud"
MODULE = (CLOUD / "native-ui.mjs").read_text(encoding="utf-8")

LOCALES = {
    "en-US": ("Connection", "Manual cloud synchronization — test mode",
              "Only the dedicated folder is synchronized after sign-in and explicit confirmation.",
              "Scope: bookmarks", "No passwords, history or automatic synchronization."),
    "sk": ("Pripojenie", "Ručná cloudová synchronizácia — testovací režim",
           "Iba vyhradený priečinok po prihlásení a výslovnom potvrdení.",
           "Rozsah: záložky", "Bez hesiel, histórie a automatickej synchronizácie."),
    "cs": ("Připojení", "Ruční cloudová synchronizace — testovací režim",
           "Pouze vyhrazená složka po přihlášení a výslovném potvrzení.",
           "Rozsah: záložky", "Bez hesel, historie a automatické synchronizace."),
}

ACCOUNT = {
 "en-US": ["Account", "Cloud not configured", "No requests or credentials accepted until the cloud is connected.", "Cloud configured", "Test accounts only. Cloud stores account details and encrypted bookmarks. Cloud copy deletion requires updated server rules; full account deletion still requires the maintainer. Never enter sensitive data.", "Sign in", "Create account", "Account status", "Resend verification email", "Reset password", "Sign out", "Prepare WOLF Sync folder", "Sync bookmarks now"],
 "sk": ["Účet", "Cloud nie je pripojený", "Kým cloud nepripojíme, neprijíma sa žiadne prihlásenie.", "Cloud nakonfigurovaný", "Len testovacie účty. Cloud uchováva údaje účtu a šifrované záložky. Vymazanie cloudovej kópie vyžaduje nové pravidlá servera; úplné vymazanie účtu rieši správca. Nepoužívaj citlivé údaje.", "Prihlásiť sa", "Vytvoriť účet", "Stav účtu", "Znova odoslať overovací e-mail", "Obnoviť heslo", "Odhlásiť sa", "Pripraviť priečinok WOLF Sync", "Synchronizovať záložky teraz"],
 "cs": ["Účet", "Cloud není připojen", "Přihlášení není dostupné, dokud nepřipojíme cloud.", "Cloud nakonfigurován", "Pouze testovací účty. Cloud uchovává údaje účtu a šifrované záložky. Smazání cloudové kopie vyžaduje nová pravidla serveru; úplné smazání účtu řeší správce. Nepoužívej citlivé údaje.", "Přihlásit se", "Vytvořit účet", "Stav účtu", "Znovu odeslat ověřovací e-mail", "Obnovit heslo", "Odhlásit se", "Připravit složku WOLF Sync", "Synchronizovat záložky nyní"],
}
EXTRA = {
 "en-US": ("Mozilla account (legacy)", "Signed in: { $email }", "Email not verified: { $email }", "Not signed in", "Last successful sync: { $date }", "No successful sync yet", "Delete cloud bookmark copy"),
 "sk": ("Účet Mozilla (pôvodný)", "Prihlásený účet: { $email }", "Neoverený e-mail: { $email }", "Neprihlásený", "Posledná úspešná synchronizácia: { $date }", "Zatiaľ bez úspešnej synchronizácie", "Vymazať cloudovú kópiu záložiek"),
 "cs": ("Účet Mozilla (původní)", "Přihlášený účet: { $email }", "Neověřený e-mail: { $email }", "Nepřihlášen", "Poslední úspěšná synchronizace: { $date }", "Zatím bez úspěšné synchronizace", "Smazat cloudovou kopii záložek"),
}
def account_translations(locale):
    group, off, off_desc, on, on_desc, *buttons = ACCOUNT[locale]
    legacy, verified, unverified, out, last, never, delete = EXTRA[locale]
    ids = ["wolf-account-signin", "wolf-account-register", "wolf-account-status",
           "wolf-account-verify", "wolf-account-reset", "wolf-account-signout",
           "wolf-cloud-folder", "wolf-cloud-sync"]
    return (
        f"\nwolf-legacy-mozilla = {legacy}\n    .title = {legacy}\n"
        f"wolf-account-live-verified =\n    .label = {verified}\n"
        f"wolf-account-live-unverified =\n    .label = {unverified}\n"
        f"wolf-account-live-out =\n    .label = {out}\n"
        f"wolf-sync-last =\n    .label = {last}\n"
        f"wolf-sync-never =\n    .label = {never}\n"
        f"wolf-cloud-delete =\n    .label = {delete}\n"
        "wolf-account-nav = WOLF Account\n    .title = WOLF Account\n"
        "wolf-account-heading =\n    .heading = WOLF Account\n"
        f"wolf-account-group =\n    .label = {group}\n"
        f"wolf-cloud-unconfigured =\n    .label = {off}\n    .description = {off_desc}\n"
        f"wolf-cloud-configured =\n    .label = {on}\n    .description = {on_desc}\n"
        + "".join(f"{id} =\n    .label = {label}\n" for id, label in zip(ids, buttons))
    )

def translations(locale):
    group, status, description, scope, scope_description = LOCALES[locale]
    return f"""
# WOLF Sync lab; independent from Mozilla accounts.
wolf-sync-nav = WOLF Sync
    .title = WOLF Sync
wolf-sync-heading =
    .heading = WOLF Sync
wolf-sync-group =
    .label = {group}
wolf-sync-connection =
    .label = {status}
    .description = {description}
wolf-sync-scope =
    .label = {scope}
    .description = {scope_description}
""" + account_translations(locale)

def insert(text, anchor, addition):
    if addition in text:
        if text.count(addition) != 1:
            raise RuntimeError("Duplicate WOLF patch")
        return text
    if text.count(anchor) != 1:
        raise RuntimeError(f"Unexpected upstream anchor: {anchor}")
    return text.replace(anchor, addition + anchor, 1)

def apply(source, l10n):
    base = source / PREFS
    paths = {
        base / "preferences.xhtml": (NAV_ANCHOR, NAV),
        base / "preferences.js": (PANE_ANCHOR, PANE),
        base / "jar.mn": (JAR_ANCHOR, JAR),
    }
    # Prepare and validate everything before modifying the checkout.
    output = {p: insert(p.read_text(encoding="utf-8"), a, v)
              for p, (a, v) in paths.items()}
    nav=base / "preferences.xhtml"
    if LEGACY_WOLF_LABEL not in output[nav]:
        if output[nav].count(LEGACY_LABEL)!=1: raise RuntimeError("Unexpected Mozilla navigation")
        output[nav]=output[nav].replace(LEGACY_LABEL,LEGACY_WOLF_LABEL,1)
    for locale in LOCALES:
        p = (source / "browser/locales/en-US/browser/preferences/preferences.ftl"
             if locale == "en-US" else
             l10n / locale / "browser/browser/preferences/preferences.ftl")
        content = p.read_text(encoding="utf-8")
        block = translations(locale)
        if "wolf-sync-nav =" in content and block not in content:
            raise RuntimeError(f"Unexpected existing WOLF translation: {locale}")
        output[p] = content if block in content else content.rstrip("\n") + "\n" + block
    module = base / "config/wolf-sync.mjs"
    if module.exists() and module.read_text(encoding="utf-8") != MODULE:
        raise RuntimeError("Unexpected existing WOLF Sync module")
    output[module] = MODULE
    for name in ('core.mjs', 'cloud-config.mjs'):
        dest = base / ('config/wolf-cloud-' + ('core.mjs' if name == 'core.mjs' else 'config.mjs'))
        content = (CLOUD / name).read_text(encoding='utf-8')
        if dest.exists() and dest.read_text(encoding='utf-8') != content:
            raise RuntimeError('Unexpected WOLF cloud module')
        output[dest] = content
    for p, content in output.items():
        p.write_text(content, encoding="utf-8", newline="\n")

if __name__ == "__main__":
    p = argparse.ArgumentParser()
    p.add_argument("source", type=Path)
    p.add_argument("l10n", type=Path)
    a = p.parse_args()
    apply(a.source, a.l10n)
