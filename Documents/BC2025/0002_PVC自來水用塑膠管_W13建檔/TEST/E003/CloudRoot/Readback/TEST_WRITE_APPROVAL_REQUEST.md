# TEST_WRITE_APPROVAL_REQUEST

READY_FOR_TEST_WRITE_APPROVAL，尚未授權。Batch0002 / SPEC-v0.7.0-0002-02 / 665 R18。準備工作TEST/E003；核准後另建TEST/E004，不覆寫歷史。

精確Manifest：TEST_WRITE_MANIFEST.json
SHA256：5e6aa4481b4438106b68830dc1cb52a9f6eb5272a0cffec915d9ae0af043ea52
Target：WMULTRA16 / TestProcurixDb / tcp:WMULTRA16,1433。
Actor SHA256：c0fa4d678e5f7342f4badf573e04205b7860ca2cad12cd09205ba7c710bda0c9。

只允許PVC 自來水用塑膠管（PIPE／M／南亞）及W13（0.375INCH／近似內徑13MM／近似壁厚2.5MM／4M／CNS4053-1）；Vendor百晨企業有限公司／ShortName百晨／VendorCode SQL NULL／統編22198499，關聯SKU。四個新Attribute＋五個CategoryAttribute定義沿用E002，沒有重新QA。完整ExpectedChanges.json：Vendor1、Attribute4、CategoryAttribute5、Product1、Profile2、SKU1、AttributeValue5、Typed1、SkuVendor1、Audit8，共INSERT29／UPDATE0／DELETE0。價格與換算不寫。

SQL原始bytes完全不變：

| SQL | SHA256 |
|---|---|
| 0002_01_建檔前資料驗證.sql | 5f0a7b2de3f44c8c01e42ad1c132a8ad5539b78c0090ee218eab2ce683f8c31e |
| 0002_02_必要基礎主檔建置.sql | c367d457b1e57e46489d34e23d35c87d44831bb85bce0c60ad9d4a162d93202e |
| 0002_03_Product物料建置.sql | 23cf4637ab2ec8e80a2a2a334cc2a8ecad61d307c4486d3c2c63c774e004c028 |
| 0002_04_SKU品項建置.sql | 5635430b2de385dede03a49150d98787566c61be53a8158a77768ea09a71e99c |
| 0002_05_供應商品項關聯.sql | 03487f5987ac7f844c3e751f619fd385887202015c34255a2607292e325fdffd |
| 0002_06_建檔結果驗證.sql | b55be829c5d4984df822f0fd6ce70e71bc4a8d877163a44dae89b2cd486e0ae9 |

01只保留，不重跑；02～05共用一條connection/transaction；06提交前驗證與提交後另一個read-only connection獨立SELECT。Manifest綁定原始SQLSHA、精確object allowlist、Before counts、INSERT29、Actor及Audit8分布。原E002Scope/authorization格式不再是正式入口；需外部提供新approval檔，其Status=AUTHORIZED_TEST_WRITE、ManifestSHA256如上、ExecutionIdentitySHA256如上，並由獨立信任來源指定BC2025_TRUSTED_APPROVAL_SHA256。此輪沒有建立有效授權或設定可信核准值。

Before counts沿用E002唯讀快照。本輪完全沒有連線TestProcurixDb；若日後即時狀態漂移，會在交易內fail-closed，必須更新scope並重新核准，不自動擴大授權或重用不同ExpectedChanges。ProductCode/SkuCode/Identity/UTC均在真正交易中產生，隔離範例ID不得用於TEST。

F01～F16皆PASS；真實TEST COMMIT / 正式TEST After仍NOT TESTED。完整鏈路、Audit、CSV、CRC、Drive回讀證據見TargetedFinalization.md、AuditCoverage.md及CloudProof/Verification-final.json。

剩餘風險：即時Before漂移需重凍結；COMMIT UNKNOWN需人工核對並保留本機fence／audit，禁止刪fence盲目重跑；正式TEST憑證使用既有受控本機exception，但TCP實際加密仍必驗；雲端交付需已連接的工具adapter，無人值守排程未建置。其他target／PROD／UPDATE／DELETE不在核准範圍。
