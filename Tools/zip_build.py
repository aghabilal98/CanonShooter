"""Zip a WebGL build folder for a portal upload: index.html at the root of the zip, forward-slash paths.

Poki takes the uncompressed build (compression Disabled in Player Settings; Poki's CDN compresses it).
Usage: python Tools/zip_build.py [build_dir] [out.zip]
       defaults: Builds/WebGL_Poki -> Builds/CannonCity_Poki_<yyyymmdd-hhmm>.zip
       another Poki folder keeps its suffix in the name, e.g. the third-person camera's build:
       Builds/WebGL_Poki_ThirdPerson -> Builds/CannonCity_Poki_ThirdPerson_<yyyymmdd-hhmm>.zip
"""
import datetime
import os
import sys
import zipfile

COMPRESSED = (".br", ".gz", ".unityweb")


def main():
    build = sys.argv[1] if len(sys.argv) > 1 else "Builds/WebGL_Poki"
    stamp = datetime.datetime.now().strftime("%Y%m%d-%H%M")
    # WebGL_Poki -> CannonCity_Poki_<stamp>; WebGL_Poki_ThirdPerson -> CannonCity_Poki_ThirdPerson_<stamp>
    folder = os.path.basename(os.path.normpath(build))
    name = folder[len("WebGL_"):] if folder.startswith("WebGL_Poki_") else "Poki"
    out = sys.argv[2] if len(sys.argv) > 2 else os.path.join(os.path.dirname(os.path.normpath(build)) or ".", f"CannonCity_{name}_{stamp}.zip")
    if not os.path.isfile(os.path.join(build, "index.html")):
        sys.exit(f"{build} has no index.html")
    packed = [f for _, _, fs in os.walk(build) for f in fs if f.endswith(COMPRESSED)]
    if packed and "Poki" in build:
        sys.exit(f"Poki needs an uncompressed build, but found: {', '.join(packed)}")
    count = 0
    with zipfile.ZipFile(out, "w", zipfile.ZIP_DEFLATED) as z:
        for root, _, files in os.walk(build):
            for name in sorted(files):
                path = os.path.join(root, name)
                z.write(path, os.path.relpath(path, build).replace(os.sep, "/"))
                count += 1
    print(f"{out}: {count} files, {os.path.getsize(out) / 1e6:.1f} MB zipped")


if __name__ == "__main__":
    main()
