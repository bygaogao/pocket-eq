"""Verify native sources and resources without accessing the user's settings."""
from collections import Counter
from pathlib import Path
import json
import re
import xml.etree.ElementTree as ET


ROOT = Path(__file__).resolve().parents[1]
SRC = ROOT / "src"
DOCS = ROOT / "docs"
TEST = ROOT / "tests"
failures = []
checks = 0


def verify(ok, detail):
    global checks
    checks += 1
    if not ok:
        failures.append(detail)


def read(file):
    return file.read_text(encoding="utf-8-sig")


def version():
    src = read(SRC / "ProductInfo.cs")
    base = re.search(r'const string Version = "(\d+\.\d+\.\d+)";', src).group(1)
    beta = re.search(r'const string Beta = "(\d+)";', src).group(1)
    display = f"{base} Beta {beta}"
    identity = ET.parse(SRC / "app.manifest").find(".//{*}assemblyIdentity")
    verify(identity.attrib["version"] == base + "." + beta, "Version mismatch in app.manifest")
    verify(identity.attrib["name"] == "bygaogao.ToneDeck", "Manifest identity mismatch")
    for name in ("Guide.txt", "Guide.en.txt", "Notices.txt"):
        text = read(SRC / name)
        verify(display in text, f"Outdated {name}")
        verify("https://github.com/bygaogao/pocket-eq" in text, f"Repository link in {name}")
    for name in ("Guide.txt", "Guide.en.txt"):
        content = read(SRC / name)
        for action in ("Ctrl+B", "Ctrl+L", "Ctrl+Enter", "Ctrl+V", "Ctrl+S", "Ctrl+Z", "Ctrl+Y"):
            verify(action in content, f"Missing {action} in {name}")
    return display


def sources():
    build = read(SRC / "Build.ps1")
    included = re.findall(r"'([A-Za-z]+\.cs)'", build)
    actual = sorted(p.name for p in SRC.glob("*.cs"))
    verify(sorted(included) == actual, f"Source file list in Build.ps1: {set(actual) ^ set(included)}")
    for name in ("App.cs", "WindowsDesktop.cs", "DxPort.cs"):
        verify(name not in build.split("$files=@(", 1)[1].split(")", 1)[0], f"System adapter in test list: {name}")
    for source in TEST.glob("*.cs"):
        verify(source.name.endswith("Tests.cs"), f"Not picked up by Build.ps1: {source.name}")
    suites = re.findall(r'case "([a-z]+)":', read(TEST / "Tests.cs"))
    allowed = re.search(r"\[ValidateSet\((.*?)\)\]", build).group(1)
    options = {name.lower() for name in re.findall(r"'([A-Za-z]+)'", allowed)}
    verify(options == set(suites) | {"all"}, "Build and Check.exe suites differ")
    for target in [*SRC.glob("*.xaml"), *SRC.joinpath("Themes").glob("*.xaml"), SRC / "ToneDeck.exe.config"]:
        ET.parse(target)
        verify(target.stat().st_size > 0, f"Empty XML {target.name}")
    for group in ("Icons", "Themes", "Fonts"):
        verify(any(SRC.joinpath(group).iterdir()), f"Empty {group}")
    for name in ("arm.svg", "plinth.svg", "mark.svg"):
        verify(name in build and (DOCS / "assets/images" / name).is_file(), f"Player artwork {name}")
    js = re.findall(r'<script defer src="(\w+)\.js"></script>', read(DOCS / "index.html"))
    segment = read(SRC / "ListeningPage.cs").split("page.Append(body);", 1)[1].split(")", 1)[0]
    embedded = re.findall(r'"(\w+)"', segment)
    verify(embedded == js, f"Embedded JS order differs from the public player: {embedded} vs {js}")
    for name in [s + ".js" for s in js] + ["index.html", "zh.html", "experience.css", "loop.mp3", "dm-sans.woff2"]:
        verify("'" + name + "'" in build and (DOCS / name).is_file(), f"Bundled player file {name}")
    for file in (SRC / "Build.ps1", ROOT / "tools/Restore.ps1", ROOT / "tools/Verify-Package.ps1"):
        verify("52F00A43F9574A411009899A6236F3EFB5B597FBAE0F3163DFEC9CBB0C1F4D38" in read(file),
               f"Pinned dependency in {file.name}")


def localization():
    # Application literals only. Never translate a preset name, path or user value.
    literal = r'"(?:[^"\\]|\\.)*"'
    pairs = re.findall(r'\{\s*(' + literal + r')\s*,\s*(' + literal + r')\s*\}', read(SRC / "English.cs"))
    labels = {}
    for original, translated in pairs:
        key, value = json.loads(original), json.loads(translated)
        verify(key not in labels, f"Duplicate key {key}")
        labels[key] = value
        verify(bool(value.strip()), f"Empty translation for {key}")
        def tokens(text):
            return Counter(re.findall(r"\{(\d+)(?:[^}]*)\}", text))
        verify(tokens(key) == tokens(value), f"Placeholders in {key}")
    verify(len(labels) >= 300, "Expected the whole language table")
    used = set()
    for source in SRC.glob("*.cs"):
        raw = read(source)
        for item in re.findall(r'Lang\.(?:T|F)\(\s*(' + literal + r')', raw):
            key = json.loads(item)
            if re.search(r"[\u4E00-\u9FFF]", key):
                used.add(key)
                verify(key in labels, f"{source.name} missing English text for {key}")
    return len(labels), len(used)


if __name__ == "__main__":
    display = version()
    sources()
    labels, used = localization()
    if failures:
        raise SystemExit("\n".join(failures))
    print(f"PASS {checks} source checks for ToneDeck {display}, {labels} translations, {used} direct CJK keys")
