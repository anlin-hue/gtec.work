"""Immutable pre-approval package; no SQL execution or network access."""
import hashlib
import json
from pathlib import Path
import sys
import zipfile

root = Path(sys.argv[1]).resolve(strict=True)
archive = root / 'Result.zip'
manifest = root / 'PayloadManifest.json'
if archive.exists() or manifest.exists():
    raise SystemExit('PACKAGE_ALREADY_EXISTS')
files = sorted(p for p in root.rglob('*') if p.is_file())
rows = [{'Path': p.relative_to(root).as_posix(), 'Bytes': p.stat().st_size,
         'SHA256': hashlib.sha256(p.read_bytes()).hexdigest()} for p in files]
manifest.write_text(json.dumps({'Batch': '0002', 'Execution': 'TEST/E002',
    'Status': 'PRE-APPROVAL / NO BUSINESS WRITE', 'ActualTestBusinessWrites': 0,
    'AuthoritativeAT': 'BusinessAT-10', 'Files': rows,
    'SelfHash': 'Excluded to avoid self-reference; entire manifest is covered by ZIP CRC/SHA256.'},
    ensure_ascii=False, indent=2), encoding='utf-8')
with zipfile.ZipFile(archive, 'x', zipfile.ZIP_DEFLATED, compresslevel=9) as z:
    for p in files + [manifest]:
        z.write(p, p.relative_to(root).as_posix())
with zipfile.ZipFile(archive) as z:
    if z.testzip() is not None:
        raise SystemExit('ZIP_CRC_FAILED')
    for r in rows:
        if hashlib.sha256(z.read(r['Path'])).hexdigest() != r['SHA256']:
            raise SystemExit('ZIP_ENTRY_SHA256_FAILED')
    crc = [{'Path': i.filename, 'CRC32': f'{i.CRC:08x}', 'Bytes': i.file_size} for i in z.infolist()]
report = {'Status': 'PASS', 'ZIP_CRC': 'PASS', 'EntrySHA256': 'PASS',
          'SHA256': hashlib.sha256(archive.read_bytes()).hexdigest(),
          'Bytes': archive.stat().st_size, 'Entries': crc}
(root / 'PackagingVerification.json').write_text(json.dumps(report, ensure_ascii=False, indent=2), encoding='utf-8')
print(json.dumps({'Status': report['Status'], 'SHA256': report['SHA256'],
                  'Bytes': report['Bytes'], 'Entries': len(crc)}))
