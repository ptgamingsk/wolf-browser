"""Local-only login form for manual Chromium password manager tests.
Dummy credentials only. No submitted form bodies are saved or logged.
"""
from http.server import BaseHTTPRequestHandler, HTTPServer
from urllib.parse import parse_qs

FORM = b"""<!doctype html><html lang="sk"><meta charset="utf-8">
<title>WOLF test hesiel</title><h1>Testovaci ucet - nepouzivaj skutocne hesla</h1>
<p>Testovacie meno: wolf-test. Testovacie heslo: WolfDemoOnly!123</p>
<form action="/login" method="post">
<label>Meno <input name="username" autocomplete="username" required></label>
<label>Heslo <input type="password" name="password" autocomplete="current-password" required></label>
<button type="submit">Prihlasit</button></form></html>"""

class Handler(BaseHTTPRequestHandler):
    def log_message(self, *_):
        pass

    def send_html(self, status, body):
        self.send_response(status)
        self.send_header("Content-Type", "text/html; charset=utf-8")
        self.send_header("Cache-Control", "no-store")
        self.send_header("Content-Length", str(len(body)))
        self.end_headers()
        self.wfile.write(body)

    def do_GET(self):
        if self.path == "/":
            self.send_html(200, FORM)
        elif self.path == "/success":
            self.send_html(200, b'<h1>Test OK</h1><a href="/">Test prihlasenia znova</a>')
        else:
            self.send_html(404, b"Not found")

    def do_POST(self):
        if self.path != "/login":
            self.send_html(404, b"Not found")
            return
        try:
            n = int(self.headers.get("Content-Length", "0"))
        except ValueError:
            n = 0
        if not 0 < n <= 2048:
            self.send_html(400, b"Invalid test submission")
            return
        fields = parse_qs(self.rfile.read(n).decode("utf-8", errors="replace"))
        if fields.get("username") == ["wolf-test"] and fields.get("password") == ["WolfDemoOnly!123"]:
            self.send_response(303)
            self.send_header("Location", "/success")
            self.end_headers()
        else:
            self.send_html(403, b"Use the dummy test credentials only.")

if __name__ == "__main__":
    print("Local test only: http://127.0.0.1:8765/")
    HTTPServer(("127.0.0.1", 8765), Handler).serve_forever()
