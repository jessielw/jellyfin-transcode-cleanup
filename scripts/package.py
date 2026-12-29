"""Builds the plugin zips and the Jellyfin repository manifest into dist/.

Usage: package.py VERSION [PREVIOUS_MANIFEST]   e.g. package.py 0.1.0 previous.json
"""
import datetime
import hashlib
import json
import pathlib
import re
import subprocess
import sys
import zipfile

ROOT = pathlib.Path(__file__).resolve().parent.parent
REPO = "https://github.com/jessielw/jellyfin-transcode-cleanup"
DLL = "Jellyfin.Plugin.TranscodeCleanup.dll"

# Framework, last part of the plugin version, oldest Jellyfin version.
# Jellyfin installs the highest version it supports, so newer Jellyfin lines need a higher last part. That also makes
# the right build show up as an update after a server moves from 10.11 to 12.
BUILDS = [("net10.0", 12, "12.0.0.0"), ("net9.0", 10, "10.11.0.0")]


def main(version, previous=None):
    if not re.fullmatch(r"\d+\.\d+\.\d+", version):
        sys.exit(f"Version must look like 1.2.3, got {version!r}")
    old = json.loads(pathlib.Path(previous).read_text("utf-8"))[0]["versions"] if previous else []
    dist = ROOT / "dist"
    dist.mkdir(exist_ok=True)
    now = datetime.datetime.now(datetime.timezone.utc).strftime("%Y-%m-%dT%H:%M:%SZ")

    new = []
    for framework, line, abi in BUILDS:
        full = f"{version}.{line}"
        if any(v["version"] == full for v in old):
            sys.exit(f"{full} is already in the manifest")
        subprocess.run(
            ["dotnet", "build", ROOT / "src", "-c", "Release", "-f", framework, f"-p:Version={full}"], check=True)
        package = dist / f"transcode-cleanup_{full}.zip"
        with zipfile.ZipFile(package, "w", zipfile.ZIP_DEFLATED) as z:
            z.write(ROOT / "src/bin/Release" / framework / DLL, DLL)
        new.append({
            "version": full,
            "changelog": f"{REPO}/releases/tag/v{version}",
            "targetAbi": abi,
            "sourceUrl": f"{REPO}/releases/download/v{version}/{package.name}",
            "checksum": hashlib.md5(package.read_bytes()).hexdigest(),  # Jellyfin only supports MD5.
            "timestamp": now,
        })

    manifest = [{
        "guid": "c1b7a0c4-3f0e-4d0b-8f43-6a4c1a0d92e7",
        "name": "Transcode Cleanup",
        "description": "Deletes finished transcodes whose player has disappeared. Deleting is off until you turn it on "
                       "in the plugin's settings; until then they are only listed in the Jellyfin log.",
        "overview": "Deletes finished transcodes whose player has disappeared",
        "owner": "jessielw",
        "category": "General",
        "versions": sorted(new + old, key=lambda v: [int(n) for n in v["version"].split(".")], reverse=True),
    }]
    (dist / "manifest.json").write_text(json.dumps(manifest, indent=2) + "\n", "utf-8")


if __name__ == "__main__":
    main(*sys.argv[1:])
