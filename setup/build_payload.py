#!/usr/bin/env python3
# StarfieldNR-Reaper-Setup source assembler.
# Usage: python build_payload.py [path-to-renodx-dlss5.addon64]
# Replaces @@PAYLOAD@@ in StarfieldNR-Reaper-Setup.template.cs with the
# gzip+base64 payload of the pinned add-on (60000-char chunks joined with
# ",\n") and writes the compilable StarfieldNR-Reaper-Setup.full.cs.
# Then compile with setup\build.cmd.
import base64, gzip, os, sys

here = os.path.dirname(os.path.abspath(__file__))
addon = sys.argv[1] if len(sys.argv) > 1 else os.path.join(here, "..", "renodx-dlss5.addon64")

data = open(addon, "rb").read()
gz = gzip.compress(data, 9)
b64 = base64.b64encode(gz).decode()
CHUNK = 60000
chunks = [b64[i:i + CHUNK] for i in range(0, len(b64), CHUNK)]
payload = ",\n".join('"%s"' % c for c in chunks)

tpl = open(os.path.join(here, "StarfieldNR-Reaper-Setup.template.cs"), "r", encoding="ascii").read()
assert "@@PAYLOAD@@" in tpl, "template placeholder missing"
out = tpl.replace("@@PAYLOAD@@", payload)
path = os.path.join(here, "StarfieldNR-Reaper-Setup.full.cs")
open(path, "w", encoding="ascii").write(out)
print("addon=%d bytes, gz=%d bytes, b64=%d chars, chunks=%d" % (len(data), len(gz), len(b64), len(chunks)))
print("wrote:", path, len(out), "chars")
