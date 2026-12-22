"""Offline consistency checks for the public guide. Python 3 standard library only."""
from html.parser import HTMLParser
from pathlib import Path
from urllib.parse import urlsplit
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


def public_files():
    script = (DOCS / "listen.js").read_text(encoding="utf-8")
    needed = set(re.findall(r"get\('([^']+)'\)", script))
    for page in sorted(DOCS.glob("*.html")):
        text = page.read_text(encoding="utf-8")
        tree = Links()
        tree.feed(text)
        check(tree.lang in ("zh-CN", "en"), f"Missing language in {page}")
        for ref in tree.refs:
            check_link(page, ref, tree.ids)
        if "film" in tree.ids:
            check("film.mp4" in tree.refs and "film-portrait.mp4" in tree.refs, "Video sources")
        else:
            check(needed <= tree.ids, f"Missing player IDs {needed - tree.ids}")
            check([i["data-mode"] for i in tree.buttons if "data-mode" in i] == list("0123"), "Modes")
            check("v0.10.0-beta.1-windows.zip" in text, "Download URL")
    for page in [*ROOT.glob("*.md"), *DOCS.glob("*.md"), *ROOT.joinpath("tests").glob("*.md")]:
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
        check(base.with_suffix(".png").read_bytes().startswith(b"\x89PNG"), "Card format")
        text = base.with_suffix(".txt").read_text(encoding="ascii").splitlines()
        check(len(text) == 11, "Expected a gain and ten slots")
        check(float(text[0].split()[1]) == preset["gain"], "Preamp mismatch")
        values = [[float(line.split()[k]) for k in (5, 8, 11)] for line in text[1:] if ": ON " in line]
        check(values == preset["bands"], f"File and browser differ for {preset['name']}")


if __name__ == "__main__":
    public_files()
    profiles()
    print(f"PASS {checks} guide and asset checks")
