"""CI-only real WOLF Gecko Places roundtrip in disposable profiles."""
import argparse
from contextlib import closing
import json
import os
import socket
import sqlite3
import subprocess
import sys
import tempfile
import time
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "tools"))
from verify_ui import read_packet

FOLDER = "wolfSyncLab_"
A = {"url":"https://example.com/", "title":"First test"}
B = {"url":"https://example.org/", "title":"Second test"}

SCRIPT = """
const seed = JSON.parse(arguments[0]);
const entries = JSON.parse(arguments[1]);
const done = arguments[arguments.length - 1];
(async () => {
  const {PlacesUtils} = ChromeUtils.importESModule("resource://gre/modules/PlacesUtils.sys.mjs");
  const b = PlacesUtils.bookmarks;
  // A fresh profile can import default bookmarks with replace:true AFTER
  // Marionette starts. Wait for the browser's own Places startup completion.
  const {PlacesBrowserStartup} = ChromeUtils.importESModule(
    "moz-src:///browser/components/places/PlacesBrowserStartup.sys.mjs");
  const topic = "places-browser-init-complete";
  await new Promise(resolve => {
    const observer = () => {
      Services.obs.removeObserver(observer, topic);
      resolve();
    };
    Services.obs.addObserver(observer, topic);
    PlacesBrowserStartup.notifyIfInitializationComplete();
  });
  const guid = "wolfSyncLab_";
  let folder = await b.fetch(guid);
  if (!folder) {
    folder = await b.insert({guid, parentGuid:b.unfiledGuid, type:b.TYPE_FOLDER, title:"WOLF Sync Lab"});
    await b.insert({parentGuid:guid, url:seed.url, title:seed.title});
  }
  if (folder.title !== "WOLF Sync Lab" || folder.parentGuid !== b.unfiledGuid || folder.type !== b.TYPE_FOLDER)
    throw Error("Unexpected test folder");
  async function list() {
    // Read through the native Places connection, using the same parent/child
    // relation as promiseBookmarksTree. Never write directly to SQLite.
    const db = await PlacesUtils.promiseDBConnection();
    const rows = await db.executeCached(
      "SELECT child.type AS kind, child.title AS title, place.url AS url " +
      "FROM moz_bookmarks AS parent JOIN moz_bookmarks AS child ON child.parent = parent.id " +
      "LEFT JOIN moz_places AS place ON place.id = child.fk " +
      "WHERE parent.guid = :guid ORDER BY child.position",
      {guid}
    );
    if (rows.length > 5000) throw Error("Too many test bookmarks");
    return rows.map(row => {
      const kind = row.getResultByName("kind");
      const url = row.getResultByName("url");
      if (Number(kind) !== Number(b.TYPE_BOOKMARK) || typeof url !== "string")
        throw Error("Unexpected test folder item: " + JSON.stringify({kind,url}));
      return {url, title:row.getResultByName("title") ?? ""};
    });
  }
  if (entries !== null) {
    if (!Array.isArray(entries)) throw Error("Invalid incoming bookmarks");
    const seen = new Set((await list()).map(item=>item.url));
    for (const item of entries) {
      const url = new URL(item.url);
      if (!["http:","https:"].includes(url.protocol) || url.username || url.password)
        throw Error("Invalid test URL");
      if (!seen.has(url.href)) {
        await b.insert({parentGuid:guid,url:url.href,title:item.title});
        seen.add(url.href);
      }
    }
  }
  done(JSON.stringify({bookmarks:await list()}));
})().catch(error=>done(JSON.stringify({error:String(error),stack:error.stack})));
"""

def cycle(exe, profile, directory, device, seed, port):
    profile.mkdir(exist_ok=True)
    (profile / "user.js").write_text(
        f'user_pref("marionette.port", {port});\n'
        'user_pref("browser.shell.checkDefaultBrowser", false);\n'
        'user_pref("browser.aboutwelcome.enabled", false);\n'
        'user_pref("browser.startup.homepage_override.mstone", "ignore");\n',
        encoding="utf-8")
    env = os.environ.copy()
    env["MOZ_REMOTE_ALLOW_SYSTEM_ACCESS"] = "1"
    process = subprocess.Popen([str(exe), "-headless", "-new-instance", "-profile", str(profile),
                                "--marionette", "about:blank"], env=env)
    sock = None
    stream = None
    try:
        until = time.monotonic() + 90
        while time.monotonic() < until:
            if process.poll() is not None:
                raise RuntimeError("Test browser exited")
            try:
                sock = socket.create_connection(("127.0.0.1",port),timeout=3)
                stream = sock.makefile("rb")
                hello = read_packet(stream)
            except (OSError, RuntimeError) as error:
                if stream is not None:
                    stream.close()
                if sock is not None:
                    sock.close()
                sock = stream = None
                print(f"Waiting for Marionette on {port}: {error}",flush=True)
                time.sleep(1)
                continue
            if hello.get("marionetteProtocol") != 3:
                raise RuntimeError("Unexpected protocol")
            break
        if sock is None or stream is None:
            raise RuntimeError(f"No test Marionette connection on {port}")
        sock.settimeout(100)
        with stream:
            ident = 0
            def call(name,args):
                nonlocal ident
                ident += 1
                raw = json.dumps([0,ident,name,args]).encode()
                sock.sendall(str(len(raw)).encode()+b":"+raw)
                reply = read_packet(stream)
                if reply[:2] != [1,ident] or reply[2]:
                    raise RuntimeError(f"{name}: {reply}")
                return reply[3]
            call("WebDriver:NewSession",{})
            call("WebDriver:SetTimeouts",{"script":90000})
            call("Marionette:SetContext",{"value":"chrome"})
            def places(entries):
                raw_value = call("WebDriver:ExecuteAsyncScript",{"script":SCRIPT,"args":[json.dumps(seed),json.dumps(entries)],
                    "newSandbox":True,"sandbox":"default"}).get("value")
                if not isinstance(raw_value,str):
                    raise RuntimeError(f"Unexpected Marionette result: {raw_value!r}")
                value = json.loads(raw_value)
                if "error" in value or "bookmarks" not in value:
                    raise RuntimeError(str(value))
                return value["bookmarks"]
            local = places(None)
            print(f"{profile.name} export: {local}; files: {[p.name for p in directory.glob('*.wbs')]}",flush=True)
            assert seed in local, f"Missing seed bookmark: {local}"
            request = {"directory":str(directory),"deviceId":device,
                       "passphrase":"synthetic-only-gecko-roundtrip-secret","local":local}
            bridge = Path(__file__).with_name("ci-exchange.mjs")
            output = subprocess.run(["node",str(bridge)],input=json.dumps(request),text=True,
                                    capture_output=True,check=True,timeout=60)
            merged = json.loads(output.stdout)
            print(f"{profile.name} merged: {merged}",flush=True)
            expected = {item["url"] for item in local}
            if len(list(directory.glob("*.wbs"))) == 2:
                expected.update([A["url"], B["url"]])
            assert {item["url"] for item in merged} == expected, f"Transport mismatch: {merged}"
            result = places(merged)
            print(f"{profile.name} imported: {result}",flush=True)
            assert sorted(result,key=lambda x:x["url"]) == sorted(merged,key=lambda x:x["url"]), "Gecko import mismatch"
            call("Marionette:Quit",{"flags":["eAttemptQuit"]})
            process.wait(timeout=45)
            # Independent verification after graceful shutdown: read only the
            # disposable test profile database, not any installed user profile.
            db_file = profile / "places.sqlite"
            with closing(sqlite3.connect(db_file.resolve().as_uri() + "?mode=ro", uri=True)) as db:
                rows = db.execute(
                    "SELECT p.url, c.title FROM moz_bookmarks f "
                    "JOIN moz_bookmarks c ON c.parent=f.id "
                    "JOIN moz_places p ON p.id=c.fk "
                    "WHERE f.guid=? AND f.type=2 AND c.type=1 ORDER BY c.position",
                    (FOLDER,)).fetchall()
            persisted = [{"url":url,"title":title or ""} for url,title in rows]
            assert sorted(persisted,key=lambda x:x["url"]) == sorted(result,key=lambda x:x["url"]), f"Persisted bookmarks differ: {persisted}"
            print(f"Finished test profile {profile.name} on port {port}: persisted {persisted}",flush=True)
            return result
    finally:
        if stream is not None:
            stream.close()
        if sock:
            sock.close()
        if process.poll() is None:
            process.terminate()
            try:
                process.wait(timeout=20)
            except subprocess.TimeoutExpired:
                process.kill()
                process.wait()

if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("exe",type=Path)
    exe = parser.parse_args().exe.resolve(strict=True)
    with tempfile.TemporaryDirectory(prefix="wolf-gecko-sync-ci-") as directory:
        root = Path(directory)
        shared = root / "shared"
        shared.mkdir()
        one, two = root / "one", root / "two"
        d1,d2 = "a"*32,"b"*32
        assert cycle(exe,one,shared,d1,A,28281) == [A]
        result = cycle(exe,two,shared,d2,B,28282)
        assert sorted(result,key=lambda x:x["url"]) == [A,B], result
        result = cycle(exe,one,shared,d1,A,28283)
        assert sorted(result,key=lambda x:x["url"]) == [A,B], result
        result = cycle(exe,two,shared,d2,B,28284)
        assert sorted(result,key=lambda x:x["url"]) == [A,B], result
        assert len(list(shared.glob("*.wbs"))) == 2
        print("Real WOLF Gecko test profiles exchanged synthetic bookmarks without duplicates.")
