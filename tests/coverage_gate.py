from pathlib import Path
import xml.etree.ElementTree as xml

report = max(Path("tests").glob("*/TestResults/*/coverage.cobertura.xml"), key=lambda f: f.stat().st_mtime)
packages = xml.parse(report).findall(".//package")
for name in ("NeivoFlow.Domain", "NeivoFlow.Application"):
    rate = next(float(p.attrib["line-rate"]) for p in packages if p.attrib["name"] == name)
    print(name, f"{rate:.2%}")
    if rate < 0.80:
        raise SystemExit("Coverage below 80%")
