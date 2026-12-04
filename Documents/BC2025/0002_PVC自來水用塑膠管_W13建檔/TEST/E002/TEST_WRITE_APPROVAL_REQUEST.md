# TEST_WRITE_APPROVAL_REQUEST

Status: AWAITING_TEST_WRITE_APPROVAL

VERSION 665 / REVISION R18. Batch 0002. Execution TEST/E002. SPEC-v0.7.0-0002-02. PRE-APPROVAL / NO BUSINESS WRITE.

Target: WMULTRA16 / TestProcurixDb / tcp:WMULTRA16,1433. Windows integrated authentication, encryption required; explicit local controlled TEST certificate exception retained. Approved execution identity SHA256: c0fa4d678e5f7342f4badf573e04205b7860ca2cad12cd09205ba7c710bda0c9. BusinessScope.json SHA256: 10484a0807e44bb7b21e7f1c972f1eb7e0ec879f591d6dedead36e59e1c44e7e.

Product: PVC 自來水用塑膠管 / PIPE / MATERIAL / M / 南亞. Source W13, PDF p6 / printed p4. ProductCode and SkuCode generated using original numbering contracts inside transaction. Explicit SKU name: PVC 自來水用塑膠管 / 3/8吋 / 厚2.5 mm / 長4m / CNS4053-1. Original formatter validation passed; auto Build is not used because it omits unrecognized new attributes.

Vendor: 百晨企業有限公司; ShortName 百晨; VendorCode SQL NULL; TaxIdNumber 22198499; NAKOSIN ENTERPRISE CO., LTD.; https://www.nakosin.com.tw. SKU association only. Government registration evidence: https://serv.gcis.nat.gov.tw/pub/cmpy/reportAction.do?fileName=11310DOC.pdf&method=report&reportClass=cmpy&subPath=11310 (entry1799).

New attributes: NOMINAL_DIAMETER_IN (公稱管徑 / Number / INCH), APPROX_INNER_DIAMETER_MM (近似內徑 / Number / MM), APPROX_WALL_THICKNESS_MM (近似壁厚 / Number / MM), ENGINEERING_STANDARD (工程標準 / Text / NULL). LENGTH_M reused. PIPE maps all five in order 10/20/30/40/50, IsSkuAttribute=true, IsRequired=false. W13 values 0.375/13/2.5/4/CNS 4053-1. OuterDiameter remains NULL.

Expected changes (exact snapshot in ExpectedChanges.json, no price or conversion writes):

| Object | INSERT | UPDATE | DELETE |
|---|---:|---:|---:|
| org.Vendor | 1 | 0 | 0 |
| prd.ProductAttribute | 4 | 0 | 0 |
| prd.CategoryAttribute | 5 | 0 | 0 |
| prd.Product | 1 | 0 | 0 |
| prd.ProductInternalProfile | 1 | 0 | 0 |
| prd.ProductCommerceProfile | 1 | 0 | 0 |
| prd.ProductSku | 1 | 0 | 0 |
| prd.ProductAttributeValue | 5 | 0 | 0 |
| prd.ProductSpec_PlasticPipe | 1 | 0 | 0 |
| prd.ProductSkuVendor | 1 | 0 | 0 |
| log.AuditLog | 8 | 0 | 0 |
| TOTAL | 29 | 0 | 0 |

Frozen SQL bytes:

| SQL | SHA256 |
|---|---|
| 0002_02_必要基礎主檔建置.sql | c367d457b1e57e46489d34e23d35c87d44831bb85bce0c60ad9d4a162d93202e |
| 0002_03_Product物料建置.sql | 23cf4637ab2ec8e80a2a2a334cc2a8ecad61d307c4486d3c2c63c774e004c028 |
| 0002_04_SKU品項建置.sql | 5635430b2de385dede03a49150d98787566c61be53a8158a77768ea09a71e99c |
| 0002_05_供應商品項關聯.sql | 03487f5987ac7f844c3e751f619fd385887202015c34255a2607292e325fdffd |
| 0002_06_建檔結果驗證.sql | b55be829c5d4984df822f0fd6ce70e71bc4a8d877163a44dae89b2cd486e0ae9 |

Runner allowlist: org.Vendor, prd.ProductAttribute, prd.CategoryAttribute, prd.Product, prd.ProductInternalProfile, prd.ProductCommerceProfile, prd.ProductSku, prd.ProductAttributeValue, prd.ProductSpec_PlasticPipe, prd.ProductSkuVendor, log.AuditLog, cmn.Unit, cmn.Currency, prd.ProductCategory, prd.ProductType, prd.Brand. Only the first 11 can be INSERT targets; lookup objects are SELECT-only. AST rejects UPDATE/DELETE/MERGE/DDL/transaction control/external table sources. Only frozen sp_getapplock calls permitted. The original PREP target/object allowlist remains intact. New business entry requires externally trusted approval digest, AUTHORIZED_TEST_WRITE status, exact scope hash, target, actor, SQL hashes, Before and INSERT deltas; this request supplies none of that authorization.

Transaction: one SqlConnection / one Serializable SqlTransaction / XACT_ABORT ON; 02→03→04→05→06→exact ExpectedChanges check→COMMIT→06 SELECT on same connection. Existing GTec.Numbering.Product/ProductSkuCrud/ProductSku locks retained. Any precommit failure rolls back all changes; durable attempt fence persists across COMMITTED/UNKNOWN and blocks retries. Actual commit followed by injected acknowledgement loss and denied resend passed in isolated AT.

Targeted AT: 34 PASS in BusinessAT-10; original compatible columns/defaults/collations/indexes/checks/FKs, not dbo.PrepItems fixture. Step2/Step3/precommit rollback verified with unchanged counts. Build: 0 warnings / 0 errors. Real-target write path intentionally NOT TESTED before approval.

Remaining risks: Before counts include AuditLog and may drift during normal app activity; drift fails closed and requires a revised scope and fresh approval. Generated identities/codes/timestamps are not reserved. A matching concurrent candidate may require reuse and new ExpectedChanges; current approval scope does not silently accept changed counts. Durable fence relies on the pinned execution machine/local storage; preserve it and the audit, never blindly rerun UNKNOWN. Isolated databases retained for review. Production reuse requires separate target policy and separate authorization; this runner denies PROD.

Approval scope requested: only Batch0002 on the target above, the exact BusinessScope.json hash and five frozen SQL hashes, INSERT29/UPDATE0/DELETE0, using the bound Windows identity. No TEST write has been authorized or executed. Stop at AWAITING_TEST_WRITE_APPROVAL.
