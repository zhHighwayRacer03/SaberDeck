"""Builds the joke languages (UwU English, Pirate English) from en.json.

Run from the repository root:  python tools/fun_languages.py
Placeholders ({0}), rich-text tags (<b>, <color=...>), product names and ALL-CAPS words stay untouched.
"""
import collections
import json
import re
import zlib
from pathlib import Path

LOC = Path(__file__).resolve().parent.parent / "src" / "SaberDeck" / "Resources" / "Localization"

# Names that must stay exactly as they are (also inside joke languages).
PROTECTED = ["SaberDeck", "Streamer.bot", "Beat Saber", "BeatSaberPlus", "BeatMods", "BSManager", "WebSocket", "obs-websocket",
             "GitHub", "Discord", "Ko-fi", "Twitch", "Linktree", "Canva", "Hybrid MP4", "Hybrid MOV", "MKV", "VLC", "Camera2",
             "Windows", "Steam", "zhHighwayRacer03", "Expert+"]

TOKEN = re.compile(r"(\{\d+\}|<[^>]*>|https?://\S+|" + "|".join(re.escape(p) for p in sorted(PROTECTED, key=len, reverse=True)) +
                   r"|[A-Za-z][A-Za-z']*)")


def is_word(tok):
    return re.fullmatch(r"[A-Za-z][A-Za-z']*", tok) is not None and tok not in PROTECTED


def keep_case(src, out):
    if src.isupper() and len(src) > 1:
        return out.upper()
    if src[:1].isupper():
        return out[:1].upper() + out[1:]
    return out


def transform(text, word_fn):
    parts = TOKEN.split(text)
    return "".join(word_fn(p) if is_word(p) and not (p.isupper() and len(p) > 1) else p for p in parts)


def seed(key):
    return zlib.crc32(key.encode("utf-8"))


# ---------------- UwU ----------------

FACES = [" uwu", " owo", " >w<", " ^w^", " :3"]


def uwu_word(w):
    out = re.sub(r"[rl]", "w", w)
    out = re.sub(r"[RL]", "W", out)
    out = re.sub(r"n([aeiou])", r"ny\1", out)
    out = re.sub(r"N([aeiou])", r"Ny\1", out)
    if w.lower() == "the":
        out = keep_case(w, "da")
    return out


def uwu(key, text):
    out = transform(text, uwu_word)
    stripped = re.sub(r"<[^>]*>|\{\d+\}", "", out)
    if len(stripped) >= 30 and re.search(r"[.!]$", out):
        out = out[:-1] + FACES[seed(key) % len(FACES)]
    if len(stripped) >= 24:
        m = re.match(r"^([A-Z])([a-z])", out)
        if m and seed(key) % 3 == 0:
            out = m.group(1) + "-" + out
    return out


# ---------------- Pirate ----------------

PIRATE = {
    "you": "ye", "your": "yer", "yours": "yers", "you're": "ye be", "my": "me", "is": "be", "are": "be", "am": "be",
    "the": "th'", "hello": "ahoy", "hi": "ahoy", "yes": "aye", "friend": "matey", "friends": "mateys",
    "save": "stow", "saved": "stowed", "saving": "stowin'", "error": "blunder", "errors": "blunders",
    "failed": "sunk", "fails": "sinks", "connected": "moored", "disconnected": "adrift", "connect": "moor",
    "disconnect": "cast off", "connecting": "hoistin' anchor", "nothing": "naught", "there": "thar", "of": "o'",
    "and": "an'", "for": "fer", "with": "wit'", "over": "o'er", "money": "doubloons", "computer": "contraption",
    "stream": "broadcast", "streams": "broadcasts", "streaming": "broadcastin'", "settings": "ship's orders",
    "audio": "shanty", "scene": "deck", "scenes": "decks", "action": "order", "actions": "orders",
    "quick": "swift", "back": "aft", "left": "port", "right": "starboard", "stop": "belay", "stopped": "belayed",
    "wait": "hold fast", "warning": "warnin' shot", "warnings": "warnin' shots", "song": "shanty", "songs": "shanties",
    "game": "voyage", "player": "buccaneer", "language": "tongue", "help": "aid", "where": "whar", "before": "afore",
}


def pirate_word(w):
    low = w.lower()
    if low in PIRATE:
        return keep_case(w, PIRATE[low])
    if len(low) > 5 and low.endswith("ing"):
        return w[:-1] + "'"
    return w


def pirate(key, text):
    out = transform(text, pirate_word)
    stripped = re.sub(r"<[^>]*>|\{\d+\}", "", out)
    if len(stripped) >= 35 and out.endswith("."):
        out = out[:-1] + ", arr!"
    return out


def build(code, name, fn):
    en = json.loads((LOC / "en.json").read_text(encoding="utf-8"), object_pairs_hook=collections.OrderedDict)
    table = collections.OrderedDict()
    table["_language"] = name
    table["_status"] = "joke language, built by tools/fun_languages.py from en.json – only chosen by hand"
    for key, value in en.items():
        if key.startswith("_"):
            continue
        table[key] = fn(key, value)
    (LOC / (code + ".json")).write_text(json.dumps(table, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")


if __name__ == "__main__":
    build("en-uwu", "UwU English", uwu)
    build("en-pirate", "Pirate English", pirate)
    print("written: en-uwu.json, en-pirate.json")
