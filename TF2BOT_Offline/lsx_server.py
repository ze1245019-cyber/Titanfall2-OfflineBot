#!/usr/bin/env python3
"""Minimal offline EA LSX server for Titanfall 2 (127.0.0.1:3216).

Protocol and templates adapted from the open-source EAappEmulater project
(CrazyZhang666/EAappEmulater). No online EA services are contacted.
"""
import os
import re
import sys
import time
import socket
import socketserver
import threading
import traceback
from datetime import datetime

HERE = os.path.dirname(os.path.abspath(__file__))
TEMPLATE_ROOT = os.path.join(HERE, "assets", "LSX")
LOG_PATH = os.path.join(HERE, "logs", "lsx_server.log")

from Crypto.Cipher import AES
from Crypto.Util.Padding import pad, unpad

START_KEY = "cacf897a20b6d612ad0c05e011df52bb"
HOST = "127.0.0.1"
PORT = 3216
GAME_VERSION = "2.0.11.0"
LOCALE = "zh_CN"
UID = "1000000000001"
PLAYER_NAME = "OfflinePlayer"
AVATAR_ID = ""
LICENSE_VALUE = os.environ.get("TF2_OFFLINE_LICENSE", "OFFLINE")
AUTH_CODE = os.environ.get("TF2_OFFLINE_AUTHCODE", "OFFLINE")

log_lock = threading.Lock()

try:
    sys.stdout.reconfigure(encoding="utf-8", errors="replace")
    sys.stderr.reconfigure(encoding="utf-8", errors="replace")
except Exception:
    pass


def log(msg):
    line = "[%s] %s" % (datetime.now().strftime("%Y-%m-%d %H:%M:%S"), msg)
    with log_lock:
        print(line, flush=True)
        try:
            os.makedirs(os.path.dirname(LOG_PATH), exist_ok=True)
            with open(LOG_PATH, "a", encoding="utf-8") as f:
                f.write(line + "\n")
        except Exception:
            pass


def load_template(subdir, name):
    with open(os.path.join(TEMPLATE_ROOT, subdir, name), "r", encoding="utf-8") as f:
        return f.read()


# ---- EaCrypto port (from EAappEmulater Core/EaCrypto.cs) ----
class CRandom:
    def __init__(self):
        self._state = 0

    def seed(self, seed):
        self._state = seed & 0xFFFFFFFF

    def rand(self):
        self._state = (self._state * 214013 + 2531011) & 0xFFFFFFFF
        return (self._state >> 16) & 0xFFFF


def get_byte_array(data):
    data = data.lower()
    h = "".join(c for c in data if c in "0123456789abcdef")
    if len(h) % 2 != 0:
        return b""
    return bytes.fromhex(h)


def byte_array_to_hex(b):
    return b.hex()


def aes_ecb(codec, data):
    try:
        if codec == "enc":
            cipher = AES.new(bytes(range(16)), AES.MODE_ECB)
            return cipher.encrypt(pad(data, 16))
        else:
            cipher = AES.new(bytes(range(16)), AES.MODE_ECB)
            return unpad(cipher.decrypt(data), 16)
    except Exception:
        return b""


def get_aes_by_key(key):
    return AES.new(key, AES.MODE_ECB)


def encrypt_key(aes, data):
    try:
        ct = aes.encrypt(pad(data, 16))
        return ct.hex()
    except Exception:
        return ""


def decrypt_key(aes, data):
    try:
        pt = unpad(aes.decrypt(data), 16)
        return pt.decode("ascii")
    except Exception:
        return ""


def check_challenge_response(response, key):
    try:
        data = get_byte_array(response)
        aes = get_aes_by_key(bytes([0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15]))
        return decrypt_key(aes, data) == key
    except Exception:
        return False


def make_challenge_response(key):
    aes = get_aes_by_key(bytes([0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15]))
    return encrypt_key(aes, key.encode("ascii"))


def get_lsx_key(seed):
    rnd = CRandom()
    rnd.seed(7)
    rnd.seed((rnd.rand() + seed) & 0xFFFFFFFF)
    return bytes(rnd.rand() & 0xFF for _ in range(16))


def lsx_decrypt_bf4(data, seed):
    if not data or not data.strip():
        return ""
    aes = get_aes_by_key(get_lsx_key(seed))
    return decrypt_key(aes, get_byte_array(data))


def lsx_encrypt_bf4(data, seed):
    if not data or not data.strip():
        return ""
    aes = get_aes_by_key(get_lsx_key(seed))
    return encrypt_key(aes, data.encode("utf-8"))


def lsx_decrypt_bfh(data):
    if not data or not data.strip():
        return ""
    aes = get_aes_by_key(bytes([0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15]))
    return decrypt_key(aes, get_byte_array(data))


def lsx_encrypt_bfh(data):
    if not data or not data.strip():
        return ""
    aes = get_aes_by_key(bytes([0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15]))
    return encrypt_key(aes, data.encode("ascii"))


# ---- Templates ----
BFV = [load_template("BFV", "%02d.xml" % i) for i in range(33)]
BFH = [load_template("BFH", "%02d.xml" % i) for i in range(17)]
TTF2 = [load_template("TTF2", "%02d.xml" % i) for i in range(1)]

BFV[0] = BFV[0].replace("##KEY##", START_KEY) + "\0"
BFV[1] = BFV[1] + "\0"


def subst(text, **kwargs):
    for k, v in kwargs.items():
        text = text.replace(k, str(v))
    return text


def handle_bfv(req, content_id):
    if not req or not req.strip():
        return ""
    parts = req.split('"')
    if len(parts) < 5:
        log("bad BFV request: %r" % req[:200])
        return ""
    rid = parts[3]
    rtype = parts[4]
    log("LSX BFV request id=%s type=%s contentId=%s" % (rid, rtype, content_id))
    log("  raw: %r" % req[:800])

    if rtype == "><GetConfig version=":
        return subst(BFV[2], **{"##ID##": rid})
    if rtype == "><GetAuthCode ClientId=":
        return subst(BFV[3], **{"##ID##": rid, "##AuthCode##": AUTH_CODE})
    if rtype == "><GetAuthCode UserId=":
        return subst(BFV[3], **{"##ID##": rid, "##AuthCode##": AUTH_CODE})
    if rtype == "><GetBlockList version=":
        return subst(BFV[4], **{"##ID##": rid})
    if rtype == "><GetGameInfo GameInfoId=":
        which = parts[5] if len(parts) > 5 else ""
        if which == "FREETRIAL":
            return subst(BFV[19], **{"##ID##": rid})
        if which == "UPTODATE":
            return subst(BFV[20], **{"##ID##": rid, "##Locale##": "true"})
        if which == "INSTALLED_LANGUAGE":
            return subst(BFV[20], **{"##ID##": rid, "##Locale##": LOCALE})
        return subst(BFV[5], **{"##ID##": rid})
    if rtype == "><GetInternetConnectedState version=":
        return subst(BFV[6], **{"##ID##": rid})
    if rtype == "><GetPresence UserId=":
        return subst(BFV[7], **{"##ID##": rid})
    if rtype == "><GetProfile index=":
        return subst(BFV[8], **{"##ID##": rid, "##PID##": UID, "##DSNM##": PLAYER_NAME, "##UID##": UID, "##AvatarId##": AVATAR_ID})
    if rtype == "><RequestLicense UserId=":
        return subst(BFV[15], **{"##ID##": rid, "##License##": LICENSE_VALUE})
    if rtype == "><GetSetting SettingId=":
        which = parts[5] if len(parts) > 5 else ""
        if which == "ENVIRONMENT":
            return subst(BFV[9], **{"##ID##": rid})
        if which in ("IS_IGO_AVAILABLE", "IS_IGO_ENABLED"):
            return subst(BFV[10], **{"##ID##": rid})
        return ""
    if rtype == "><QueryFriends UserId=":
        return subst(BFV[11], **{"##ID##": rid})
    if rtype == "><QueryImage ImageId=":
        return ""
    if rtype == "><QueryPresence UserId=":
        return subst(BFV[13], **{"##ID##": rid, "##UID##": UID})
    if rtype == "><SetPresence UserId=":
        return subst(BFV[14], **{"##ID##": rid})
    if rtype == "><GetAllGameInfo version=":
        return subst(TTF2[0], **{"##ID##": rid, "##SystemTime##": datetime.now().strftime("%Y-%m-%dT%H:%M:%S"), "##Locale##": LOCALE, "##Version##": GAME_VERSION})
    if rtype == "><IsProgressiveInstallationAvailable ItemId=":
        return subst(BFV[17].replace("Origin.OFR.50.0004342", "Origin.OFR.50.0001455"), **{"##ID##": rid})
    if rtype == "><QueryContent UserId=":
        if content_id == "16426154":
            return subst(BFV[30], **{"##ID##": rid})
        if content_id == "16426154_beta":
            return subst(BFV[32], **{"##ID##": rid})
        # TTF2 content: adapt BF1 template to a TF2-looking content entry.
        if content_id == "1039093":
            resp = '<LSX><Response id="%s" sender="EbisuSDK"><QueryContentResponse>' % rid
            resp += '<Content Gamestate="READY_TO_PLAY" progressValue="0" contentID="Origin.OFR.50.0002300" installedVersion="%s" availableVersion="%s" displayName="Titanfall 2" />' % (GAME_VERSION, GAME_VERSION)
            resp += '</QueryContentResponse></Response></LSX>'
            return resp
        return subst(BFV[18], **{"##ID##": rid})
    if rtype == "><QueryEntitlements UserId=":
        if content_id in ("198387", "16426154"):
            return subst(BFV[29], **{"##ID##": rid})
        if content_id == "16426154_beta":
            return subst(BFV[31], **{"##ID##": rid})
        return subst(BFV[21], **{"##ID##": rid})
    if rtype == "><QueryOffers UserId=":
        return subst(BFV[22], **{"##ID##": rid})
    if rtype == "><SetDownloaderUtilization Utilization=":
        return subst(BFV[23], **{"##ID##": rid})
    if rtype == "><QueryChunkStatus ItemId=":
        return subst(BFV[24], **{"##ID##": rid})
    if rtype == "><GetPresenceVisibility UserId=":
        return subst(BFV[25], **{"##ID##": rid})
    if rtype == "><GetWalletBalance UserId=":
        return subst(BFV[26], **{"##ID##": rid})
    if rtype == "><GetSettings version=":
        return subst(BFV[28], **{"##ID##": rid})

    log("  unhandled BFV request type: %r" % rtype)
    return ""


def handle_bfh(req):
    if not req or not req.strip():
        return ""
    parts = req.split('"')
    if len(parts) < 5:
        log("bad BFH request: %r" % req[:200])
        return ""
    rid = parts[3]
    rtype = parts[4]
    log("LSX BFH request id=%s type=%s" % (rid, rtype))
    log("  raw: %r" % req[:800])
    if rtype == "><GetConfig version=":
        return subst(BFH[2], **{"##ID##": rid})
    if rtype == "><GetAuthCode version=":
        return subst(BFH[3], **{"##ID##": rid, "##AuthCode##": AUTH_CODE})
    if rtype == "><GetAuthCode UserId=":
        return subst(BFV[3], **{"##ID##": rid, "##AuthCode##": AUTH_CODE})
    if rtype == "><GetBlockList version=":
        return subst(BFH[4], **{"##ID##": rid})
    if rtype == "><GetGameInfo version=":
        return subst(BFH[5], **{"##ID##": rid})
    if rtype == "><GetInternetConnectedState version=":
        return subst(BFH[6], **{"##ID##": rid})
    if rtype == "><GetPresence version=":
        return subst(BFH[7], **{"##ID##": rid})
    if rtype == "><GetProfile version=":
        return subst(BFH[8], **{"##ID##": rid, "##PID##": UID, "##DSNM##": PLAYER_NAME, "##UID##": UID})
    if rtype == "><RequestLicense UserId=":
        return subst(BFH[15], **{"##ID##": rid})
    if rtype == "><GetSetting version=":
        which = parts[7] if len(parts) > 7 else ""
        if which == "ENVIRONMENT":
            return subst(BFH[9], **{"##ID##": rid})
        if which in ("IS_IGO_AVAILABLE", " SettingId="):
            return subst(BFH[10], **{"##ID##": rid})
        return ""
    if rtype == "><QueryFriends UserId=":
        return subst(BFH[11], **{"##ID##": rid})
    if rtype == "><QueryImage ImageId=":
        return subst(BFH[12], **{"##ID##": rid})
    if rtype == "><QueryPresence UserId=":
        return subst(BFH[13], **{"##ID##": rid})
    if rtype == "><SetPresence version=":
        return subst(BFH[14], **{"##ID##": rid})
    if rtype == "><GetAuthToken version=":
        return subst(BFH[16], **{"##ID##": rid, "##AuthCode##": os.environ.get("EALaunchUserAuthToken", "")})
    log("  unhandled BFH request type: %r" % rtype)
    return ""


def read_cstr(sock):
    data = bytearray()
    while True:
        b = sock.recv(1)
        if not b:
            return None
        if b == b"\x00":
            return bytes(data)
        data.extend(b)


class LSXHandler(socketserver.BaseRequestHandler):
    def handle(self):
        s = self.request
        s.settimeout(120)
        peer = self.client_address
        log("client connected %s:%s" % peer)
        try:
            # 1. Server challenge
            s.sendall(BFV[0].encode("utf-8"))
            raw = read_cstr(s)
            if raw is None:
                log("client closed before challenge response")
                return
            text = raw.decode("utf-8", errors="replace")
            log("challenge response: %r" % text[:1200])
            m_cid = re.search(r"<ContentId>(.*?)</ContentId>", text)
            content_id = m_cid.group(1) if m_cid else ""
            m_ver = re.search(r'<ChallengeResponse[^>]*\bversion="([^"]*)"', text)
            version = m_ver.group(1) if m_ver else ""
            parts = text.split('"')
            if version == "2":
                response = parts[7] if len(parts) > 7 else ""
                key = parts[9] if len(parts) > 9 else ""
            else:
                response = parts[5] if len(parts) > 5 else ""
                key = parts[7] if len(parts) > 7 else ""
            if not check_challenge_response(response, START_KEY):
                log("challenge response check FAILED (contentId=%r version=%r response=%r key=%r)" % (content_id, version, response, key))
                return
            new_resp = make_challenge_response(key)
            seed = (ord(new_resp[0]) << 8) | ord(new_resp[1])
            resp = subst(BFH[1], **{"##RESPONSE##": new_resp, "##ID##": parts[3] if len(parts) > 3 else ""}) + "\0"
            s.sendall(resp.encode("utf-8"))
            log("handshake OK contentId=%r version=%r seed=%d" % (content_id, version, seed))
            # 2. Encrypted request loop
            while True:
                raw = read_cstr(s)
                if raw is None:
                    break
                enc = raw.decode("ascii", errors="replace")
                if version == "2":
                    req = lsx_decrypt_bfh(enc)
                    log("decrypted BFH request: %r" % req[:2000])
                    out = handle_bfh(req)
                    outenc = lsx_encrypt_bfh(out)
                else:
                    req = lsx_decrypt_bf4(enc, seed)
                    log("decrypted BFV request: %r" % req[:2000])
                    out = handle_bfv(req, content_id)
                    outenc = lsx_encrypt_bf4(out, seed)
                log("reply (plaintext): %r" % out[:800])
                s.sendall(outenc.encode("ascii") + b"\0")
        except socket.timeout:
            log("client timeout %s:%s" % peer)
        except Exception as e:
            log("client error: %s\n%s" % (e, traceback.format_exc()))
        finally:
            try:
                s.close()
            except Exception:
                pass
            log("client closed %s:%s" % peer)


class ThreadingTCPServer(socketserver.ThreadingMixIn, socketserver.TCPServer):
    allow_reuse_address = True
    daemon_threads = True


if __name__ == "__main__":
    os.makedirs(os.path.dirname(LOG_PATH), exist_ok=True)
    log("starting LSX server on %s:%d" % (HOST, PORT))
    with ThreadingTCPServer((HOST, PORT), LSXHandler) as server:
        try:
            server.serve_forever()
        except KeyboardInterrupt:
            log("stopping LSX server")
