"""Common connector boundary: verify provider IDs/parents and downloaded raw bytes.

Credentials and signed download URLs stay in the connector. This helper reads only
local connector-materialized files and never accesses a database or sends HTTP.
"""
import hashlib
import json
from pathlib import Path
import sys
import zipfile

plan_path, receipt_path, report_path = map(Path, sys.argv[1:4])
if report_path.exists():
    raise SystemExit('VERIFICATION_REPORT_EXISTS')
plan = json.loads(plan_path.read_text(encoding='utf-8-sig'))
receipts = json.loads(receipt_path.read_text(encoding='utf-8-sig'))
def require(value, reason):
    if not value:
        raise SystemExit(reason)
require(plan['Format'] == 'BC2025-Drive-Plan-1', 'DELIVERY_PLAN_FORMAT')
require(len(receipts) == len(plan['Files']), 'RECEIPT_COUNT_MISMATCH')
verified = []
for item in plan['Files']:
    candidates = [r for r in receipts if r['FileName'] == item['FileName']]
    require(len(candidates) == 1, 'RECEIPT_MISSING_OR_DUPLICATE')
    receipt = candidates[0]
    require(receipt['ParentId'] == plan['FolderId'], 'UPLOAD_PARENT_MISMATCH')
    require(receipt['id'] == receipt['FetchedId'], 'FETCHED_ID_MISMATCH')
    require(plan['FolderId'] in receipt['FetchedParentIds'], 'FETCHED_PARENT_MISMATCH')
    require(receipt['id'] and receipt['url'].startswith('https://drive.google.com/')
            and '/d/' + receipt['id'] + '/' in receipt['url'], 'FILE_ID_URL_MISMATCH')
    local = Path(item['LocalPath']).read_bytes()
    remote = Path(receipt['ReadbackPath']).read_bytes()
    expected = item['SHA256']
    require(hashlib.sha256(local).hexdigest() == expected, 'LOCAL_SHA256_MISMATCH')
    require(hashlib.sha256(remote).hexdigest() == expected, 'CLOUD_SHA256_MISMATCH')
    zip_result = None
    if item['FileName'].endswith('.zip'):
        with zipfile.ZipFile(receipt['ReadbackPath']) as archive:
            require(archive.testzip() is None, 'ZIP_CRC_MISMATCH')
            manifest = json.loads(archive.read('PayloadManifest.json'))
            for entry in manifest['Files']:
                require(hashlib.sha256(archive.read(entry['Path'])).hexdigest() == entry['SHA256'], 'ZIP_PAYLOAD_SHA256_MISMATCH')
            zip_result = {'CRC': 'PASS', 'PayloadSHA256': 'PASS', 'Entries': len(archive.infolist())}
    verified.append({'FileName': item['FileName'], 'id': receipt['id'], 'url': receipt['url'],
                     'ParentId': receipt['ParentId'], 'SHA256': expected,
                     'RawReadback': 'PASS', 'ZIP': zip_result})
report = {'Status': 'PASS', 'Batch': plan['Batch'], 'FolderId': plan['FolderId'],
          'Files': verified, 'SelfHash': 'Externally read back; excluded to avoid recursive hashing.'}
report_path.write_text(json.dumps(report, ensure_ascii=False, indent=2), encoding='utf-8')
print(json.dumps({'Status': 'PASS', 'Files': len(verified), 'ZIP_CRC': 'PASS'}))
