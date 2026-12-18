"""Tiny fake of the GitHub endpoints the app uses, for offline tests.
Run:  python3 tools/fake_github.py   then start the app with
  LOGBOOK_GITHUB_API=http://127.0.0.1:8765 LOGBOOK_GITHUB_WEB=http://127.0.0.1:8765
  LOGBOOK_GITHUB_CLIENT_ID=test   godot --path . -- --demo
Committed files are written to /tmp/fake_github_commits/."""
import base64, http.server, json, os, urllib.parse

polls = {"n": 0}
OUT = "/tmp/fake_github_commits"

class H(http.server.BaseHTTPRequestHandler):
    def reply(self, code, obj):
        self.send_response(code)
        self.send_header("Content-Type", "application/json")
        self.end_headers()
        self.wfile.write(json.dumps(obj).encode())

    def do_POST(self):
        body = urllib.parse.parse_qs(self.rfile.read(int(self.headers["Content-Length"])).decode())
        if self.path == "/login/device/code":
            return self.reply(200, {"device_code": "dev123", "user_code": "WXYZ-1234", "verification_uri": "https://github.com/login/device",
                                    "interval": 1, "expires_in": 900})
        if self.path == "/login/oauth/access_token":
            polls["n"] += 1
            if polls["n"] < 2:
                return self.reply(200, {"error": "authorization_pending"})
            return self.reply(200, {"access_token": "gho_fake", "token_type": "bearer", "scope": "repo"})
        self.reply(404, {"message": "Not Found"})

    def do_GET(self):
        p = self.path.split("?")[0]
        if p == "/user": return self.reply(200, {"login": "demo-user"})
        if p == "/user/repos":
            return self.reply(200, [{"full_name": n, "permissions": {"push": True}} for n in ["demo-user/engineering-logbook", "demo-user/robot-arm"]])
        if p.endswith("/branches"): return self.reply(200, [{"name": "main"}, {"name": "logbook"}])
        if p.count("/") == 3 and p.startswith("/repos/"): return self.reply(200, {"default_branch": "main"})
        self.reply(404, {"message": "Not Found"})

    def do_PUT(self):
        b = json.loads(self.rfile.read(int(self.headers["Content-Length"])))
        name = self.path.split("/contents/")[1]
        os.makedirs(OUT, exist_ok=True)
        open(os.path.join(OUT, os.path.basename(name)), "wb").write(base64.b64decode(b["content"]))
        print("COMMIT", self.headers.get("Authorization"), self.path, b["branch"], b["message"], flush=True)
        self.reply(201, {"content": {"html_url": "https://github.com" + self.path.replace("/repos", "").replace("/contents", "/blob/" + b["branch"])}})

http.server.HTTPServer(("127.0.0.1", 8765), H).serve_forever()
