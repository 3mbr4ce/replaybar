"""Appends a gzip'd ffmpeg.exe to ReplayBar.exe so the exe is fully self-contained.

Layout at the end of the exe: [gzip data][int64 little-endian length][b"RBFFMPG1"]
Usage: python append_ffmpeg.py ReplayBar.exe ffmpeg.exe
"""
import gzip
import shutil
import struct
import sys
import tempfile
import os

exe, ffmpeg = sys.argv[1], sys.argv[2]
with tempfile.NamedTemporaryFile(delete=False) as tmp:
    tmp_path = tmp.name
with open(ffmpeg, "rb") as src, gzip.open(tmp_path, "wb", compresslevel=9) as gz:
    shutil.copyfileobj(src, gz, 1 << 20)
length = os.path.getsize(tmp_path)
with open(exe, "ab") as out, open(tmp_path, "rb") as payload:
    shutil.copyfileobj(payload, out, 1 << 20)
    out.write(struct.pack("<q", length))
    out.write(b"RBFFMPG1")
os.remove(tmp_path)
print(f"appended {length / 1e6:.1f} MB ffmpeg payload; exe is now {os.path.getsize(exe) / 1e6:.1f} MB")
