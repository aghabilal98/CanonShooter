"""Offline Roslyn compile check of everything under Assets, one assembly at a time, without opening Unity.

Each .asmdef compiles on its own with only the references it declares, in dependency order, so a reference that
breaks the GDD's layering (CannonCity.Sim using presentation or UI, say) fails here as it would in Unity. Folders
with an .asmref join the assembly it names (the portal SDKs join CannonCity.Portal). Scripts outside any asmdef go to
Assembly-CSharp / Assembly-CSharp-Editor, which see every auto-referenced assembly. Package assemblies come from
Library/ScriptAssemblies (they exist once the project has been imported at least once); batch-mode imports write no
.csproj files, so the engine references are computed from the editor install.

Usage: python Tools/compile_check.py          every assembly as the editor sees it (runtime and editor)
       python Tools/compile_check.py webgl    the runtime assemblies as a WebGL player, once per portal define
EXTRA_DEFINES=FOO;BAR adds defines to every pass (an adapter's define, e.g. NET_POKI_P2P, compiles it in).
"""
import glob, json, os, subprocess, sys

P = os.path.abspath(os.path.join(os.path.dirname(__file__), "..")).replace("\\", "/")
U = "C:/Program Files/Unity/Hub/Editor/6000.0.82f1/Editor/Data"
OUT = P + "/Temp/compile_check"

BASE = ("UNITY_6000_0_OR_NEWER;UNITY_2023_1_OR_NEWER;UNITY_2022_3_OR_NEWER;UNITY_2021_3_OR_NEWER;UNITY_2020_3_OR_NEWER;"
        "UNITY_WEBGL;UNITY_WEBGL_API;ENABLE_LEGACY_INPUT_MANAGER;NET_STANDARD_2_1;NET_STANDARD;CSHARP_7_3_OR_NEWER")
EDITOR = "UNITY_EDITOR;UNITY_EDITOR_WIN;UNITY_EDITOR_64"
PORTALS = ["PLATFORM_POKI", "PLATFORM_CRAZYGAMES", "PLATFORM_YOUTUBE", "PLATFORM_WEB"]

# The GDD's layering, checked on the asmdef files themselves: an assembly may reference only these of ours
LAYERS = {
    "CannonCity.Core": set(),
    "CannonCity.Sim": {"CannonCity.Core"},
    "CannonCity.Net": {"CannonCity.Core", "CannonCity.Sim"},
    "CannonCity.Net.Local": {"CannonCity.Core", "CannonCity.Net"},
    "CannonCity.Net.PokiP2P": {"CannonCity.Core", "CannonCity.Net"},
    "CannonCity.Net.Playgama": {"CannonCity.Core", "CannonCity.Net"},
    "CannonCity.Net.Server": {"CannonCity.Core", "CannonCity.Net", "CannonCity.Sim"},
    "CannonCity.Portal": {"CannonCity.Core"},
}


class Asm:
    def __init__(self, name, folder, data):
        self.name = name
        self.folder = folder
        self.refs = data.get("references", [])
        self.editor_only = data.get("includePlatforms", []) == ["Editor"]
        self.constraints = data.get("defineConstraints", [])
        self.sources = []


def load():
    os.chdir(P)
    asms, folders = {}, {}
    guid_names = {}
    for path in glob.glob("Assets/**/*.asmdef", recursive=True):
        path = path.replace("\\", "/")
        data = json.load(open(path, encoding="utf-8-sig"))
        a = Asm(data["name"], os.path.dirname(path), data)
        asms[a.name] = a
        folders[a.folder] = a.name
        meta = path + ".meta"
        if os.path.exists(meta):
            for line in open(meta, encoding="utf-8"):
                if line.startswith("guid:"):
                    guid_names[line.split()[1]] = a.name
    for path in glob.glob("Assets/**/*.asmref", recursive=True):
        path = path.replace("\\", "/")
        ref = json.load(open(path, encoding="utf-8-sig"))["reference"]
        folders[os.path.dirname(path)] = ref[5:] if ref.startswith("GUID:") else ref
    for a in asms.values():
        a.refs = [guid_names.get(r[5:], r) if r.startswith("GUID:") else r for r in a.refs]

    asms["Assembly-CSharp"] = Asm("Assembly-CSharp", "", {})
    asms["Assembly-CSharp-Editor"] = Asm("Assembly-CSharp-Editor", "", {"includePlatforms": ["Editor"]})
    for path in sorted(glob.glob("Assets/**/*.cs", recursive=True)):
        path = path.replace("\\", "/")
        d = os.path.dirname(path)
        owner = None
        while d and d != ".":
            if d in folders:
                owner = folders[d]
                break
            d = os.path.dirname(d)
        if owner is None:
            owner = "Assembly-CSharp-Editor" if "/Editor/" in path else "Assembly-CSharp"
        if owner not in asms:
            print("WARNING: %s belongs to unknown assembly %s" % (path, owner))
            continue
        asms[owner].sources.append(path)
    return asms


def layer_errors(asms):
    errors = []
    for name, allowed in LAYERS.items():
        if name not in asms:
            continue
        ours = {r for r in asms[name].refs if r.startswith("CannonCity.")}
        bad = ours - allowed
        if bad:
            errors.append("%s must not reference %s (GDD layering)" % (name, ", ".join(sorted(bad))))
    return errors


def engine_refs(editor):
    refs = [U + "/NetStandard/ref/2.1.0/netstandard.dll"]
    refs += glob.glob(U + "/NetStandard/compat/2.1.0/shims/netfx/*.dll") + glob.glob(U + "/NetStandard/Extensions/2.0.0/*.dll")
    for dll in glob.glob(U + "/Managed/UnityEngine/*.dll"):
        if os.path.basename(dll).startswith("UnityEditor") and not editor:
            continue
        refs.append(dll)
    if editor:
        refs.append(U + "/PlaybackEngines/WebGLSupport/UnityEditor.WebGL.Extensions.dll")
    return [r.replace("\\", "/") for r in refs]


def package_dlls(editor, own):
    out = {}
    for dll in glob.glob(P + "/Library/ScriptAssemblies/*.dll"):
        name = os.path.splitext(os.path.basename(dll))[0]
        if name.startswith("Assembly-CSharp") or name in own:
            continue
        if not editor and any(k in name for k in ("Editor", "CodeGen", "TestRunner", "PerformanceTesting", "PPv2URPConverters")):
            continue
        out[name] = dll.replace("\\", "/")
    return out


def order(asms, names):
    done, seq = set(), []

    def visit(n, stack=()):
        if n in done or n not in names:
            return
        if n in stack:
            raise SystemExit("reference cycle: " + " -> ".join(stack + (n,)))
        for r in asms[n].refs:
            visit(r, stack + (n,))
        done.add(n)
        seq.append(n)

    for n in sorted(names):
        visit(n)
    return seq


def compile_one(label, defines, refs, sources, out_dll):
    rsp = out_dll[:-4] + ".rsp"
    with open(rsp, "w", encoding="utf-8") as f:
        for line in ["-nologo", "-target:library", "-langversion:9.0", "-nostdlib+", "-noconfig",
                     "-nowarn:CS0618,CS0649,CS0414,CS0169,CS1701,CS1702", "-define:" + defines, '-out:"%s"' % out_dll]:
            f.write(line + "\n")
        for r in refs:
            f.write('-r:"%s"\n' % r)
        for s in sources:
            f.write('"%s"\n' % s)
    p = subprocess.run([U + "/NetCoreRuntime/dotnet.exe", U + "/DotNetSdkRoslyn/csc.dll", "@" + rsp],
                       capture_output=True, text=True, encoding="utf-8", errors="replace")
    lines = [l for l in (p.stdout + p.stderr).splitlines() if l.strip() and "warning CS" not in l]
    status = "ok" if p.returncode == 0 else "FAILED"
    print("  %-26s %3d files  %s" % (label, len(sources), status))
    for l in lines[:60]:
        print("    " + l)
    return p.returncode == 0


def run_pass(asms, title, defines, editor):
    print("== %s ==" % title)
    defs = set(defines.split(";"))
    names = set()
    for n, a in asms.items():
        if a.editor_only and not editor:
            continue
        if any(c not in defs for c in a.constraints if not c.startswith("!")) or \
           any(c[1:] in defs for c in a.constraints if c.startswith("!")):
            continue
        if a.sources:
            names.add(n)
    own = {n for n in asms}
    packages = package_dlls(editor, own)
    built = {}
    ok = True
    tag = title.replace(" ", "_").replace(",", "")
    os.makedirs(OUT, exist_ok=True)
    # Our asmdefs first (dependency order), then the predefined assemblies, which see all of them
    seq = [n for n in order(asms, names) if not n.startswith("Assembly-CSharp")]
    for n in seq + [x for x in ("Assembly-CSharp", "Assembly-CSharp-Editor") if x in names]:
        a = asms[n]
        refs = engine_refs(editor or a.editor_only)
        if n.startswith("Assembly-CSharp"):
            refs += list(packages.values()) + list(built.values())
            if n == "Assembly-CSharp-Editor" and "Assembly-CSharp" in built:
                pass
        else:
            missing = []
            for r in a.refs:
                if r in built:
                    refs.append(built[r])
                elif r in packages:
                    refs.append(packages[r])
                elif r in asms and r not in names:
                    missing.append(r + " (not compiled in this pass)")
                else:
                    missing.append(r)
            if missing:
                print("  %-26s missing references: %s" % (n, ", ".join(missing)))
                ok = False
                continue
        out_dll = "%s/%s.%s.dll" % (OUT, n, tag)
        if compile_one(n, defines, refs, a.sources, out_dll):
            built[n] = out_dll
        else:
            ok = False
    return ok


def main():
    mode = sys.argv[1] if len(sys.argv) > 1 else ""
    if not os.path.isdir(P + "/Library/ScriptAssemblies"):
        print("Library/ScriptAssemblies is missing: import the project in Unity once")
        return 1
    asms = load()
    errors = layer_errors(asms)
    for e in errors:
        print("LAYERING: " + e)
    extra = os.environ.get("EXTRA_DEFINES", "")
    base = BASE + (";" + extra if extra else "")
    ok = not errors
    if mode == "webgl":
        for portal in PORTALS:
            ok &= run_pass(asms, "WebGL player, " + portal, base + ";" + portal, editor=False)
    else:
        ok &= run_pass(asms, "Editor", base + ";" + EDITOR + ";PLATFORM_POKI", editor=True)
    print("compile check:", "PASSED" if ok else "FAILED")
    return 0 if ok else 1


if __name__ == "__main__":
    sys.exit(main())
