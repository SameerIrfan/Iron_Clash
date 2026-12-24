"""
The text of Settings > About > Credits and licences: ArtSource/legal/AudioCredits.md, the font, the engine and the notices the
shipped Unity packages ask to pass on, written to Resources/Legal/Credits.txt.

  python ArtSource/tools/make_credits.py

Run it again after new audio (build_audio.py) or a change of Unity packages. "# " starts a heading, a blank line a paragraph.
"""
import glob
import os
import re

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT = os.path.join(ROOT, "IronClash", "Assets", "_Game", "Resources", "Legal", "Credits.txt")
CACHE = os.path.join(ROOT, "IronClash", "Library", "PackageCache")
# Packages that end up in the game and come with notices
NOTICES = [("com.unity.render-pipelines.core", "Unity render pipeline core"), ("com.unity.render-pipelines.universal", "Unity Universal Render Pipeline"),
           ("com.unity.burst", "Unity Burst")]


def read(path):
    return open(path, encoding="utf-8-sig").read().replace("\r\n", "\n").strip()


def title(slug):
    words = [w for w in re.sub(r"-\d+$", "", slug).replace("_", " ").replace("-", " ").split()]
    return " ".join(words).capitalize()


def audio():
    music, pixabay, mixkit = [], [], []
    for line in read(os.path.join(ROOT, "ArtSource", "legal", "AudioCredits.md")).split("\n"):
        m = re.match(r"\| \S+ \| (.+?) \| (.+?) \|$", line)
        if not m or m.group(1) == "Source page" or set(m.group(1)) == {"-"}:
            continue
        source, used = m.groups()
        p = re.match(r"Pixabay, author ([^,]+), (.+)", source)
        if p:
            (music if used == "music" else pixabay).append(f"{title(p.group(2))}, by {p.group(1)}")
        else:
            mixkit.append(re.match(r'Mixkit #\d+ "(.+)"', source).group(1))
    assert music and pixabay and mixkit
    return music, pixabay, mixkit


def notice(package):
    found = [f for f in glob.glob(os.path.join(CACHE, package + "@*", "*")) if os.path.basename(f).lower() == "third party notices.md"]
    assert len(found) == 1, (package, found)
    return read(found[0])


def main():
    music, pixabay, mixkit = audio()
    parts = ["# Music",
             "Edited for this game from tracks on Pixabay (Pixabay Content License):", "\n".join(music),
             "# Sound effects",
             "Mixed for this game from recordings on Pixabay (Pixabay Content License):", "\n".join(pixabay),
             "And from Mixkit (Mixkit Sound Effects Free License):", "\n".join(mixkit),
             "# Visual effects",
             "Scorch marks\nParticle Pack by Kenney (www.kenney.nl)\nReleased under CC0 1.0",
             "# Font",
             read(os.path.join(ROOT, "IronClash", "Assets", "_Game", "Resources", "Fonts", "Roboto-LICENSE.txt")).split("\nUsed for")[0],
             "Bangers (Bangers-Regular.ttf)\nCopyright 2010 The Bangers Project Authors (https://github.com/googlefonts/bangers)\n"
             "Licensed under the SIL Open Font License, Version 1.1: https://openfontlicense.org",
             "# Engine",
             "Made with Unity. Unity is a trademark of Unity Technologies."]
    for package, name in NOTICES:
        parts += ["# " + name, notice(package)]
    parts += ["# Apache License 2.0", "\n".join(l.strip() for l in read(os.path.join(ROOT, "ArtSource", "legal", "Apache-2.0.txt")).split("\n"))]
    text = re.sub(r"\n\s*\n\s*", "\n\n", "\n\n".join(parts)) + "\n"
    os.makedirs(os.path.dirname(OUT), exist_ok=True)
    with open(OUT, "w", encoding="utf-8", newline="\n") as f:
        f.write(text)
    print(f"{OUT}: {len(text)} characters, {text.count(chr(10) * 2) + 1} paragraphs; {len(music)} tracks, {len(pixabay)} Pixabay and {len(mixkit)} Mixkit recordings")


if __name__ == "__main__":
    main()
