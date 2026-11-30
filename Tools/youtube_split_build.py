"""Post-process a YouTube Playables WebGL build (Builds/WebGL_YouTube) for the Yoola Games readiness notes.

- Splits the .data and .wasm files into parts under 512 KiB; the YouTube template (Assets/WebGLTemplates/YouTube)
  fetches the parts listed in window.__buildParts and joins them into blob URLs before starting Unity.
- Removes the bugzilla.mozilla.org link from Unity's loader (a Brotli warning this gzip build never shows).

Usage: python Tools/youtube_split_build.py [build_dir]   (then zip the folder with index.html at the root)
"""
import json
import os
import re
import sys

PART_SIZE = 500 * 1024


def split(build, name):
    path = os.path.join(build, "Build", name)
    with open(path, "rb") as f:
        blob = f.read()
    stem, ext = os.path.splitext(name)  # "WebGL_YouTube.data", ".unityweb"
    parts = []
    for i in range(0, len(blob), PART_SIZE):
        part = f"{stem}.{i // PART_SIZE:03d}{ext}"
        with open(os.path.join(build, "Build", part), "wb") as f:
            f.write(blob[i:i + PART_SIZE])
        parts.append(part)
    os.remove(path)
    return parts, len(blob)


def main():
    build = sys.argv[1] if len(sys.argv) > 1 else "Builds/WebGL_YouTube"
    files = os.listdir(os.path.join(build, "Build"))
    data = next(f for f in files if re.search(r"\.data(\.unityweb|\.gz)?$", f))
    code = next(f for f in files if re.search(r"\.wasm(\.unityweb|\.gz)?$", f))
    loader = next(f for f in files if f.endswith(".loader.js"))

    data_parts, data_size = split(build, data)
    code_parts, code_size = split(build, code)

    loader_path = os.path.join(build, "Build", loader)
    with open(loader_path, encoding="utf-8") as f:
        js = f.read()
    js = re.sub(r'<a href="https://bugzilla\.mozilla\.org/[^"]*">[^<]*</a>', "Firefox bug 1670675", js)
    js = js.replace("https://bugzilla.mozilla.org/show_bug.cgi?id=", "Firefox bug ")
    with open(loader_path, "w", encoding="utf-8", newline="\n") as f:
        f.write(js)

    manifest = {"data": data_parts, "code": code_parts, "totalBytes": data_size + code_size}
    index_path = os.path.join(build, "index.html")
    with open(index_path, encoding="utf-8") as f:
        html = f.read()
    tag = f'<script src="Build/{loader}"></script>'
    assert tag in html, "loader script tag not found in index.html"
    html = html.replace(tag, f"<script>window.__buildParts = {json.dumps(manifest)};</script>\n    {tag}", 1)
    with open(index_path, "w", encoding="utf-8", newline="\n") as f:
        f.write(html)

    print(f"{len(data_parts)} data parts, {len(code_parts)} wasm parts")


if __name__ == "__main__":
    main()
