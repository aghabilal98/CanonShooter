"""Download size of each portal build against the GDD size budget (M0 gate: an empty build near 8 MB).

Brotli builds (CrazyGames, YouTube) are measured as they are on disk. The Poki build is uploaded uncompressed (Poki
compresses it on their CDN), so "download" for it is only an estimate made here by gzipping each file (level 9): an
upper bound for what players download. Nothing in the build itself is compressed.

Usage: python Tools/build_sizes.py [Builds]
"""
import gzip
import os
import sys

BUDGET_MB = {"Poki": 20.0, "YouTube": 15 * 1.048576, "CrazyGames": 20.0}  # GDD: Poki 20 MB at most (owner ceiling 25); YouTube 15 MiB
COMPRESSED = (".br", ".gz", ".unityweb")


def mb(n):
    return n / 1_000_000


def measure(folder):
    raw = packed = 0
    for root, _, files in os.walk(folder):
        for name in files:
            path = os.path.join(root, name)
            size = os.path.getsize(path)
            raw += size
            if name.endswith(COMPRESSED):
                packed += size
            else:
                with open(path, "rb") as f:
                    packed += len(gzip.compress(f.read(), 9))
    return raw, packed


def main():
    builds = sys.argv[1] if len(sys.argv) > 1 else "Builds"
    entries = sorted(e for e in os.listdir(builds) if os.path.isdir(os.path.join(builds, e)))
    width = max([18] + [len(e) + 2 for e in entries])
    print(f"{'build':<{width}}{'on disk':>10}{'download':>10}{'budget':>9}   (Poki download = gzip estimate)")
    for entry in entries:
        folder = os.path.join(builds, entry)
        if not os.path.isdir(folder):
            continue
        raw, packed = measure(folder)
        portal = entry.replace("WebGL_", "")
        # A variant of a portal's build (WebGL_Poki_ThirdPerson) has that portal's budget
        budget = BUDGET_MB.get(portal, BUDGET_MB.get(portal.split("_")[0]))
        verdict = "" if budget is None else f"{budget:>7.1f}  {'OK' if mb(packed) <= budget else 'OVER'}"
        print(f"{entry:<{width}}{mb(raw):>8.2f}MB{mb(packed):>8.2f}MB  {verdict}")


if __name__ == "__main__":
    main()
