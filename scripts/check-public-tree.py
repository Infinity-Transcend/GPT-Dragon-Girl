"""Check the Git index (the bytes to publish), including PNG metadata."""
import re
import struct
import subprocess
import sys
from collections import Counter
from pathlib import Path


ROOT = Path(__file__).resolve().parents[1]
PUBLIC_PATH = re.compile(
    r"(?:README\.md|LICENSE|VERSION|app\.manifest|build\.ps1|\.git(?:ignore|attributes)"
    r"|\.github/workflows/[\w-]+\.ya?ml|scripts/[\w-]+\.(?:py|ps1)"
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
    entries = subprocess.check_output(
        ["git", "ls-files", "--stage", "-z"], cwd=ROOT
    ).split(b"\0")
    counts = Counter()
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
                elif suffix not in (".dll", ".ico", ".ps"):
                    if PRIVATE_TEXT.search(data.decode("utf-8-sig")):
                        raise ValueError("possible personal path, credential or conversation link: " + path)
                counts[suffix] += 1
        finally:
            reader.stdin.close()
    if not counts[".png"] or not counts[".cs"]:
        raise ValueError("missing application source or artwork")
    print(f"Checked {sum(counts.values())} staged files and {counts['.png']} PNG assets.")


if __name__ == "__main__":
    try:
        main()
    except (OSError, ValueError, subprocess.SubprocessError) as error:
        sys.exit(str(error))
