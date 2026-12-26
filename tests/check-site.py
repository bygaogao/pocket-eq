"""Offline consistency checks for the public guide. Python 3 standard library only."""
from html.parser import HTMLParser
from pathlib import Path
from urllib.parse import urlsplit
from struct import unpack
import json
import re

ROOT = Path(__file__).resolve().parents[1]
DOCS = ROOT / "docs"
checks = 0


def check(test, message):
    global checks
    if not test:
        raise ValueError(message)
    checks += 1


class Links(HTMLParser):
    def __init__(self):
        super().__init__()
        self.refs = []
        self.ids = set()
        self.buttons = []
        self.lang = None
        self.scripts = []
        self.controls = []
        self.aria = set()
        self.media = []
        self.meta = {}

    def handle_starttag(self, tag, attrs):
        fields = dict(attrs)
        if "id" in fields:
            check(fields["id"] not in self.ids, f"Duplicate id {fields['id']}")
            self.ids.add(fields["id"])
        for attr in ("href", "src", "srcset", "poster", "data-shot"):
            if fields.get(attr):
                self.refs.append(fields[attr])
        if tag == "html":
            self.lang = fields.get("lang")
        if tag == "meta":
            self.meta[fields.get("property", fields.get("name", ""))] = fields.get("content")
        if tag == "script":
            self.scripts.append(fields.get("src"))
        if tag in ("button", "input", "select", "audio", "video", "dialog"):
            self.controls.append((tag, fields.get("type"), fields.get("id")))
        if tag in ("script", "img", "audio", "video", "source", "track"):
            self.media.append(fields.get("src", ""))
        if tag == "link" and fields.get("rel") in ("stylesheet", "preload", "icon"):
            self.media.append(fields.get("href", ""))
        for attr in ("aria-controls", "aria-describedby", "aria-labelledby", "for"):
            self.aria.update(fields.get(attr, "").split())
        if tag == "img":
            check("alt" in fields, f"Missing image alternative for {fields.get('src')}")
        if tag == "button":
            self.buttons.append(fields)


def check_link(page, ref, ids):
    link = urlsplit(ref)
    if link.scheme:
        check(link.scheme == "https", f"Insecure link in {page.name}")
        return
    if not link.path and link.fragment:
        check(link.fragment in ids, f"Missing anchor {ref} in {page.name}")
    if link.path:
        target = (page.parent / link.path).resolve()
        check(ROOT in target.parents or target == ROOT, f"Path outside repo {ref}")
        check(target.exists(), f"Missing {ref} in {page.name}")


def png_size(path):
    with path.open("rb") as stream:
        header = stream.read(24)
    check(header.startswith(b"\x89PNG\r\n\x1a\n"), f"PNG file {path.name}")
    return unpack(">II", header[16:24])


def public_files():
    script = (DOCS / "listen.js").read_text(encoding="utf-8")
    needed = set(re.findall(r"get\('([^']+)'\)", script))
    for module in ("compare.js", "fine.js"):
        needed.update(re.findall(r"find\('([^']+)'\)", (DOCS / module).read_text(encoding="utf-8")))
    required_scripts = ["tunings.js", "waveform.js", "peq.js", "bank.js", "chart.js", "segment.js",
                        "compare.js", "fine.js", "listen.js"]
    homes = []
    for page in sorted(DOCS.glob("*.html")):
        text = page.read_text(encoding="utf-8")
        tree = Links()
        tree.feed(text)
        check(tree.lang in ("zh-CN", "en"), f"Missing language in {page}")
        check(tree.aria <= tree.ids, f"Broken control relationships {tree.aria - tree.ids} in {page}")
        check(all(not urlsplit(ref).scheme and not urlsplit(ref).netloc for ref in tree.media),
              f"Unexpected network resource in {page.name}")
        check("{{" not in text and "[[" not in text, f"Unresolved placeholder in {page.name}")
        check(tree.meta.get("referrer") == "no-referrer", "Outbound links suppress referrers")
        check(tree.meta.get("og:title") and tree.meta.get("description"), "Page title and description")
        cover = DOCS / tree.meta["og:image"].rsplit("/", 1)[1]
        check(cover.is_file(), f"Missing sharing artwork {cover}")
        for ref in tree.refs:
            check_link(page, ref, tree.ids)
        if "film" in tree.ids:
            check("film.mp4" in tree.refs and "film-portrait.mp4" in tree.refs, "Video sources")
            check(tree.scripts == ["film.js"] and cover.name == "film.png", "Original film assets")
            check("film-zh.vtt" in tree.refs and "film-en.vtt" in tree.refs, "Caption tracks")
        else:
            homes.append(tree)
            check(png_size(cover) == (1200, 630), "Open Graph cover size")
            check(cover.name == ("share-en.png" if tree.lang == "en" else "share-zh.png"), "Cover language")
            check(bool(tree.meta.get("og:image:alt")), "Cover text alternative")
            check("ToneDeck" in text and "ToneDeck.exe" in text, "Current product and executable")
            check("v0.10.0-beta.1-windows.zip" not in text, "Do not install the previous app as ToneDeck")
            check("https://github.com/bygaogao/pocket-eq/releases" in tree.refs, "Find the release list")
            check(needed <= tree.ids, f"Missing player IDs {needed - tree.ids}")
            check([i["data-mode"] for i in tree.buttons if "data-mode" in i] == list("0123"), "Modes")
            required = {"play", "deck", "local", "preset-file", "restore-preset", "previous", "volume",
                        "audio", "seek", "chart", "load-status", "install", "share", "faq"}
            check(required <= tree.ids, f"Missing player controls {required - tree.ids}")
            check("autoplay" not in text.lower(), "Sound starts on request")
            check(all(button.get("type") == "button" for button in tree.buttons), "Explicit button behavior")
            check(tree.scripts == required_scripts, "All player components in load order")
            check(not any(ref.startswith("//") for ref in tree.refs), "No protocol-relative resources")
    check(len(homes) == 2 and homes[0].controls == homes[1].controls, "Matching controls in both languages")
    check(homes[0].ids == homes[1].ids, "Matching anchors in both languages")
    for lang in ("en", "zh"):
        for view in ("main", "active", "night", "radio", "tray", "mini", "editor", "library", "set", "share", "shortcuts"):
            screenshot = DOCS / "assets/images" / f"{view}-{lang}.png"
            w, h = png_size(screenshot)
            check(w > 300 and h >= 100, f"Native capture size {screenshot}")
    style = DOCS / "experience.css"
    for asset in re.findall(r'url\(["\']?([^"\'()]+)', style.read_text(encoding="utf-8")):
        check((DOCS / asset).is_file(), f"CSS file {asset}")
    for page in [*ROOT.glob("*.md"), *DOCS.glob("*.md"), *ROOT.joinpath("src").glob("*.md"),
                 *ROOT.joinpath("tests").glob("*.md")]:
        text = page.read_text(encoding="utf-8")
        tree = Links()
        tree.feed(text)
        for ref in tree.refs + re.findall(r"\]\(([^)]+)\)", text):
            check_link(page, ref, tree.ids)


def profiles():
    source = (DOCS / "tunings.js").read_text(encoding="utf-8")
    data = json.loads(source.split("const tunings = ", 1)[1].split(";", 1)[0])
    check(len(data) == 4 and not data[-1]["bands"], "Missing reference")
    for preset in data[:3]:
        base = DOCS / "examples" / preset["name"]
        for suffix in (".png", "-zh.png"):
            check(png_size(Path(str(base) + suffix)) == (1200, 760), "Full-size QR card")
        text = base.with_suffix(".txt").read_text(encoding="ascii").splitlines()
        check(len(text) == 11, "Expected a gain and ten slots")
        check(float(text[0].split()[1]) == preset["gain"], "Preamp mismatch")
        values = [[float(line.split()[k]) for k in (5, 8, 11)] + [line.split()[3]]
                  for line in text[1:] if ": ON " in line]
        expected = [band if len(band) == 4 else band + ["PK"] for band in preset["bands"]]
        check(values == expected, f"File and browser differ for {preset['name']}")


if __name__ == "__main__":
    public_files()
    profiles()
    print(f"PASS {checks} guide and asset checks")
