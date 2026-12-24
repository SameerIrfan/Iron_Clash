"""Plays every case of Facebook login in the real game (Windows build), against a stand-in for Unity's account service.

    python Tools/login_check.py

The stand-in runs in this script, on this computer only, and answers like Unity's public web addresses do (Player
Authentication and Cloud Save), strict about headers, tokens and write locks. Facebook itself is not asked: the game logs in
as a made-up person. Pictures: Tools/shots/login. Logs: Tools/logs/login_*.log. Exit code 1 when something fails.
"""
import json
import os
import re
import subprocess
import sys
import threading
from concurrent.futures import ThreadPoolExecutor
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
GAME = os.path.join(ROOT, "IronClash", "Builds", "Windows", "IronClash.exe")
SHOTS = os.path.join(ROOT, "Tools", "shots", "login")
LOGS = os.path.join(ROOT, "Tools", "logs")
KEY = "progress_dev"  # what a development build saves under

lock = threading.RLock()
players, tokens, sessions, saved = {}, {}, {}, {}  # facebook id: player; id token: player; session: player; player: {key: item}
complaints, failures = [], []
count = 0


def fresh(prefix):
    global count
    count += 1
    return f"{prefix}{count:06d}"


class Service(BaseHTTPRequestHandler):
    def log_message(self, *args):
        pass

    def reply(self, code, body=None):
        data = json.dumps(body if body is not None else {"status": code, "title": "TEST", "detail": "", "details": []}).encode()
        self.send_response(code)
        self.send_header("Content-Type", "application/json")
        self.send_header("Content-Length", str(len(data)))
        self.end_headers()
        self.wfile.write(data)

    def login(self, player):
        token, session = fresh("id"), fresh("session")
        tokens[token], sessions[session] = player, player
        self.reply(200, {"userId": player, "idToken": token, "sessionToken": session, "expiresIn": 3599, "user": {"id": player, "disabled": False, "externalIds": []}})

    def handle_any(self):
        with lock:
            size = int(self.headers.get("Content-Length") or 0)
            raw = self.rfile.read(size)
            body = json.loads(raw) if raw else None
            path, _, query = self.path.partition("?")
            if self.headers.get("ProjectId") != "test-project":
                complaints.append(f"no ProjectId on {path}")
                return self.reply(400)
            if path == "/v1/authentication/external-token/facebook.com" and self.command == "POST":
                token = body.get("token", "")
                if not token.startswith("test:"):
                    return self.reply(401)
                if token not in players:
                    players[token] = fresh("player")
                return self.login(players[token])
            if path == "/v1/authentication/session-token" and self.command == "POST":
                player = sessions.get(body.get("sessionToken"))
                return self.login(player) if player else self.reply(401)
            player = tokens.get((self.headers.get("Authorization") or "").removeprefix("Bearer "))
            if not player:
                return self.reply(401)
            if path == f"/v1/users/{player}" and self.command == "DELETE":
                for k in [k for k, v in players.items() if v == player]:
                    del players[k]
                return self.reply(200, {})
            if path != f"/v1/data/projects/test-project/players/{player}/items":
                complaints.append(f"unknown call {self.command} {path}")
                return self.reply(404)
            mine = saved.setdefault(player, {})
            if self.command == "GET":
                keys = re.findall(r"keys=([A-Za-z0-9_-]{1,50})", query)
                return self.reply(200, {"results": [mine[k] for k in keys if k in mine], "links": {"next": None}})
            if self.command == "DELETE":
                mine.clear()
                return self.reply(200, {})
            write_lock = body.get("writeLock")
            if not re.fullmatch(r"[A-Za-z0-9_-]{1,50}", body.get("key", "")) or (write_lock is not None and not re.fullmatch(r"[A-Fa-f0-9]{32}", write_lock)):
                complaints.append("a key or lock Unity would refuse")
                return self.reply(400)
            if body["key"] in mine and write_lock and mine[body["key"]]["writeLock"] != write_lock:
                return self.reply(409)
            return self.reply(200, {"writeLock": put(player, body["key"], body["value"])})

    do_GET = do_POST = do_DELETE = handle_any


def put(player, key, value):
    new = f"{int(fresh('')):032x}"
    saved.setdefault(player, {})[key] = {"key": key, "value": value, "writeLock": new, "modified": {"date": "2026-01-01T00:00:00Z"}}
    return new


def cloud(who):
    """The save in this person's account, or None."""
    with lock:
        item = saved.get(players.get("test:" + who), {}).get(KEY)
        return json.loads(item["value"]["Save"]) if item else None


def change(who, edit, **envelope):
    """Another phone saves."""
    with lock:
        player = players["test:" + who]
        value = dict(saved[player][KEY]["value"], **envelope)
        save = json.loads(value["Save"])
        edit(save)
        value["Save"] = json.dumps(save)
        put(player, KEY, value)


def check(label, ok, detail=""):
    print(("ok    " if ok else "FAIL  ") + label + ("" if ok else f"  ({detail})"), flush=True)
    if not ok:
        failures.append(label)


def play(phone, who, steps, *flags, host=None):
    """One start of the game on one phone (a profile). Returns the states it logged."""
    log = os.path.join(LOGS, f"login_{phone}.log")
    args = [GAME, "-autoplay", "-do", steps, "-profile", "-login-" + phone, "-accounts", host or HOST, "-facebook", who + ":Sam Rivers", *flags,
            "-shotdir", SHOTS, "-logFile", log, "-screen-fullscreen", "0", "-screen-width", "1920", "-screen-height", "1080"]
    game = subprocess.Popen(args, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
    try:
        game.wait(75)
    except subprocess.TimeoutExpired:
        game.kill()
        check(f"{phone}: the game finished", False, "still running after 75 s")
    text = open(log, encoding="utf-8", errors="replace").read()
    bad = re.findall(r"^(?:\w*Exception\b|\[AutoPlay\] (?:No button|Button)|\[L\] Missing|\[TextAudit\](?!.* in place)).*$", text, re.M)
    check(f"{phone}: no errors", not bad, "; ".join(bad[:3]))
    return {m[1]: dict(p.split("=", 1) for p in m[2].split()) for m in re.finditer(r"\[AutoPlay\] State (\w+): (.*)", text)}


def is_(state, **want):
    return state is not None and all(state.get(k) == str(v) for k, v in want.items())


def one_player_three_phones():
    s = play("a", "sam", "wait:4;name:Sam;match:12;account;wait:1;shot:a1_settings_guest;press:Act2;wait:2;shot:a2_logged_in;state:in;match:1;wait:6;"
             "state:later;shot:a3_saved;profile;wait:1;shot:a4_profile")
    check("a guest logs in and keeps the progress", is_(s.get("in"), loggedIn=True, name="Sam", matches=12), s)
    check("a match played afterwards is saved by itself", (cloud("sam") or {}).get("Matches") == 13, cloud("sam") and cloud("sam")["Matches"])

    s = play("b", "sam", "wait:4;shot:b1_welcome;state:first;press:Facebook;wait:2.5;shot:b2_loaded;state:in", "-tutorial")
    check("a new phone offers the login first", is_(s.get("first"), screen="WelcomeScreen", loggedIn=False), s)
    check("logging in there brings the progress back", is_(s.get("in"), screen="HomeScreen", name="Sam", matches=13), s)

    s = play("c", "sam", "wait:4;name:Guest;match:3;account;press:Act2;wait:2;shot:c1_choice;state:asked;press:KeepPhone;wait:0.5;shot:c2_confirm;press:Cancel;"
             "press:NotNow;wait:1;state:cancelled;press:Act2;wait:2;press:KeepAccount;wait:0.5;press:Yes;wait:2;shot:c3_kept;state:kept")
    check("two different players' progress is asked about", is_(s.get("asked"), screen="AccountChoiceScreen", matches=3), s)
    check("cancelling leaves the guest as they were", is_(s.get("cancelled"), loggedIn=False, name="Guest", matches=3), s)
    check("keeping the account's takes it over", is_(s.get("kept"), loggedIn=True, name="Sam", matches=13), s)

    change("sam", lambda d: d.update(Matches=40, QuickMatches=40, Wins=20))
    s = play("a", "sam", "wait:5;state:start;shot:a5_other_phone;account;press:Act2;wait:0.5;shot:a6_logout_confirm;press:Yes;wait:4;state:out;shot:a7_logged_out",
             "-keepprofile", "-tutorial")
    check("progress from the other phone is there at the start", is_(s.get("start"), screen="HomeScreen", matches=40), s)
    check("logging out leaves a new player", is_(s.get("out"), screen="WelcomeScreen", loggedIn=False, matches=0), s)
    check("and the progress stays in the account", (cloud("sam") or {}).get("Matches") == 40, "")


def new_player():
    s = play("d", "nina", "wait:4;press:Facebook;wait:3;state:in", "-tutorial")
    check("a new player who logs in goes on to the First Fight", is_(s.get("in"), tutorial=True, loggedIn=True), s)
    check("with an account of their own", cloud("nina") is not None)
    s = play("e", "nobody", "wait:4;press:Guest;wait:2;state:in", "-tutorial")
    check("a guest goes on to the First Fight too", is_(s.get("in"), tutorial=True, loggedIn=False), s)


def phone_kept():
    s = play("f", "omar", "wait:4;name:Omar;match:5;account;press:Act2;wait:2;state:in")
    s = play("g", "omar", "wait:4;name:Other;match:9;account;press:Act2;wait:2;press:KeepPhone;wait:0.5;press:Yes;wait:2;state:kept")
    check("keeping the phone's replaces the account's", is_(s.get("kept"), loggedIn=True, name="Other", matches=9) and cloud("omar")["Matches"] == 9, s)
    change("omar", lambda d: None, Format=2)
    s = play("g", "omar", "wait:6;match:1;wait:5;state:old;account;wait:1;shot:g1_newer", "-keepprofile")
    check("an older game leaves a newer one's save alone", is_(s.get("old"), matches=10) and cloud("omar")["Matches"] == 9, s)


def trouble():
    s = play("h", "lena", "wait:4;name:Lena;match:7;account;press:Act2;wait:3;shot:h1_offline;state:off", host="http://127.0.0.1:9")
    check("without a connection a guest stays a guest", is_(s.get("off"), loggedIn=False, name="Lena", matches=7), s)
    play("h", "lena", "wait:4;account;press:Act2;wait:2", "-keepprofile", "-name", "Lena")
    with lock:
        for k in [k for k, v in sessions.items() if v == players.get("test:lena")]:
            del sessions[k]
    s = play("h", "lena", "wait:5;match:2;state:ended;account;wait:1;shot:h2_ended;press:Act3;wait:0.5;shot:h3_lose;press:Cancel;press:Act2;wait:2;state:again;"
             "press:Act4;wait:0.5;shot:h4_delete;press:Yes;wait:4;state:deleted", "-keepprofile", "-name", "Lena")
    check("an ended login keeps the progress on the phone", is_(s.get("ended"), ended=True, matches=9), s)
    check("logging in again saves it", is_(s.get("again"), loggedIn=True, ended=False, matches=9), s)
    check("deleting removes the phone's progress", is_(s.get("deleted"), screen="WelcomeScreen", loggedIn=False, matches=0), s)
    with lock:
        check("and the account with everything in it", "test:lena" not in players and all(not v for k, v in saved.items() if k not in players.values()), "")


if __name__ == "__main__":
    os.makedirs(SHOTS, exist_ok=True)
    os.makedirs(LOGS, exist_ok=True)
    server = ThreadingHTTPServer(("127.0.0.1", 0), Service)
    HOST = f"http://127.0.0.1:{server.server_port}"
    threading.Thread(target=server.serve_forever, daemon=True).start()
    with ThreadPoolExecutor(4) as pool:
        for job in [pool.submit(f) for f in (one_player_three_phones, new_player, phone_kept, trouble)]:
            job.result()
    check("the game only made calls Unity would accept", not complaints, "; ".join(complaints[:3]))
    print(f"{len(failures)} failed")
    sys.exit(1 if failures else 0)
