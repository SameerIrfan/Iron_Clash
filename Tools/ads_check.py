"""Plays every ad case in the real game (Windows build) with the stand-in ad, about a minute.

    python Tools/ads_check.py

Prize ads (spin, supplies, repair, double coins), the after-match ad and when it must stay away, and ad kits that have no
ad, fail, never come up or report late. Pictures: Tools/shots/ads. Logs: Tools/logs/ads_*.log. Exit code 1 when something fails.
"""
import os
import re
import subprocess
import sys
from concurrent.futures import ThreadPoolExecutor

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
GAME = os.path.join(ROOT, "IronClash", "Builds", "Windows", "IronClash.exe")
SHOTS = os.path.join(ROOT, "Tools", "shots", "ads")
LOGS = os.path.join(ROOT, "Tools", "logs")
failures = []

AD = "press:Ad;wait:5.6;press:CloseAd;wait:0.6"
VETERAN = "wait:3;match:12;since:5"
HOME, GARAGE = "press:Panel/Home", "press:Panel/Garage"

CASES = {
    # name: (how the ads behave, or None for a build without ads; the steps)
    "spin": ("good", f"wait:3;daily;wait:2;shot:spin_free_first;adstate:start;press:SpinBtn;wait:3.2;shot:spin_offer;press:Ad;wait:1;shot:test_prize;adstate:up;wait:4.6;shot:test_earned;press:CloseAd;"
             f"wait:3.4;adstate:one;{AD};wait:3;adstate:two;shot:spin_used"),
    "shop": ("good", f"wait:3;shop;wait:2;shot:shop_1;adstate:start;{AD};adstate:one;shot:shop_2;{AD};adstate:two;shot:shop_used"),
    "repair": ("good", f"wait:3;damage:0.4;workshop;wait:2;shot:repair_offer;adstate:start;{AD};adstate:one;shot:repair_after"),
    "early": ("good", "wait:3;shop;adstate:start;press:Ad;wait:1;press:CloseAd;wait:2.6;shot:closed_early;adstate:end"),
    "late": ("late", f"wait:3;shop;adstate:start;{AD};wait:2;adstate:closed;wait:3;adstate:end"),
    "none": ("none", f"wait:3;shop;wait:2;adstate:start;shot:none;{VETERAN};fight;fight;{HOME};wait:0.5;adstate:end"),
    "fail": ("fail", f"wait:3;shop;press:Ad;wait:0.3;shot:failed;adstate:prize;{VETERAN};fight;fight;{HOME};wait:1.5;adstate:end"),
    "stuck": ("stuck", f"wait:3;shop;press:Ad;wait:1;shot:one_moment;adstate:waiting;wait:6;adstate:end"),
    "after": ("good", f"{VETERAN};fight;{HOME};wait:1.5;adstate:first;fight;adstate:results;{HOME};wait:0.1;shot:break;wait:1.2;shot:test_break;adstate:up;wait:3;press:CloseAd;wait:0.8;adstate:end;"
              f"since:5;fight;{HOME};wait:1.5;adstate:soon"),
    "again": ("good", f"{VETERAN};fight;again;adstate:results;{GARAGE};wait:1.5;adstate:up;wait:3;press:CloseAd;wait:0.8;adstate:end"),
    "double": ("good", f"{VETERAN};fight;fight;shot:double_offer;adstate:start;{AD};shot:double_done;adstate:end;{HOME};wait:1.5;adstate:home"),
    "new": ("good", f"wait:3;since:5;fight;fight;{HOME};wait:1.5;adstate:end"),
    "practice": ("good", f"{VETERAN};fight;fight:practice;shot:practice;adstate:results;{HOME};wait:1.5;adstate:end"),
    "off": (None, f"wait:3;daily;wait:2;shot:off_daily;adstate:daily;shop;wait:1;shot:off_shop;adstate:shop;{VETERAN};fight;fight;shot:off_results;adstate:results;{HOME};wait:1;adstate:end"),
}


def play(name):
    ads, steps = CASES[name]
    log = os.path.join(LOGS, f"ads_{name}.log")
    cmd = [GAME, "-autoplay", "-matches", "0", "-profile", "adscheck_" + name, "-shotdir", SHOTS, "-logFile", log,
           "-screen-width", "1920", "-screen-height", "1080", "-screen-fullscreen", "0", "-do", steps]
    if ads:
        cmd += ["-ads", ads]
    try:
        subprocess.run(cmd, timeout=170)
    except subprocess.TimeoutExpired:
        failures.append(f"{name}: did not finish")
    text = open(log, encoding="utf-8", errors="replace").read()
    for line in text.splitlines():
        if re.match(r"^\w*Exception\b", line) or "[AutoPlay] No button" in line or "is off" in line and "[AutoPlay]" in line or "missing text" in line.lower():
            failures.append(f"{name}: {line}")
        if "[TextAudit]" in line and "in place" not in line:
            failures.append(f"{name}: {line}")
    states = {}
    for label, rest in re.findall(r"\[AutoPlay\] Ads (\w+): (.*)", text):
        s = dict(re.findall(r"(\w+)=(\S+)", rest.split(" button=")[0]))
        s["button"] = rest.split(" button=")[1].strip()
        states[label] = s
    return states


def check(name, what, ok, state=""):
    print(f"  {'ok  ' if ok else 'FAIL'} {name}: {what}" + ("" if ok else f"   {state}"))
    if not ok:
        failures.append(f"{name}: {what}")


def main():
    os.makedirs(SHOTS, exist_ok=True)
    os.makedirs(LOGS, exist_ok=True)
    with ThreadPoolExecutor(8) as pool:
        r = dict(zip(CASES, pool.map(play, CASES)))
    n = lambda s, k: int(s[k])

    def c(name, what, rule):
        try:
            ok = bool(rule(r[name]))
        except KeyError as e:
            ok, what = False, f"{what} (no state {e})"
        check(name, what, ok, r[name])

    c("spin", "the free spin comes first", lambda s: s["start"]["button"] == "Free spin first")
    c("spin", "the ad is up and the game silent", lambda s: s["up"]["busy"] == "True" and s["up"]["muted"] == "True")
    c("spin", "one spin earned, sound back", lambda s: s["one"]["watched"] == "1/0/0/0" and s["one"]["muted"] == "False")
    c("spin", "two a day, then tomorrow", lambda s: s["two"]["watched"] == "2/0/0/0" and s["two"]["button"] == "More tomorrow")
    c("shop", "coins, then scrap, as shown", lambda s: n(s["one"], "coins") - n(s["start"], "coins") == 60 and n(s["two"], "scrap") - n(s["one"], "scrap") == 5)
    c("shop", "used up", lambda s: s["two"]["button"] == "More tomorrow")
    c("repair", "at least 15 minutes off", lambda s: n(s["start"], "repair") - n(s["one"], "repair") >= 900)
    c("early", "closed early pays nothing and counts nothing", lambda s: s["end"]["watched"] == "0/0/0/0" and s["end"]["coins"] == s["start"]["coins"] and s["end"]["busy"] == "False")
    c("late", "back in the game before the late report", lambda s: s["closed"]["busy"] == "False" and s["closed"]["watched"] == "0/0/0/0")
    c("late", "the late prize is paid", lambda s: s["end"]["watched"] == "0/0/0/1" and n(s["end"], "coins") > n(s["start"], "coins"))
    c("none", "the button says so", lambda s: s["start"]["button"] == "No ad right now")
    c("none", "straight home", lambda s: s["end"]["screen"] == "HomeScreen" and s["end"]["breaks"] == "0")
    c("fail", "nothing paid, game free", lambda s: s["prize"]["busy"] == "False" and s["prize"]["watched"] == "0/0/0/0")
    c("fail", "home all the same", lambda s: s["end"]["screen"] == "HomeScreen" and s["end"]["breaks"] == "0" and s["end"]["busy"] == "False")
    c("stuck", "waits, then gives the game back", lambda s: s["waiting"]["busy"] == "True" and s["end"]["busy"] == "False" and s["end"]["watched"] == "0/0/0/0")
    c("after", "none after a visit's first match", lambda s: s["first"]["screen"] == "HomeScreen" and s["first"]["breaks"] == "0" and s["first"]["busy"] == "False")
    c("after", "one between the results and home", lambda s: s["up"]["screen"] == "ResultsScreen" and s["up"]["busy"] == "True" and s["up"]["muted"] == "True" and s["up"]["breaks"] == "1")
    c("after", "then home, sound back", lambda s: s["end"]["screen"] == "HomeScreen" and s["end"]["muted"] == "False" and s["end"]["since"] == "0")
    c("after", "not again within eight minutes", lambda s: s["soon"]["breaks"] == "1" and s["soon"]["screen"] == "HomeScreen" and s["soon"]["busy"] == "False")
    c("again", "Play Again is never held up", lambda s: s["results"]["breaks"] == "0" and s["results"]["screen"] == "ResultsScreen")
    c("again", "the ad waits for the way out, then the garage", lambda s: s["up"]["breaks"] == "1" and s["end"]["screen"] == "GarageScreen")
    c("double", "the match's coins once more", lambda s: s["start"]["button"] == f"Ad: +{n(s['end'], 'coins') - n(s['start'], 'coins')} coins" and s["end"]["button"] == "Coins added")
    c("double", "and no after-match ad on top", lambda s: s["home"]["screen"] == "HomeScreen" and s["home"]["breaks"] == "0")
    c("new", "a new player sees none after matches", lambda s: s["end"]["screen"] == "HomeScreen" and s["end"]["breaks"] == "0" and s["end"]["busy"] == "False")
    c("practice", "practice has none, and nothing to double", lambda s: s["results"]["button"] == "-" and s["end"]["screen"] == "HomeScreen" and s["end"]["breaks"] == "0")
    c("off", "a build without ads shows no buttons and no ads", lambda s: all(v["button"] == "-" and v["breaks"] == "0" and v["busy"] == "False" for v in s.values()) and s["end"]["screen"] == "HomeScreen")

    print(f"{len(failures)} failed")
    for f in failures:
        print("  " + f)
    return 1 if failures else 0


if __name__ == "__main__":
    sys.exit(main())
