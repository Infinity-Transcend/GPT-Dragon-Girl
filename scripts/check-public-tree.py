"""Check the Git index (the bytes to publish), including PNG metadata."""
import argparse
import hashlib
import re
import struct
import subprocess
import sys
from collections import Counter
from pathlib import Path
from zipfile import BadZipFile, ZipFile


ROOT = Path(__file__).resolve().parents[1]
PUBLIC_PATH = re.compile(
    r"(?:README\.md|LICENSE|VERSION|app\.manifest|build\.ps1|\.git(?:ignore|attributes)"
    r"|\.github/workflows/[\w-]+\.ya?ml|scripts/[\w-]+\.(?:py|ps1)"
    r"|stickers/(?:catalog\.txt|\d{2}-\w+/\d{3}-[\w！？]+\.png)|assets/piano-upright\.bank"
    r"|(?:src|tests)/[\w-]+\.(?:cs|xaml)|assets/[\w-]+\.(?:png|ico|ps|hlsl)"
    r"|vendor/WebView2/(?:LICENSE\.txt|NOTICE\.txt|Microsoft\.Web\.WebView2\.(?:Core|Wpf)\.dll"
    r"|runtimes/win-(?:x86|x64|arm64)/native/WebView2Loader\.dll))"
)
PRIVATE_TEXT = re.compile(
    r"(?i)(?:[a-z]:[\\/]+(?:users|documents and settings)[\\/]+[^\\/\s]+[\\/]"
    r"|\b(?:gh[pousr]_[A-Za-z0-9]{30,}|github_pat_[A-Za-z0-9_]{40,}"
    r"|sk-(?:proj-)?[A-Za-z0-9_-]{32,})\b"
    r"|-----BEGIN (?:RSA |EC |OPENSSH )?PRIVATE KEY-----"
    r"|(?:chatgpt\.com/(?:c|share)/|codex://threads/)[0-9a-f]{8}-[0-9a-f-]{27,})"
)
PNG_CHUNKS = {b'IHDR', b'PLTE', b'IDAT', b'IEND', b'tRNS', b'sRGB', b'gAMA', b'pHYs', b'cHRM'}
PIANO_SHA256 = "ce74d1ceaba7dcde43a77ea6f19bfedb2491760e1484d0f931726142e0cd4a78"
STICKER = re.compile(r"(\d{2}-\w+)/(\d{3})-[\w！？]+\.png")


def check_catalog(names, rows):
    if len(rows) != 500 or rows != sorted(names):
        raise ValueError("sticker index and staged images disagree")
    matches = [STICKER.fullmatch(row) for row in rows]
    if (not all(matches) or {int(m[2]) for m in matches} != set(range(1, 501))
            or len({m[1] for m in matches}) != 21):
        raise ValueError("unexpected sticker identifiers or categories")


def package_digest(name, data):
    # Git may check out text using a different line ending on Windows.
    if name in {"LICENSE", "README.md", "stickers/catalog.txt"}:
        data = data.replace(b"\r\n", b"\n")
    return hashlib.sha256(data).hexdigest()


def verify_package(version, staged, stickers):
    if not re.fullmatch(r"(?:0|[1-9]\d*)(?:\.(?:0|[1-9]\d*)){2}", version):
        raise ValueError("expected a stable release version")
    name = f"GPT-Dragon-Girl-v{version}-windows.zip"
    archive = ROOT / "dist" / name
    expected = {path: path for path in ["LICENSE", "README.md", "stickers/catalog.txt", *stickers]}
    for dll in ("Microsoft.Web.WebView2.Core.dll", "Microsoft.Web.WebView2.Wpf.dll"):
        expected[dll] = "vendor/WebView2/" + dll
    for cpu in ("win-x86", "win-x64", "win-arm64"):
        path = f"runtimes/{cpu}/native/WebView2Loader.dll"
        expected[path] = "vendor/WebView2/" + path
    for path in ("vendor/WebView2/LICENSE.txt", "vendor/WebView2/NOTICE.txt"):
        expected[path] = path
    exe = "GPT-Dragon-Girl.exe"
    hashes = {path: staged[src] for path, src in expected.items()}
    hashes[exe] = hashlib.sha256((ROOT / "build" / exe).read_bytes()).hexdigest()
    with archive.open("rb") as file:
        checksum = hashlib.sha256()
        for chunk in iter(lambda: file.read(1024 * 1024), b""):
            checksum.update(chunk)
    if Path(str(archive) + ".sha256").read_text("ascii").split() != [checksum.hexdigest(), name]:
        raise ValueError("release checksum mismatch")
    with ZipFile(archive) as zipped:
        if sorted(zipped.namelist()) != sorted(hashes):
            raise ValueError("unexpected, duplicated or missing release file")
        for path, digest in hashes.items():
            if package_digest(path, zipped.read(path)) != digest:
                raise ValueError("release differs from staged source or built executable: " + path)
    print(f"Verified {len(hashes)} release entries against the build and index, SHA-256 {checksum.hexdigest()}.")


def check_png(data):
    if not data.startswith(b'\x89PNG\r\n\x1a\n'):
        raise ValueError("invalid PNG signature")
    offset = 8
    while offset + 12 <= len(data):
        length, kind = struct.unpack_from(">I4s", data, offset)
        offset += length + 12
        if kind not in PNG_CHUNKS or offset > len(data):
            raise ValueError("unexpected PNG metadata or invalid chunk")
        if kind == b'IEND' and length == 0 and offset == len(data):
            return
    raise ValueError("missing final PNG chunk or trailing data")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--package", action="store_true", help="also check the Windows ZIP after building")
    args = parser.parse_args()
    entries = subprocess.check_output(
        ["git", "ls-files", "--stage", "-z"], cwd=ROOT
    ).split(b"\0")
    counts = Counter()
    catalog, stickers, digests, version = [], set(), {}, ""
    with subprocess.Popen(["git", "cat-file", "--batch"], cwd=ROOT,
                          stdin=subprocess.PIPE, stdout=subprocess.PIPE) as reader:
        try:
            for entry in filter(None, entries):
                info, raw_path = entry.split(b"\t", 1)
                mode, oid, stage = info.split()
                path = raw_path.decode("utf-8")
                if mode not in (b"100644", b"100755") or stage != b"0" or not PUBLIC_PATH.fullmatch(path):
                    raise ValueError("unexpected file or unresolved index entry: " + path)
                reader.stdin.write(oid + b"\n")
                reader.stdin.flush()
                _, kind, length = reader.stdout.readline().split()
                if kind != b"blob":
                    raise ValueError("unexpected git object")
                data = reader.stdout.read(int(length))
                if reader.stdout.read(1) != b"\n":
                    raise ValueError("truncated git object")
                suffix = Path(path).suffix
                if suffix == ".png":
                    check_png(data)
                    if path.startswith("stickers/"):
                        if data[12:16] != b"IHDR" or struct.unpack_from(">II", data, 16) != (512, 512):
                            raise ValueError("unexpected sticker image dimensions: " + path)
                        stickers.add(path)
                elif path == "assets/piano-upright.bank":
                    if hashlib.sha256(data).hexdigest() != PIANO_SHA256:
                        raise ValueError("unrecognized piano bank; verify its public recording source")
                elif suffix not in (".dll", ".ico", ".ps"):
                    content = data.decode("utf-8-sig")
                    if PRIVATE_TEXT.search(content):
                        raise ValueError("possible personal path, credential or conversation link: " + path)
                    if path == "stickers/catalog.txt":
                        catalog = content.splitlines()
                    if path == "VERSION":
                        version = content.strip()
                if args.package:
                    digests[path] = package_digest(path, data)
                counts[suffix] += 1
        finally:
            reader.stdin.close()
    if not counts[".png"] or not counts[".cs"]:
        raise ValueError("missing application source or artwork")
    check_catalog({path[len("stickers/"):] for path in stickers}, catalog)
    print(f"Checked {sum(counts.values())} staged files and {counts['.png']} PNG assets.")
    if args.package:
        verify_package(version, digests, stickers)


if __name__ == "__main__":
    try:
        main()
    except (OSError, ValueError, BadZipFile, subprocess.SubprocessError) as error:
        sys.exit(str(error))
