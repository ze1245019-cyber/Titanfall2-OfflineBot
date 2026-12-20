import json
import os
import sys
import threading
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from urllib.parse import parse_qs, urlparse

HOST = "127.0.0.1"
PORT = 8765
BASE_DIR = os.path.dirname(os.path.abspath(__file__))
LOG = os.path.join(BASE_DIR, "logs", "mock_master.log")
PERSISTENCE_DIR = os.path.join(BASE_DIR, "persistence")
DEFAULT_PDATA_PATH = os.path.join(BASE_DIR, "placeholder_playerdata.pdata")
DEFAULT_UID = "1000000000001"
DEFAULT_TOKEN = "LOCAL_OFFLINE_AUTH_TOKEN"
PERSISTENCE_LOCK = threading.Lock()
AUTH_TOKENS = {}

os.makedirs(os.path.dirname(LOG), exist_ok=True)
os.makedirs(PERSISTENCE_DIR, exist_ok=True)


def log(msg):
    with open(LOG, "a", encoding="utf-8") as f:
        f.write(msg + "\n")
    print(msg, flush=True)


def safe_uid(uid):
    uid = str(uid or DEFAULT_UID).strip()
    uid = "".join(ch for ch in uid if ch.isalnum() or ch in "-_")
    return uid or DEFAULT_UID


def pdata_path(uid):
    return os.path.join(PERSISTENCE_DIR, safe_uid(uid) + ".pdata")


def load_pdata(uid):
    path = pdata_path(uid)
    try:
        if os.path.isfile(path):
            with open(path, "rb") as f:
                data = f.read()
            if data:
                return data
    except OSError as e:
        log(f"read persistence failed for {uid}: {e}")

    try:
        with open(DEFAULT_PDATA_PATH, "rb") as f:
            data = f.read()
        if data:
            return data
        log("default pdata file is empty")
    except OSError as e:
        log(f"read default pdata failed: {e}")
    return b""


def save_pdata(uid, data):
    if not data:
        log(f"reject empty pdata write for {uid}")
        return False
    if len(data) < 1024 or len(data) > 0x20000:
        log(f"reject pdata write for {uid}: unexpected size {len(data)}")
        return False

    path = pdata_path(uid)
    with PERSISTENCE_LOCK:
        try:
            if os.path.isfile(path):
                with open(path, "rb") as f:
                    old = f.read()
                if old == data:
                    log(f"pdata unchanged for {uid} ({len(data)} bytes)")
                    return True
                with open(path + ".bak", "wb") as f:
                    f.write(old)
            tmp = path + ".tmp"
            with open(tmp, "wb") as f:
                f.write(data)
            os.replace(tmp, path)
            log(f"saved pdata for {uid}: {len(data)} bytes -> {path}")
            return True
        except OSError as e:
            log(f"write pdata failed for {uid}: {e}")
            return False


def parse_multipart_pdata(body, content_type):
    if "boundary=" not in content_type:
        return None
    boundary = content_type.split("boundary=", 1)[1].split(";", 1)[0].strip()
    if boundary.startswith('"') and boundary.endswith('"'):
        boundary = boundary[1:-1]
    if not boundary:
        return None

    delimiter = b"--" + boundary.encode("ascii", "ignore")
    for part in body.split(delimiter):
        if b'name="pdata"' not in part:
            continue
        marker = b"\r\n\r\n"
        pos = part.find(marker)
        if pos < 0:
            continue
        data = part[pos + len(marker):]
        if data.endswith(b"\r\n"):
            data = data[:-2]
        return data
    return None


class Handler(BaseHTTPRequestHandler):
    def _send(self, code, obj):
        body = json.dumps(obj).encode("utf-8")
        self.send_response(code)
        self.send_header("Content-Type", "application/json")
        self.send_header("Content-Length", str(len(body)))
        self.end_headers()
        self.wfile.write(body)

    def _send_bytes(self, code, body):
        self.send_response(code)
        self.send_header("Content-Type", "application/octet-stream")
        self.send_header("Content-Length", str(len(body)))
        self.end_headers()
        self.wfile.write(body)

    def do_GET(self):
        parsed = urlparse(self.path)
        path = parsed.path
        query = parse_qs(parsed.query)
        log(f"GET {self.path}")

        if path == "/client/origin_auth":
            self._send(200, {"success": True, "token": "LOCAL_OFFLINE_MASTER_TOKEN"})
            return
        if path.rstrip("/") == "/client/servers":
            self._send(200, {"success": True, "servers": []})
            return
        if path == "/client/mainmenupromos":
            self._send(200, {
                "newInfo": {"Title1": "", "Title2": "", "Title3": ""},
                "largeButton": {"Title": "", "Text": "", "Url": "", "ImageIndex": 0},
                "smallButton1": {"Title": "", "Url": "", "ImageIndex": 0},
                "smallButton2": {"Title": "", "Url": "", "ImageIndex": 0},
            })
            return
        if path == "/client/auth_with_self":
            uid = safe_uid((query.get("id") or [DEFAULT_UID])[0])
            data = load_pdata(uid)
            AUTH_TOKENS[DEFAULT_TOKEN] = uid
            self._send(200, {
                "success": True,
                "id": uid,
                "authToken": DEFAULT_TOKEN,
                "persistentData": list(data),
            })
            log(f"auth_with_self uid={uid} pdata={len(data)}")
            return
        if path == "/server/connect":
            token = (query.get("token") or [""])[0]
            uid = AUTH_TOKENS.get(token, DEFAULT_UID)
            data = load_pdata(uid)
            self._send_bytes(200, data)
            log(f"server/connect token={token} uid={uid} pdata={len(data)}")
            return
        self._send(404, {"success": False, "error": "not found"})

    def do_POST(self):
        parsed = urlparse(self.path)
        path = parsed.path
        query = parse_qs(parsed.query)
        log(f"POST {self.path}")
        length = int(self.headers.get("Content-Length", "0") or "0")
        body = self.rfile.read(length) if length else b""

        if path == "/client/auth_with_self":
            uid = safe_uid((query.get("id") or [DEFAULT_UID])[0])
            data = load_pdata(uid)
            AUTH_TOKENS[DEFAULT_TOKEN] = uid
            self._send(200, {
                "success": True,
                "id": uid,
                "authToken": DEFAULT_TOKEN,
                "persistentData": list(data),
            })
            log(f"auth_with_self uid={uid} pdata={len(data)}")
            return

        if path == "/accounts/write_persistence":
            uid = safe_uid((query.get("id") or [DEFAULT_UID])[0])
            data = parse_multipart_pdata(body, self.headers.get("Content-Type", ""))
            if data is None:
                log(f"write_persistence uid={uid}: pdata part not found")
                self._send(400, {"success": False, "error": "pdata part not found"})
                return
            ok = save_pdata(uid, data)
            self._send(200 if ok else 500, {"success": bool(ok)})
            return

        self._send(200, {"success": True})

    def log_message(self, fmt, *args):
        pass


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8", errors="replace")
    server = ThreadingHTTPServer((HOST, PORT), Handler)
    log(f"mock master listening on http://{HOST}:{PORT}")
    server.serve_forever()
