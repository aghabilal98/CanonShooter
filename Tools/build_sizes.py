"""Download size of each portal build against the GDD size budget (M0 gate: an empty build near 8 MB).

Brotli builds (CrazyGames, YouTube) are measured as they are on disk. The Poki build is uploaded uncompressed (Poki
compresses it on their CDN), so "download" for it is only an estimate made here by gzipping each file (level 9): an
upper bound for what players download. Nothing in the build itself is compressed.

Since session 16 the dressed city streams in after the game starts (Addressables, files in StreamingAssets/aa next
to the build), so each build is measured in parts: the first download (everything but StreamingAssets: the page,
the loader, the code and the data file), which the budget is checked against, and what streams afterwards, for a
desktop (the City bundle) and for a phone (the CityLite bundle); the catalog and the shared bundles count for both.

Usage: python Tools/build_sizes.py [Builds]          every build folder under Builds
       python Tools/build_sizes.py Builds/WebGL_Poki  one build, with its streamed files listed
"""
import gzip
import os
import sys

BUDGET_MB = {"Poki": 20.0, "YouTube": 15 * 1.048576, "CrazyGames": 20.0}  # GDD: Poki 20 MB at most (owner ceiling 25); YouTube 15 MiB
COMPRESSED = (".br", ".gz", ".unityweb")
STREAMED = os.path.join("StreamingAssets", "aa")


def mb(n):
    return n / 1_000_000


def packed_size(path):
    name = os.path.basename(path)
    size = os.path.getsize(path)
    if name.endswith(COMPRESSED):
        return size
    with open(path, "rb") as f:
        return len(gzip.compress(f.read(), 9))


def kind(rel):
    """first (the first download), full / lite (one tier's city bundle), shared (streamed by both tiers)."""
    if not rel.startswith(STREAMED + os.sep):
        return "first"
    name = os.path.basename(rel).lower()
    if name.startswith("citylite_"):
        return "lite"
    if name.startswith("city_"):
        return "full"
    return "shared"


def measure(folder):
    """{kind: [raw bytes, download bytes]} and the streamed files."""
    parts = {k: [0, 0] for k in ("first", "full", "lite", "shared")}
    streamed = []
    for root, _, files in os.walk(folder):
        for name in files:
            path = os.path.join(root, name)
            rel = os.path.relpath(path, folder)
            k = kind(rel)
            raw, packed = os.path.getsize(path), packed_size(path)
            parts[k][0] += raw
            parts[k][1] += packed
            if k != "first":
                streamed.append((rel, k, raw, packed))
    return parts, streamed


def budget_for(entry):
    portal = entry.replace("WebGL_", "")
    # A variant of a portal's build (WebGL_Poki_ThirdPerson) has that portal's budget
    return BUDGET_MB.get(portal, BUDGET_MB.get(portal.split("_")[0]))


def main():
    target = sys.argv[1] if len(sys.argv) > 1 else "Builds"
    if os.path.isdir(os.path.join(target, "Build")):
        builds, entries = os.path.dirname(target) or ".", [os.path.basename(os.path.normpath(target))]
    else:
        builds = target
        entries = sorted(e for e in os.listdir(builds) if os.path.isdir(os.path.join(builds, e, "Build")))
    width = max([18] + [len(e) + 2 for e in entries])
    print(f"{'build':<{width}}{'on disk':>10}{'first dl':>10}{'budget':>9}      {'stream: desktop':>16}{'phone':>9}   (download = gzip estimate where not compressed)")
    for entry in entries:
        folder = os.path.join(builds, entry)
        parts, streamed = measure(folder)
        raw = sum(p[0] for p in parts.values())
        first = parts["first"][1]
        budget = budget_for(entry)
        verdict = "" if budget is None else f"{budget:>7.1f}  {'OK  ' if mb(first) <= budget else 'OVER'}"
        if streamed:
            desktop = parts["full"][1] + parts["shared"][1]
            phone = parts["lite"][1] + parts["shared"][1]
            stream = f"{mb(desktop):>14.2f}MB{mb(phone):>7.2f}MB"
        else:
            stream = f"{'(nothing streamed)':>25}"
        print(f"{entry:<{width}}{mb(raw):>8.2f}MB{mb(first):>8.2f}MB  {verdict:<13}{stream}")
        if len(entries) == 1:
            for rel, k, r, p in sorted(streamed):
                print(f"    {rel:<70} {k:<7}{mb(r):>7.2f}MB on disk {mb(p):>7.2f}MB download")


if __name__ == "__main__":
    main()
