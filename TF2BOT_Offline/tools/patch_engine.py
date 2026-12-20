import hashlib
import os
import shutil
import sys

TOOLS_DIR = os.path.dirname(os.path.abspath(__file__))
PACKAGE_DIR = os.path.dirname(TOOLS_DIR)
GAME_DIR = os.path.dirname(PACKAGE_DIR)
ENGINE = os.path.join(GAME_DIR, "bin", "x64_retail", "engine.dll")
BACKUP = os.path.join(PACKAGE_DIR, "backup", "engine.dll.original")

# Titanfall 2 v2.0.11.0 engine.dll file offsets.
# 0x182F70: origin-inited check -> return true
# 0x1594BB: RunFrameServer call that requests Stryder -> skip
# 0x183DBD: #ORIGIN_OFFLINE error path -> skip
# 0x183CAB: #ORIGIN_LOGGED_OUT error path -> skip
# 0x182BF6: Origin environment-setting error popup -> skip and continue
# 0x183D18: OriginUpdate failure -> bare Origin error text popup -> skip
PATCHES = [
    (0x182F70, bytes.fromhex("48 83 EC 28"), bytes.fromhex("B0 01 C3"), "origin-inited"),
    (0x1594BB, None, b"\x90" * 5, "stryder-call"),
    (0x183DBD, bytes.fromhex("75 1B"), bytes.fromhex("EB 1B"), "origin-offline-error-skip"),
    (0x183CAB, bytes.fromhex("74 15"), bytes.fromhex("EB 15"), "origin-loggedout-error-skip"),
    (0x182BF6, bytes.fromhex("74 1A"), bytes.fromhex("EB 1A"), "origin-env-error-skip"),
    (0x183D18, bytes.fromhex("74 3F"), bytes.fromhex("EB 3F"), "origin-update-error-skip"),
]


def sha256(path):
    h = hashlib.sha256()
    with open(path, "rb") as f:
        for chunk in iter(lambda: f.read(1024 * 1024), b""):
            h.update(chunk)
    return h.hexdigest()


def all_patched(data):
    for off, orig, patch, name in PATCHES:
        cur = bytes(data[off:off + len(patch)])
        if cur != patch:
            return False
    return True


def all_original(data):
    for off, orig, patch, name in PATCHES:
        cur = bytes(data[off:off + max(len(orig or b""), len(patch))])
        if name == "stryder-call":
            if cur[:1] != b"\xE8":
                return False
        elif not cur[:len(orig)] == orig:
            return False
    return True


def ensure_backup():
    os.makedirs(os.path.dirname(BACKUP), exist_ok=True)
    if not os.path.exists(BACKUP):
        data = open(ENGINE, "rb").read()
        if not all_original(data):
            raise SystemExit("engine.dll backup missing and the current file is already modified")
        shutil.copy2(ENGINE, BACKUP)
        print("created backup", BACKUP)
    print("backup sha256", sha256(BACKUP))


def status():
    data = open(ENGINE, "rb").read()
    for off, orig, patch, name in PATCHES:
        cur = data[off:off + max(len(patch), 5)]
        print("%s off=0x%X bytes=%s" % (name, off, cur.hex(" ")))


def patch():
    ensure_backup()
    data = bytearray(open(ENGINE, "rb").read())
    for off, orig, patch, name in PATCHES:
        cur = bytes(data[off:off + 8])
        if cur[:len(patch)] == patch:
            print("already patched", name)
            continue
        if name == "stryder-call":
            if cur[0] != 0xE8:
                raise SystemExit("%s: unexpected bytes at 0x%X: %s" % (name, off, cur.hex(" ")))
        elif orig is not None and cur[:len(orig)] != orig:
            raise SystemExit("%s: unexpected bytes at 0x%X: %s" % (name, off, cur.hex(" ")))
        data[off:off + len(patch)] = patch
        print("patched", name)
    with open(ENGINE, "wb") as f:
        f.write(data)
    print("engine sha256", sha256(ENGINE))
    status()


def restore():
    if not os.path.exists(BACKUP):
        raise SystemExit("no engine backup")
    shutil.copy2(BACKUP, ENGINE)
    print("restored engine.dll")
    print("engine sha256", sha256(ENGINE))
    status()


if __name__ == "__main__":
    cmd = sys.argv[1] if len(sys.argv) > 1 else "status"
    try:
        if cmd == "status":
            status()
        elif cmd == "patch":
            patch()
        elif cmd == "restore":
            restore()
        elif cmd == "backup":
            ensure_backup()
        else:
            raise SystemExit("usage: patch_engine.py status|patch|restore|backup")
    except SystemExit:
        raise
    except Exception as e:
        print("ERROR", e, file=sys.stderr)
        sys.exit(1)
