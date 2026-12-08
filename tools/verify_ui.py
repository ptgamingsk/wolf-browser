"""Test the actual packaged about:newtab DOM using local-only Marionette in CI."""
import argparse
import json
import os
import socket
import subprocess
import time
from pathlib import Path

def read_packet(stream):
    prefix = b""
    while True:
        c = stream.read(1)
        if c == b":":
            break
        if not c or len(prefix) > 10 or not c.isdigit():
            raise RuntimeError("Invalid Marionette packet")
        prefix += c
    n = int(prefix)
    data = stream.read(n)
    if len(data) != n:
        raise RuntimeError("Truncated Marionette packet")
    return json.loads(data)

def check(exe, profile, expected_profile=None, locale=None, expected_locale=None):
    profile.mkdir(parents=True, exist_ok=True)
    # Each sequential test gets a fresh loopback port to avoid connecting to a
    # previous browser that is still shutting down.
    with socket.socket(socket.AF_INET, socket.SOCK_STREAM) as listener:
        listener.bind(("127.0.0.1", 0))
        port = listener.getsockname()[1]
    print(f"Starting UI test: profile={profile.name}, locale={locale or expected_locale}, port={port}", flush=True)
    # This isolated CI profile is never packaged or distributed.
    (profile / "user.js").write_text(
        f'user_pref("marionette.port", {port});\n'
        'user_pref("browser.shell.checkDefaultBrowser", false);\n'
        'user_pref("browser.aboutwelcome.enabled", false);\n'
        'user_pref("browser.startup.homepage_override.mstone", "ignore");\n'
        + (f'user_pref("intl.locale.requested", "{locale}");\n' if locale else ""),
        encoding="utf-8")
    # The pinned Gecko revision permits privileged about-page automation only
    # with this explicit environment flag. Scope it to the disposable test
    # browser process; never set it globally or in installed preferences.
    env = os.environ.copy()
    env["MOZ_REMOTE_ALLOW_SYSTEM_ACCESS"] = "1"
    p = subprocess.Popen([str(exe), "-headless", "-new-instance", "-profile", str(profile),
                          "--marionette", "about:blank"], env=env)
    sock = stream = None
    try:
        until = time.monotonic() + 90
        while time.monotonic() < until:
            if p.poll() is not None:
                raise RuntimeError(f"Browser exited before UI test: {p.returncode}")
            try:
                sock = socket.create_connection(("127.0.0.1", port), timeout=3)
                stream = sock.makefile("rb")
                hello = read_packet(stream)
            except (OSError, RuntimeError) as error:
                if stream is not None:
                    stream.close()
                if sock is not None:
                    sock.close()
                sock = stream = None
                print(f"Waiting for Marionette handshake on {port}: {error}", flush=True)
                time.sleep(1)
                continue
            if hello.get("marionetteProtocol") != 3:
                raise RuntimeError("Unexpected protocol: " + str(hello))
            break
        if sock is None or stream is None:
            raise RuntimeError(f"Local Marionette handshake unavailable on {port}")
        sock.settimeout(45)
        ident = 0
        def call(name, args):
            nonlocal ident
            ident += 1
            payload = json.dumps([0, ident, name, args]).encode()
            sock.sendall(str(len(payload)).encode() + b":" + payload)
            result = read_packet(stream)
            if result[:2] != [1, ident] or result[2]:
                raise RuntimeError(f"{name}: {result}")
            return result[3]
        call("WebDriver:NewSession", {})
        call("Marionette:SetContext", {"value": "content"})
        for url in ("about:newtab", "about:home"):
            call("WebDriver:Navigate", {"url": url})
            data = call("WebDriver:ExecuteScript", {
                "script": "return {title:document.title,wolf:!!document.querySelector('#wolf-start-page'),search:!!document.querySelector('form[action=\"https://www.google.com/search\"]')};",
                "args": [], "newSandbox": True, "sandbox": "default"})
            print(url, data, flush=True)
            if not data.get("value", {}).get("wolf") or not data["value"].get("search") or data["value"].get("title") != "WOLF Browser":
                raise RuntimeError("Packaged start page is not WOLF")
        # Check the real settings UI and persistence on a new tab in the isolated CI profile.
        call("WebDriver:Navigate", {"url": "about:newtab"})
        def execute(script):
            return call("WebDriver:ExecuteScript", {"script": script, "args": [], "newSandbox": True, "sandbox": "default"}).get("value")
        until_ready = time.monotonic() + 15
        while not execute("return document.documentElement.dataset.wolfReady === 'true';"):
            if time.monotonic() >= until_ready:
                raise RuntimeError("WOLF customization script did not initialize")
            time.sleep(0.25)
        if not execute("return document.querySelectorAll('#wolf-links a .site-icon').length === 7 && Array.from(document.querySelectorAll('#wolf-links .site-icon')).every(i=>i.complete && i.naturalWidth>0);"):
            raise RuntimeError("Bundled site icons did not load")
        execute("document.getElementById('wolf-settings').click(); const s=document.getElementById('wolf-theme'); s.value='ice';s.dispatchEvent(new Event('change')); document.getElementById('wolf-name').value='Test WOLF';document.getElementById('wolf-url').value='https://example.com/';document.getElementById('wolf-add').requestSubmit();")
        until_saved = time.monotonic() + 15
        while not execute("return document.getElementById('wolf-status').dataset.saved === 'true';"):
            if time.monotonic() >= until_saved:
                info = execute("return {status:document.getElementById('wolf-status').textContent,api:typeof window.RPMSendQuery,theme:document.body.dataset.theme,links:Array.from(document.querySelectorAll('#wolf-links a'),a=>a.href)};")
                raise RuntimeError(f"WOLF settings did not save: {info}")
            time.sleep(0.25)
        if not execute("return Array.from(document.querySelectorAll('#wolf-links a')).some(a=>a.href==='https://example.com/');"):
            raise RuntimeError("WOLF link was not added")
        call("WebDriver:Navigate", {"url": "about:blank"})
        call("WebDriver:Navigate", {"url": "about:home"})
        until_ready = time.monotonic() + 15
        while not execute("return document.documentElement.dataset.wolfReady === 'true';"):
            if time.monotonic() >= until_ready:
                raise RuntimeError("WOLF customization did not reload")
            time.sleep(0.25)
        if not execute("return !!Array.from(document.querySelectorAll('#wolf-links a')).find(a=>a.href==='https://example.com/')?.querySelector('img.site-icon');"):
            raise RuntimeError("Custom link icon fallback missing")
        if not execute("return document.body.dataset.theme === 'ice' && Array.from(document.querySelectorAll('#wolf-links a')).some(a=>a.href==='https://example.com/');"):
            raise RuntimeError("WOLF settings did not persist")
        execute("document.getElementById('wolf-reset').click();")
        until_saved = time.monotonic() + 15
        while not execute("return document.getElementById('wolf-status').dataset.saved === 'true';"):
            if time.monotonic() >= until_saved:
                raise RuntimeError("WOLF reset did not save")
            time.sleep(0.25)
        # Real packaged WOLF native settings page and preference controls.
        call("WebDriver:Navigate", {"url": "about:preferences#wolfSettings"})
        until_settings = time.monotonic() + 30
        while not execute("return !!document.querySelector('#category-wolf-settings') && [...document.querySelectorAll('[data-l10n-id]')].some(e=>e.getAttribute('data-l10n-id')==='wolf-memory-heading' && e.getClientRects().length);"):
            if time.monotonic() >= until_settings:
                raise RuntimeError("WOLF settings pane did not render")
            time.sleep(0.25)
        if not execute("return ['wolf-update-heading','wolf-version-info','wolf-update-check'].every(id=>[...document.querySelectorAll('[data-l10n-id]')].some(e=>e.getAttribute('data-l10n-id')===id && e.getClientRects().length));"):
            raise RuntimeError("WOLF Update card not rendered")
        call("WebDriver:Navigate", {"url":"about:preferences#about"})
        until_about=time.monotonic()+30
        while not execute("return !!document.querySelector('setting-group[groupid=wolfAboutUpdate]')?.getClientRects().length && [...document.querySelectorAll('[data-l10n-id=wolf-gecko-update-heading]')].some(e=>e.getClientRects().length);"):
            if time.monotonic()>=until_about: raise RuntimeError("Shared WOLF Update card or separate Gecko heading not visible in About")
            time.sleep(0.25)
        # Native password/download managers must remain accessible. No real credentials.
        for url in ("about:logins", "about:downloads", "about:processes", "about:unloads"):
            call("WebDriver:Navigate", {"url": url})
            if not execute("return document.documentURI.startsWith('about:') && !document.documentURI.startsWith('about:neterror');"):
                raise RuntimeError("Native tool failed to open: " + url)
        call("WebDriver:Navigate", {"url": "about:newtab"})
        # Verify the separate native WOLF Sync settings preview in the actual package.
        call("WebDriver:Navigate", {"url":"about:preferences#wolfSync"})
        until_sync = time.monotonic() + 30
        while True:
            state = execute("""const nav=document.querySelector('#categories [view="paneWolfSync"]');
                const pane=document.querySelector('setting-pane[data-category="paneWolfSync"]');
                const group=pane?.querySelector('setting-group[groupid="wolfSyncStatus"]');
                const original=document.querySelector('#categories [view="paneSync"]');
                return {nav:!!nav && !nav.hidden, original:!!original,
                    pane:!!pane && !pane.hidden && pane.getBoundingClientRect().height>0,
                    group:!!group && group.getBoundingClientRect().height>0,
                    status:!!group?.querySelector('[data-l10n-id="wolf-sync-connection"]'),
                    scope:!!group?.querySelector('[data-l10n-id="wolf-sync-scope"]'),
                    delete:!!group?.querySelector('[data-l10n-id="wolf-cloud-delete"]'),last:!!group?.querySelector('[data-l10n-id="wolf-sync-never"]'),sync:!!group?.querySelector('[data-l10n-id="wolf-cloud-sync"]')};""")
            if all(state.values()):
                print("WOLF Sync settings preview:",state,flush=True)
                break
            if time.monotonic() >= until_sync:
                raise RuntimeError(f"WOLF Sync settings preview not rendered: {state}")
            time.sleep(0.25)
        # Native WOLF Account pane must render the configured development project.
        call("WebDriver:Navigate", {"url":"about:preferences#wolfAccount"})
        until_account = time.monotonic() + 30
        while True:
            account = execute("""const nav=document.querySelector('#categories [view="paneWolfAccount"]');
                const pane=document.querySelector('setting-pane[data-category="paneWolfAccount"]');
                const group=pane?.querySelector('setting-group[groupid="wolfAccountStatus"]');
                return {nav:!!nav && !nav.hidden, pane:!!pane && !pane.hidden && pane.getBoundingClientRect().height>0,
                    status:!!group?.querySelector('[data-l10n-id="wolf-cloud-configured"]'),
                    live:!!group?.querySelector('[data-l10n-id="wolf-account-live-out"]'),signin:!!group?.querySelector('[data-l10n-id="wolf-account-signin"]'),
                    register:!!group?.querySelector('[data-l10n-id="wolf-account-register"]'),
                    reset:!!group?.querySelector('[data-l10n-id="wolf-account-reset"]')};""")
            if all(account.values()):
                print("WOLF Account settings:",account,flush=True)
                break
            if time.monotonic() >= until_account:
                raise RuntimeError(f"WOLF Account settings not rendered: {account}")
            time.sleep(0.25)
        call("WebDriver:Navigate", {"url":"about:home"})
        # Confirm actual browser chrome receives the new style, not just source CSS.
        call("Marionette:SetContext", {"value": "chrome"})
        tab_style = execute("""const strip=document.getElementById('tabbrowser-tabs');
            const tab=strip.querySelector('.tabbrowser-tab[selected]');
            const bg=tab?.querySelector('.tab-background');
            const style=bg && getComputedStyle(bg);
            return {orientation:strip.getAttribute('orient'), selected:!!tab,
                marker:tab && getComputedStyle(tab).getPropertyValue('--wolf-tab-card-style').trim(),
                radius:style?.borderTopLeftRadius,
                background:style?.backgroundColor,
                forced:matchMedia('(forced-colors: active)').matches,
                contrast:matchMedia('(prefers-contrast: no-preference)').matches};""")
        if expected_locale:
            info = execute("""return {locale:Services.locale.appLocaleAsBCP47, available:Array.from(Services.locale.availableLocales)};""")
            print("WOLF languages:", info, flush=True)
            if info.get("locale") != expected_locale or not {"sk", "cs", "en-US"}.issubset(info.get("available", [])):
                raise RuntimeError(f"Incorrect multilingual build or selected locale: {info}")
            call("Marionette:SetContext", {"value": "content"})
            page_locale = execute("return document.documentElement.lang;")
            if page_locale != expected_locale.split("-")[0]:
                raise RuntimeError(f"WOLF homepage language mismatch: {page_locale}")
            call("Marionette:SetContext", {"value": "chrome"})
        print("WOLF tab style:", tab_style, flush=True)
        if not tab_style.get("selected"):
            raise RuntimeError("Selected browser tab missing")
        if tab_style.get("orientation") == "horizontal" and not tab_style.get("forced") and tab_style.get("contrast"):
            if tab_style.get("marker") != "1" or tab_style.get("radius") != "10px" or tab_style.get("background") != "rgb(48, 58, 49)":
                raise RuntimeError(f"WOLF tab cards not applied: {tab_style}")
        if expected_profile:
            deadline = time.monotonic() + 20
            while True:
                data = call("WebDriver:ExecuteScript", {
                    "script": """const b=document.getElementById('wolf-profile-menu');
                    const d=document.getElementById('wolf-profile-default');
                    const c=document.getElementById('wolf-profile-creator');
                    return {visible:!!b && !b.hidden && b.getBoundingClientRect().width>0 &&
                       b.getBoundingClientRect().height>0, label:b?.getAttribute('label'),
                       selected: c?.getAttribute('checked')==='true' ? 'creator' : (!d && ['Default profile','Predvolený profil','Výchozí profil'].includes(b?.getAttribute('label')) ? 'default' : ''),
                       choices:!d && !!c && !!document.getElementById('wolf-profile-add'),
                       anchored:b?.parentElement?.id==='PanelUI-button',
                       googleControls:!!document.getElementById('wolf-google-login') && !!document.getElementById('wolf-google-disconnect'),
                       mozillaButtonHidden:!document.getElementById('fxa-toolbar-menu-button') || getComputedStyle(document.getElementById('fxa-toolbar-menu-button')).display==='none',
                       wolfIconSize: b?.querySelector('.toolbarbutton-icon')?.getBoundingClientRect().width || 0,
                       onScreen:!!b && b.getBoundingClientRect().right<=innerWidth && b.getBoundingClientRect().left>=0};""",
                    "args": [], "newSandbox": True, "sandbox": "default"})
                v = data.get("value", {})
                if v.get("visible") and v.get("choices") and v.get("anchored") and v.get("onScreen") and v.get("googleControls") and v.get("mozillaButtonHidden") and v.get("wolfIconSize",0) >= 24 and v.get("selected") == expected_profile:
                    print("WOLF profile selector:", v, flush=True)
                    break
                if time.monotonic() >= deadline:
                    raise RuntimeError(f"WOLF profile selector not visible or incorrect: {v}")
                time.sleep(0.5)
            call("Marionette:SetContext", {"value": "content"})
        call("Marionette:Quit", {"flags": ["eAttemptQuit"]})
        p.wait(timeout=45)
        if p.returncode != 0:
            raise RuntimeError(f"Browser did not exit cleanly: {p.returncode}")
        print(f"UI test passed and browser closed: {profile.name}", flush=True)
    finally:
        if stream is not None:
            stream.close()
        if sock is not None:
            sock.close()
        if p.poll() is None:
            p.terminate()
            try:
                p.wait(timeout=20)
            except subprocess.TimeoutExpired:
                p.kill()
                p.wait(timeout=20)

if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("exe", type=Path)
    parser.add_argument("profile", type=Path)
    parser.add_argument("--expected-profile", choices=("default", "creator"))
    parser.add_argument("--locale", choices=("sk", "cs", "en-US"))
    parser.add_argument("--expected-locale", choices=("sk", "cs", "en-US"))
    a = parser.parse_args()
    check(a.exe, a.profile, a.expected_profile, a.locale, a.expected_locale)
