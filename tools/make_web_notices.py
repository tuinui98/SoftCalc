"""make_web_notices.py - Write web/app/public/THIRD-PARTY-NOTICES.txt for the web app and the APK.

Owner 2026-11-29: the desktop carries THIRD-PARTY-NOTICES.txt
(make_notices.py); the web app and the Android app had none. They
carry Svelte, Pyodide with Python's library and mpmath, the Capacitor
runtime and plugins, and in the APK AndroidX and Apache Cordova; the
icons and the card data are the desktop's. Owner 2026-12-21: the QR
view's zxing-wasm and Phosphor icons, and the APK's own camera (CameraX,
zxing-cpp, Kotlin and the libraries they bring). The texts are read from
the installed packages and the Gradle cache; rerun after upgrading any of
them (the APK build and app/prepare.mjs do not run it); the APK's list
comes from `gradlew :app:dependencies --configuration releaseRuntimeClasspath`:

    engine/.venv/Scripts/python tools/make_web_notices.py
"""

import json
import pathlib
import sys
import zipfile

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parent))
from make_notices import CARDS, DISTRICTS, section    # noqa: E402

ROOT = pathlib.Path(__file__).resolve().parent.parent
MODULES = ROOT / "web" / "node_modules"
OUT = ROOT / "web" / "app" / "public" / "THIRD-PARTY-NOTICES.txt"
APACHE = MODULES / "aria-query" / "LICENSE"    # a copy of the Apache License 2.0 text, as installed


def package(name):
    """(version, licence text) of an installed npm package."""
    folder = MODULES / name
    version = json.loads((folder / "package.json").read_text(encoding="utf-8"))["version"]
    found = sorted(path for path in folder.iterdir() if path.name.upper().startswith("LICEN"))
    if not found:
        sys.exit(f"no licence file in {folder}")
    return version, found[0].read_text(encoding="utf-8")


def npm(name, url, kind="MIT"):
    version, text = package(name)
    return section(f"{name} {version} ({url}), {kind}", text)


def mpmath_licence():
    """mpmath's licence from the wheel Pyodide ships (the one the web engine runs)."""
    wheel = next((MODULES / "pyodide").glob("mpmath-*.whl"))
    with zipfile.ZipFile(wheel) as archive:
        name = next(item for item in archive.namelist() if item.endswith("LICENSE") and ".dist-info/" in item)
        return wheel.name.split("-")[1], archive.read(name).decode("utf-8")


def checker_qual():
    """(version, licence text) of the Checker Framework's annotations, from the Gradle cache's jar."""
    version = "3.43.0"
    root = pathlib.Path.home() / ".gradle" / "caches" / "modules-2" / "files-2.1" / "org.checkerframework" / "checker-qual" / version
    jar = next(root.rglob(f"checker-qual-{version}.jar"), None)
    if jar is None:
        sys.exit(f"checker-qual {version} not in the Gradle cache: build the APK first")
    with zipfile.ZipFile(jar) as archive:
        return version, archive.read("META-INF/LICENSE.txt").decode("utf-8")


def android_versions():
    """The AndroidX and Cordova versions the APK is built with (web/android/variables.gradle)."""
    versions = {}
    for line in (ROOT / "web" / "android" / "variables.gradle").read_text(encoding="utf-8").splitlines():
        if "=" in line:
            key, value = (part.strip() for part in line.split("=", 1))
            versions[key] = value.strip("'\"")
    return versions


def main():
    pyodide = json.loads((MODULES / "pyodide" / "package.json").read_text(encoding="utf-8"))["version"]
    mpmath_version, mpmath_text = mpmath_licence()
    v = android_versions()
    android = (
        "The Android app (APK) also carries these libraries, each under the Apache\n"
        "License 2.0, whose text follows:\n\n"
        f"- AndroidX AppCompat {v['androidxAppCompatVersion']}, Core {v['androidxCoreVersion']}, "
        f"Activity {v['androidxActivityVersion']},\n"
        f"  Fragment {v['androidxFragmentVersion']}, CoordinatorLayout {v['androidxCoordinatorLayoutVersion']}, "
        f"WebKit {v['androidxWebkitVersion']},\n"
        f"  Core SplashScreen {v['coreSplashScreenVersion']} (https://developer.android.com/jetpack/androidx)\n"
        f"  and the AndroidX libraries they use\n"
        f"- Apache Cordova Android framework {v['cordovaAndroidVersion']} (https://cordova.apache.org/)\n"
        "- AndroidX CameraX 1.7.0 (camera-core, camera-camera2, camera-camera2-pipe,\n"
        "  camera-lifecycle, camera-view, camera-video and the libraries they use)\n"
        "- zxing-cpp for Android 3.2.2 (https://github.com/zxing-cpp/zxing-cpp)\n"
        "- Kotlin standard library 2.4.20, kotlinx.coroutines 1.9.0,\n"
        "  kotlinx.serialization 1.7.3, atomicfu 0.28.0 (https://kotlinlang.org/)\n"
        "- Guava 33.3.1-android with failureaccess 1.0.2 (https://github.com/google/guava)\n"
        "- Dagger 2.59 (https://dagger.dev/), javax.inject 1, Jakarta Inject 2.0.1\n"
        "- Annotations: JetBrains annotations 23.0.0, JSpecify 1.0.0, Error Prone\n"
        "  annotations 2.28.0, J2ObjC annotations 3.0.0, AutoValue annotations 1.6.3,\n"
        "  JSR 305 3.0.2\n\n"
        + APACHE.read_text(encoding="utf-8"))
    checker_version, checker_text = checker_qual()
    pyodide_text = (
        f"Pyodide {pyodide} (https://pyodide.org/) is under the Mozilla Public\n"
        "License 2.0 (https://www.mozilla.org/MPL/2.0/). SoftCalc uses it unchanged;\n"
        f"its source is at https://github.com/pyodide/pyodide (tag {pyodide}).\n"
        "Pyodide is built with Emscripten (https://emscripten.org/, MIT and the\n"
        "University of Illinois/NCSA licence) and carries the libraries listed in\n"
        "its own source (LICENSE and the licences of its packages there).")
    base_python = pathlib.Path(sys.base_prefix)
    parts = [
        "SoftCalc's web app and Android app include software and data from the\n"
        "projects below. Their notices and licences follow.\n\n",
        section("Icons: IconMCP (https://iconmcp.com/), MIT",
                (ROOT / "ui" / "SoftCalc" / "Icons" / "LICENSE.txt").read_text(encoding="utf-8")),
        section("District names: Office of the Royal Society, DGA Open Government License", DISTRICTS),
        section("Playing card pictures: heratexx, \"Classic 4 color poker deck (SVG)\", CC0 1.0", CARDS),
        section("Flags: flag-icons (https://github.com/lipis/flag-icons), MIT",
                (ROOT / "data" / "cards" / "flags" / "LICENSE.txt").read_text(encoding="utf-8")),
        section("QR decoration icons: Phosphor Icons (https://phosphoricons.com/), MIT",
                (ROOT / "web" / "app" / "src" / "lib" / "qr" / "icons" / "LICENSE.txt").read_text(encoding="utf-8")),
        npm("svelte", "https://svelte.dev/"),
        npm("zxing-wasm", "https://github.com/Sec-ant/zxing-wasm"),
        section("zxing-cpp (https://github.com/zxing-cpp/zxing-cpp), Apache License 2.0",
                "zxing-wasm is built from zxing-cpp, and the Android app carries zxing-cpp\n"
                "for Android; both under the Apache License 2.0, whose text is in the\n"
                "AndroidX and Apache Cordova section below."),
        section(f"Pyodide {pyodide}, Mozilla Public License 2.0", pyodide_text),
        section(f"Python's library, as Pyodide ships it (https://www.python.org/), PSF License",
                (base_python / "LICENSE.txt").read_text(encoding="utf-8")),
        section(f"mpmath {mpmath_version} (https://mpmath.org/), BSD 3-Clause", mpmath_text),
        npm("@capacitor/core", "https://capacitorjs.com/"),
        npm("@capacitor/android", "https://capacitorjs.com/"),
        npm("@capacitor/app", "https://capacitorjs.com/"),
        npm("@capacitor/local-notifications", "https://capacitorjs.com/"),
        section("AndroidX and Apache Cordova (the Android app), Apache License 2.0", android),
        section(f"Checker Framework qualifiers {checker_version} (the Android app, https://checkerframework.org/), MIT",
                checker_text),
    ]
    OUT.write_text("".join(parts), encoding="utf-8", newline="\n")
    print(f"wrote {OUT} ({OUT.stat().st_size // 1024} KB)")


if __name__ == "__main__":
    main()
