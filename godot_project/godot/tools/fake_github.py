"""Tiny fake of the GitHub endpoints the app uses, for offline tests.
Run:  python3 tools/fake_github.py [folder] [port]   then start the app with
  LOGBOOK_GITHUB_API=http://127.0.0.1:8765 LOGBOOK_GITHUB_WEB=http://127.0.0.1:8765
  LOGBOOK_GITHUB_CLIENT_ID=test   godot --path . -- --demo
Committed files are written to the folder (default: fake_github_commits in the
temporary folder). While a file called "down" is in that folder every upload
fails, to test what happens when GitHub can't be reached."""
import base64, hashlib, http.server, json, os, sys, tempfile, urllib.parse

polls = {"n": 0}
OUT = sys.argv[1] if len(sys.argv) > 1 else os.path.join(tempfile.gettempdir(), "fake_github_commits")
PORT = int(sys.argv[2]) if len(sys.argv) > 2 else 8765
os.makedirs(OUT, exist_ok=True)

def saved(path):
    """Where a repository path is kept (flat, and always inside OUT)."""
    return os.path.join(OUT, os.path.basename(urllib.parse.unquote(path.split("/contents/")[1])))

class H(http.server.BaseHTTPRequestHandler):
    def reply(self, code, obj):
        self.send_response(code)
        self.send_header("Content-Type", "application/json")
        self.end_headers()
        self.wfile.write(json.dumps(obj).encode())

    def web(self, branch):
        return "https://github.com" + self.path.split("?")[0].replace("/repos", "").replace("/contents", "/blob/" + branch)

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
        if "/contents/" in p and os.path.exists(saved(p)):
            sha = hashlib.sha1(open(saved(p), "rb").read()).hexdigest()
            return self.reply(200, {"sha": sha, "size": os.path.getsize(saved(p)), "html_url": self.web("main")})
        self.reply(404, {"message": "Not Found"})

    def do_PUT(self):
        b = json.loads(self.rfile.read(int(self.headers["Content-Length"])))
        if os.path.exists(os.path.join(OUT, "down")):
            print("REFUSED", self.path, flush=True)
            return self.reply(503, {"message": "Service Unavailable (test)"})
        open(saved(self.path), "wb").write(base64.b64decode(b["content"]))
        print("COMMIT", self.headers.get("Authorization"), self.path, b["branch"], b["message"], flush=True)
        self.reply(201, {"content": {"html_url": self.web(b["branch"])}})

    def log_message(self, *a): pass

http.server.ThreadingHTTPServer(("127.0.0.1", PORT), H).serve_forever()
