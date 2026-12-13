#!/usr/bin/env python3
"""Build GMM's embedded MAME ROM-set name index from the official -listxml archive."""
import gzip
import json
import sys
import zipfile
import xml.etree.ElementTree as ET
from pathlib import Path

archive = Path(sys.argv[1])
output = Path(sys.argv[2])
version = sys.argv[3] if len(sys.argv) > 3 else "unknown"

with zipfile.ZipFile(archive) as zf:
    xml_names = [n for n in zf.namelist() if n.lower().endswith(".xml")]
    if not xml_names:
        raise SystemExit("Official MAME listxml archive contains no XML file.")
    # The official mame0289lx.zip contains the full machine/device list.
    xml_name = max(xml_names, key=lambda n: zf.getinfo(n).file_size)
    with zf.open(xml_name) as source, gzip.open(output, "wt", encoding="utf-8", newline="") as target:
        target.write('{"version":')
        target.write(json.dumps(version))
        target.write(',"machines":[')
        first = True
        count = 0
        for _, element in ET.iterparse(source, events=("end",)):
            if element.tag.rsplit("}", 1)[-1] != "machine":
                continue
            name = element.attrib.get("name", "").strip()
            description = ""
            for child in element:
                if child.tag.rsplit("}", 1)[-1] == "description":
                    description = (child.text or "").strip()
                    break
            if name and description:
                record = {
                    "name": name,
                    "description": description,
                    "cloneof": element.attrib.get("cloneof", ""),
                    "romof": element.attrib.get("romof", ""),
                    "isbios": element.attrib.get("isbios", "no"),
                    "isdevice": element.attrib.get("isdevice", "no"),
                    "runnable": element.attrib.get("runnable", "yes"),
                }
                if not first:
                    target.write(",")
                target.write(json.dumps(record, ensure_ascii=False, separators=(",", ":")))
                first = False
                count += 1
            element.clear()
        target.write("]}")
if count < 40000:
    output.unlink(missing_ok=True)
    raise SystemExit(f"Refusing incomplete MAME index: only {count} machine records.")
print(f"Embedded MAME {version} index: {count} machine/device records -> {output} ({output.stat().st_size} bytes gzip)")
