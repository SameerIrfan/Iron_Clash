"""Checks the release App Bundle against Google Play's technical rules (workflow Phase 10) and the size budget (Phase 9).

    python Tools/play_check.py [bundle.aab]

Needs only what comes with Unity (bundletool, Java). Exit code 1 when something fails. What Play itself decides (Data safety,
content rating, signing with the upload key) is not checked here. Rules as of late 2026: check them in Play Console too.
"""
import glob
import os
import re
import struct
import subprocess
import sys
import tempfile
import xml.etree.ElementTree as ET
import zipfile

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
TARGET_SDK = 36
DOWNLOAD_BUDGET_MB = 150
PAGE = 16384
# What the game may ask for. A new one here needs a reason, and a line in the privacy policy.
PERMISSIONS = {
    "android.permission.INTERNET": "online matches",
    "android.permission.VIBRATE": "haptics",
}
NS = "{http://schemas.android.com/apk/res/android}"

failures = []


def check(ok, text):
    print(("  ok    " if ok else "  FAIL  ") + text)
    if not ok:
        failures.append(text)


def unity_tools():
    with open(os.path.join(ROOT, "IronClash", "ProjectSettings", "ProjectVersion.txt")) as f:
        version = re.search(r"m_EditorVersion: (\S+)", f.read()).group(1)
    for base in ("G:/Unity", "C:/Program Files/Unity/Hub/Editor"):
        android = f"{base}/{version}/Editor/Data/PlaybackEngines/AndroidPlayer"
        jars = glob.glob(android + "/Tools/bundletool-all-*.jar")
        if jars:
            return android + "/OpenJDK/bin/java.exe", jars[0]
    raise SystemExit(f"Unity {version} with Android support not found")


def bundletool(*args):
    java, jar = unity_tools()
    r = subprocess.run([java, "-jar", jar, *args], capture_output=True, text=True)
    if r.returncode != 0:
        raise SystemExit("bundletool: " + r.stderr.strip())
    return r.stdout


def elf_alignment(data):
    """The smallest alignment of a 64-bit library's loadable segments."""
    assert data[:4] == b"\x7fELF" and data[4] == 2
    offset, = struct.unpack_from("<Q", data, 32)
    size, count = struct.unpack_from("<HH", data, 54)
    segments = [struct.unpack_from("<IIQQQQQQ", data, offset + i * size) for i in range(count)]
    return min(s[7] for s in segments if s[0] == 1)


def main():
    bundle = sys.argv[1] if len(sys.argv) > 1 else os.path.join(ROOT, "IronClash", "Builds", "Android", "IronClash-release.aab")
    print(f"{bundle}: {os.path.getsize(bundle) / 1e6:.1f} MB")
    manifest = ET.fromstring(bundletool("dump", "manifest", "--bundle=" + bundle))
    app, sdk = manifest.find("application"), manifest.find("uses-sdk")

    print(f"\nManifest: {manifest.get('package')} {manifest.get(NS + 'versionName')} (code {manifest.get(NS + 'versionCode')})")
    target = int(sdk.get(NS + "targetSdkVersion"))
    check(target >= TARGET_SDK, f"target API {target} (Play wants {TARGET_SDK})")
    check(app.get(NS + "debuggable") != "true", "not debuggable")
    check(app.get(NS + "usesCleartextTraffic") != "true", "no unencrypted web traffic")
    asked = {p.get(NS + "name") for p in manifest.findall("uses-permission")}
    own = {p for p in asked if p.startswith(manifest.get("package") + ".")}
    extra = asked - own - set(PERMISSIONS)
    check(not extra, "permissions: " + ", ".join(sorted(p.split(".")[-1] for p in asked - own)) + (f" (not expected: {', '.join(sorted(extra))})" if extra else ""))
    exported = [a.get(NS + "name") for a in app if a.get(NS + "exported") == "true" and a.get(NS + "permission") is None]
    launchers = [a for a in exported if a and "unity3d" in a.lower()]
    check(len(exported) == len(launchers), "only the game itself can be opened by other apps" + ("" if len(exported) == len(launchers) else ": " + ", ".join(exported)))

    print("\nNative libraries")
    with zipfile.ZipFile(bundle) as z:
        libs = [n for n in z.namelist() if n.endswith(".so") and "/lib/" in n]
        abis = {n.split("/lib/")[1].split("/")[0] for n in libs}
        check("arm64-v8a" in abis, "64-bit: " + ", ".join(sorted(abis)))
        small = {n.split("/")[-1]: elf_alignment(z.read(n)) for n in libs if "arm64-v8a" in n or "x86_64" in n}
        bad = {n: a for n, a in small.items() if a < PAGE}
        check(not bad, f"{len(small)} libraries built for 16 KB memory pages" + (": not " + ", ".join(bad) if bad else ""))

    print("\nDownload")
    with tempfile.TemporaryDirectory() as tmp:
        apks = os.path.join(tmp, "game.apks")
        bundletool("build-apks", "--bundle=" + bundle, "--output=" + apks)
        out = bundletool("get-size", "total", "--apks=" + apks).strip().splitlines()
        biggest = max(int(v) for v in out[-1].split(","))
        check(biggest <= DOWNLOAD_BUDGET_MB * 1e6, f"{biggest / 1e6:.1f} MB at most (budget {DOWNLOAD_BUDGET_MB} MB)")

    print("\nStore texts (Docs/store/store-texts.md)")
    with open(os.path.join(ROOT, "Docs", "store", "store-texts.md"), encoding="utf-8") as f:
        texts = dict(re.findall(r"## ([^\n(]+?)(?: \([^\n]*\))?\n\n```\n(.*?)\n```", f.read(), re.S))
    for name, limit in (("Name", 30), ("Short description", 80), ("Full description", 4000), ("Release notes", 500)):
        n = len(texts.get(name, ""))
        check(0 < n <= limit, f"{name.lower()}: {n} of {limit} characters")

    print("\n" + ("PASSED" if not failures else f"{len(failures)} FAILED"))
    return 1 if failures else 0


if __name__ == "__main__":
    sys.exit(main())
