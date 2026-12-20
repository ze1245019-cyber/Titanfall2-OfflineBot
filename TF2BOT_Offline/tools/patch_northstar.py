import hashlib
import os
import shutil
import sys

import pefile

TOOLS_DIR = os.path.dirname(os.path.abspath(__file__))
PACKAGE_DIR = os.path.dirname(TOOLS_DIR)
GAME_DIR = os.path.dirname(PACKAGE_DIR)
NORTHSTAR = os.path.join(GAME_DIR, "R2Northstar", "Northstar.dll")
BACKUP = os.path.join(PACKAGE_DIR, "backup", "Northstar.dll.original")

# In ServerAuthenticationManager::VerifyPlayerName, this is the conditional jump
# that rejects an empty player name ("Invalid Name.").
NS_RVA = 0x1FE4A0
NS_ORIGINAL = bytes.fromhex("74 4E")
NS_PATCH = bytes.fromhex("90 90")


def sha256(path):
    h = hashlib.sha256()
    with open(path, "rb") as f:
        for chunk in iter(lambda: f.read(1024 * 1024), b""):
            h.update(chunk)
    return h.hexdigest()


def file_offset():
    pe = pefile.PE(NORTHSTAR)
    return pe.get_offset_from_rva(NS_RVA)


def ensure_backup():
    os.makedirs(os.path.dirname(BACKUP), exist_ok=True)
    if not os.path.exists(BACKUP):
        data = open(NORTHSTAR, "rb").read()
        cur = data[file_offset():file_offset() + 2]
        if cur != NS_ORIGINAL:
            raise SystemExit("Northstar.dll backup missing and current file is already modified")
        shutil.copy2(NORTHSTAR, BACKUP)
        print("created backup", BACKUP)
    print("backup sha256", sha256(BACKUP))


def status():
    off = file_offset()
    data = open(NORTHSTAR, "rb").read()
    print("VerifyPlayerName empty-name branch off=0x%X bytes=%s" % (off, data[off:off + 6].hex(" ")))


def patch():
    ensure_backup()
    off = file_offset()
    with open(NORTHSTAR, "rb") as f:
        f.seek(off)
        cur = f.read(2)
    if cur == NS_PATCH:
        print("already patched northstar-empty-name")
    elif cur == NS_ORIGINAL:
        # r+b in-place write avoids a transient 'wb' open failure seen on this
        # game installation (it also avoids truncating the DLL on errors).
        with open(NORTHSTAR, "r+b") as f:
            f.seek(off)
            f.write(NS_PATCH)
        print("patched northstar-empty-name")
    else:
        raise SystemExit("unexpected Northstar.dll bytes at 0x%X: %s" % (off, cur.hex(" ")))
    print("northstar sha256", sha256(NORTHSTAR))
    status()


def restore():
    if not os.path.exists(BACKUP):
        raise SystemExit("no Northstar.dll backup")
    shutil.copy2(BACKUP, NORTHSTAR)
    print("restored Northstar.dll")
    print("northstar sha256", sha256(NORTHSTAR))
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
            raise SystemExit("usage: patch_northstar.py status|patch|restore|backup")
    except SystemExit:
        raise
    except Exception as e:
        print("ERROR", e, file=sys.stderr)
        sys.exit(1)
