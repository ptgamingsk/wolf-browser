"""Native Gecko password and download tests; disposable CI profiles only."""
import argparse
from contextlib import contextmanager
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
import json
import os
from pathlib import Path
import socket
import subprocess
import tempfile
import threading
import time
from verify_ui import read_packet

PAYLOAD = b"WOLF synthetic download fixture\n" * 256

class Handler(BaseHTTPRequestHandler):
    def do_GET(self):
        if self.path != "/wolf-fixture.txt":
            self.send_error(404)
            return
        self.send_response(200)
        self.send_header("Content-Type", "text/plain")
        self.send_header("Content-Length", str(len(PAYLOAD)))
        self.end_headers()
        self.wfile.write(PAYLOAD)

@contextmanager
def browser(exe, profile):
    profile.mkdir(exist_ok=True)
    with socket.socket() as listener:
        listener.bind(("127.0.0.1", 0))
        port = listener.getsockname()[1]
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
    sock = stream = None
    try:
        until = time.monotonic() + 90
        while time.monotonic() < until:
            if process.poll() is not None:
                raise RuntimeError(f"Browser exited: {process.returncode}")
            try:
                sock = socket.create_connection(("127.0.0.1", port), timeout=3)
                stream = sock.makefile("rb")
                hello = read_packet(stream)
            except (OSError, RuntimeError):
                if stream is not None: stream.close()
                if sock is not None: sock.close()
                sock = stream = None
                time.sleep(0.5)
                continue
            if hello.get("marionetteProtocol") != 3:
                raise RuntimeError("Unexpected Marionette protocol")
            break
        if sock is None or stream is None:
            raise RuntimeError("No local browser automation handshake")
        sock.settimeout(100)
        ident = 0
        def call(name, args):
            nonlocal ident
            ident += 1
            data = json.dumps([0, ident, name, args]).encode()
            sock.sendall(str(len(data)).encode() + b":" + data)
            result = read_packet(stream)
            if result[:2] != [1, ident] or result[2]:
                raise RuntimeError(f"{name}: {result}")
            return result[3]
        call("WebDriver:NewSession", {})
        call("WebDriver:SetTimeouts", {"script": 90000})
        call("Marionette:SetContext", {"value": "chrome"})
        def execute(code, *args):
            wrapper = """
const input = JSON.parse(arguments[0]);
const done = arguments[arguments.length - 1];
(async () => {
""" + code + """
})().then(value => done(JSON.stringify({ok:true,value})),
          error => done(JSON.stringify({ok:false,error:String(error)})));
"""
            raw = call("WebDriver:ExecuteAsyncScript", {"script":wrapper,
                "args":[json.dumps(args)], "newSandbox":True,"sandbox":"default"})["value"]
            result = json.loads(raw)
            if not result["ok"]:
                raise RuntimeError(result["error"])
            return result["value"]
        yield execute
        call("Marionette:Quit", {"flags": ["eAttemptQuit"]})
        process.wait(timeout=45)
        if process.returncode:
            raise RuntimeError("Browser did not exit cleanly")
    finally:
        if stream is not None: stream.close()
        if sock is not None: sock.close()
        if process.poll() is None:
            process.terminate()
            try: process.wait(timeout=20)
            except subprocess.TimeoutExpired:
                process.kill()
                process.wait(timeout=20)

LOGIN = """
const origin = input[0];
const records = () => Services.logins.searchLoginsAsync({origin});
function check(ok, label) { if (!ok) throw Error(label); }
"""
ADD = LOGIN + """
check((await records()).length === 0, "Fresh profile already contains fixture");
const login = Cc["@mozilla.org/login-manager/loginInfo;1"].createInstance(Ci.nsILoginInfo);
login.init(origin, origin, null, "wolf-ci-user", "wolf-ci-fake-pass-A", "username", "password");
await Services.logins.addLoginAsync(login);
const found = await records();
check(found.length === 1 && found[0].username === "wolf-ci-user" &&
      found[0].password === "wolf-ci-fake-pass-A", "Save/read failed");
return true;
"""
EDIT = LOGIN + """
const found = await records();
check(found.length === 1 && found[0].password === "wolf-ci-fake-pass-A", "Restart persistence failed");
const replacement = found[0].clone();
replacement.password = "wolf-ci-fake-pass-B";
await Services.logins.modifyLoginAsync(found[0], replacement);
check((await records())[0].password === "wolf-ci-fake-pass-B", "Edit failed");
return true;
"""
DELETE = LOGIN + """
const found = await records();
check(found.length === 1 && found[0].password === "wolf-ci-fake-pass-B", "Edited login not persisted");
await Services.logins.removeLoginAsync(found[0]);
check((await records()).length === 0, "Delete failed");
return true;
"""
EMPTY = LOGIN + """
check((await records()).length === 0, "Profile isolation or deletion failed");
return true;
"""
DOWNLOAD = """
const [url, path] = input;
const { Downloads } = ChromeUtils.importESModule("resource://gre/modules/Downloads.sys.mjs");
const list = await Downloads.getList(Downloads.PUBLIC);
const item = await Downloads.createDownload({source:url, target:path});
await list.add(item);
await item.start();
if (!item.succeeded || !(await list.getAll()).includes(item))
    throw Error("Native download or manager list failed");
return {bytes:item.currentBytes, succeeded:item.succeeded};
"""
PREF_SET = """
Services.prefs.setBoolPref("browser.download.useDownloadDir", false);
Services.prefs.setBoolPref("browser.tabs.remote.warmup.enabled", false);
return true;
"""
PREF_CHECK = """
if (Services.prefs.getBoolPref("browser.download.useDownloadDir") ||
    Services.prefs.getBoolPref("browser.tabs.remote.warmup.enabled"))
    throw Error("Preference did not persist across restart");
return true;
"""
def main(exe):
    if os.environ.get("GITHUB_ACTIONS") != "true":
        raise RuntimeError("Disposable CI only")
    with tempfile.TemporaryDirectory(prefix="wolf-functional-ci-") as directory:
        root = Path(directory)
        one, two = root / "one", root / "two"
        target = root / "wolf-fixture.txt"
        with ThreadingHTTPServer(("127.0.0.1",0), Handler) as server:
            thread = threading.Thread(target=server.serve_forever, daemon=True)
            thread.start()
            try:
                origin = f"http://127.0.0.1:{server.server_port}"
                with browser(exe, one) as run:
                    assert run(ADD, origin)
                    assert run(PREF_SET)
                    result = run(DOWNLOAD, origin + "/wolf-fixture.txt", str(target))
                    assert result["succeeded"] and result["bytes"] == len(PAYLOAD), result
                    assert target.read_bytes() == PAYLOAD, "Downloaded bytes differ"
                print("Native password save and exact HTTP download passed.", flush=True)
                with browser(exe, two) as run:
                    assert run(EMPTY, origin)
                with browser(exe, one) as run:
                    assert run(PREF_CHECK)
                    assert run(EDIT, origin)
                with browser(exe, one) as run:
                    assert run(DELETE, origin)
                with browser(exe, one) as run:
                    assert run(EMPTY, origin)
                print("Profile isolation, restart persistence, edit, deletion and settings persistence passed.", flush=True)
            finally:
                server.shutdown()
                thread.join(timeout=5)

if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("exe", type=Path)
    main(parser.parse_args().exe.resolve(strict=True))
