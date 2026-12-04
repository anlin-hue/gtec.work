import csv
import difflib
import hashlib
import json
from pathlib import Path
import sys
import zipfile

execution = Path(sys.argv[1]).resolve(strict=True)
repo = Path(sys.argv[2]).resolve(strict=True)
run = execution / sys.argv[3]
baseline = json.loads((execution / 'ProtectedBefore.json').read_text(encoding='utf-8'))
sha = lambda p: hashlib.sha256(p.read_bytes()).hexdigest()
batch = execution.parent.parent
assert (repo / 'VERSION').read_text() == baseline['Version'].replace('\r\n', '\n')
assert (repo / 'REVISION').read_text() == baseline['Revision'].replace('\r\n', '\n')
for row in baseline['Histories']:
    assert sha(repo / row['file']) == row['sha256'], row['file']
for row in baseline['Sql']:
    assert sha(batch / row['file']) == row['sha256']
    assert sha(execution / 'Inputs' / 'SQL' / row['file']) == row['sha256']
    if not row['file'].startswith('0002_01'):
        assert sha(run / 'CompleteChain' / 'Execution' / 'RelatedData' / 'SQL' / row['file']) == row['sha256']

before_source = execution / 'SourceBefore'
after_source = execution / 'SourceAfter'
diff = []
changed = []
for file in sorted(after_source.iterdir()):
    if not file.is_file() or file.suffix not in ('.cs', '.csproj', '.md', '.py'):
        continue
    if file.name in ('Standalone.csproj', 'SkuNameFormatter.cs', 'SkuCodeRules.cs'):
        continue
    old = before_source / file.name
    old_text = old.read_text(encoding='utf-8-sig') if old.exists() else ''
    new_text = file.read_text(encoding='utf-8-sig')
    if old_text != new_text:
        changed.append(file.name)
        diff.extend(difflib.unified_diff(old_text.splitlines(True), new_text.splitlines(True),
            fromfile='before/' + file.name if old.exists() else '/dev/null', tofile='after/' + file.name))
(execution / 'ChangedFiles.diff').write_text(''.join(diff), encoding='utf-8')
assert all(name not in changed for name in ('Runner.cs', 'Contract.cs', 'Fixture.cs', 'BcPrepRunner.csproj'))
assert sha(after_source / 'SkuNameFormatter.cs') == sha(repo / 'GTec.Domain/Products/SkuNameFormatter.cs')
assert sha(after_source / 'SkuCodeRules.cs') == sha(repo / 'GTec.Domain/Inventory/SkuCodeRules.cs')

complete = run / 'CompleteChain' / 'Execution'
validation = json.loads((complete / 'Validation.json').read_text(encoding='utf-8'))
assert validation['Result']['Outcome'] == 'COMMITTED'
assert validation['ActualTestCommit'] == 'NOT TESTED'
readback = json.loads((complete / 'After/IndependentReadback.json').read_text(encoding='utf-8'))
assert len(readback['ResultSets']) == 8
assert readback['Connection']['TransactionCount'] == 0
assert readback['Connection']['ConnectionId'] != validation['CommitEvidence']['WriteIdentity']['ConnectionId']
with (complete / 'Changes.csv').open(encoding='utf-8', newline='') as stream:
    rows = list(csv.DictReader(stream))
assert len(rows) == 29 and all(r['Operation'] == 'INSERT' for r in rows)
inserted = json.loads((complete / 'After/InsertedRows.json').read_text(encoding='utf-8'))
assert len(inserted) == len(rows)
for row, actual in zip(rows, inserted):
    assert row['Object'] == actual['Object']
    assert json.loads(row['AfterJson']) == actual['After']
    assert json.loads(row['BeforeJson']) is None
    assert json.loads(row['KeyJson']) == json.loads(actual['Key'])
    assert row['Environment'] == 'ISOLATED_BUSINESS'
by_table = {}
for row in inserted:
    by_table.setdefault(row['Object'], []).append(row['After'])
product = by_table['prd.Product'][0]
sku = by_table['prd.ProductSku'][0]
vendor = by_table['org.Vendor'][0]
assert product['Id'] == sku['ProductId']
assert by_table['prd.ProductSkuVendor'][0]['VendorId'] == vendor['Id']
assert by_table['prd.ProductSkuVendor'][0]['ProductSkuId'] == sku['Id']
assert len(by_table['prd.ProductAttributeValue']) == 5
assert all(v['ProductSkuId'] == sku['Id'] and v['ProductId'] == product['Id'] for v in by_table['prd.ProductAttributeValue'])
assert len(by_table['log.AuditLog']) == 8
assert len(by_table['prd.ProductInternalProfile']) == len(by_table['prd.ProductCommerceProfile']) == 1
assert by_table['prd.ProductSpec_PlasticPipe'][0]['OuterDiameter'] is None
for artifact in run.rglob('Result.zip'):
    with zipfile.ZipFile(artifact) as archive:
        assert archive.testzip() is None
        payload = json.loads(archive.read('PayloadManifest.json'))
        for entry in payload['Files']:
            assert hashlib.sha256(archive.read(entry['Path'])).hexdigest() == entry['SHA256']
checks = json.loads((run / 'RunnerChecks.json').read_text(encoding='utf-8'))
assert all(row['Status'] == 'PASS' for row in checks)
assert json.loads((execution / 'CloudProof/Verification.json').read_text(encoding='utf-8'))['Status'] == 'PASS'
result = {'Status': 'PASS', 'AuthoritativeRun': run.name, 'RunnerChecks': len(checks),
    'SQLOriginalIntegrity': 'PASS', 'HistoricalFilesUnchanged': len(baseline['Histories']),
    'VersionRevision': '665 R18', 'ChangedRunnerFiles': changed, 'DiffReview': 'PASS',
    'CSVRowImagesMatchIndependentAfter': 29, 'ReadbackResultSets': 8,
    'ActualTestCommit': 'NOT TESTED', 'ProductionConnections': 0,
    'IsolatedActualIds': {'ProductId': product['Id'], 'ProductCode': product['ProductCode'],
        'SkuId': sku['Id'], 'SkuCode': sku['SkuCode'], 'VendorId': vendor['Id']},
    'TableInserts': {table: len(values) for table, values in by_table.items()}}
(execution / 'StaticAcceptance.json').write_text(json.dumps(result, ensure_ascii=False, indent=2), encoding='utf-8')
print(json.dumps(result, ensure_ascii=False))
