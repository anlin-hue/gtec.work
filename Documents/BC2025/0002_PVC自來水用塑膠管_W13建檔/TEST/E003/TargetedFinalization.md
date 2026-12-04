# TargetedFinalization

狀態：READY_FOR_TEST_WRITE_APPROVAL。Batch0002 / TEST/E003 / 665 R18。

本輪沿用E002的SPEC-v0.7.0-0002-02、六份凍結SQL及34項業務AT，不重做牌價本分析、QA、PREP28或完整業務測試。本輪正式TestProcurixDb COMMIT：**NOT TESTED，未授權**；PROD禁止。

| 項目 | 驗證 | 狀態 | 證據 |
|---|---|---|---|
| F01 | 完整執行鏈路 | PASS | TargetedRuns-05/CompleteChain/Execution/：所有要求的目錄／檔案自動產生 |
| F02 | 提交前 Before | PASS | 交易內、任何業務寫入前保存 subject rows 及全表 key/row fingerprints |
| F03 | 提交後 After | PASS | COMMIT_ACKNOWLEDGED 後另一 SqlConnection 讀回；未提交／UNKNOWN 不產生 confirmed After |
| F04 | Changes.csv 真實明細 | PASS | 29筆CSV逐列解析並與獨立After row images比對一致 |
| F05 | Product / SKU / Vendor ID | PASS | 隔離實際 ProductId=1、PIPE-00001；SkuId=1、PIPE-00001-00001；VendorId=1；不是TEST資料或預留碼 |
| F06 | 全部必要 Audit | PASS | 8筆DB Audit + 29筆Execution Audit；10筆必要主檔新增均逐筆可追溯 |
| F07 | Result.zip CRC / SHA256 | PASS | 共用Packager對每entry計算CRC32及SHA256；Python獨立重驗 |
| F08 | Google Drive上傳／回讀 | PASS | CloudProof/Verification-final.json：7份共用交付計畫檔全部比對實際File ID/parent/raw SHA/ZIP payload；另有FileID錯誤拒絕測試 |
| F09 | 整批 Rollback | PASS | 03完成後、04前注入失敗；整批完整row snapshots不變，無開啟交易 |
| F10 | COMMIT UNKNOWN不重送 | PASS | 隔離SQL確已COMMIT後注入遺失回應；UNKNOWN；持久fence拒絕重送；Changes無偽造confirmed資料 |
| F11 | Runner可重用性 | PASS | BusinessRunner/Manifest/SQLPolicy與Drive verifier皆無W13常數；另一Batch政策僅改Manifest即接受，未新增Batch class或寫入其他Batch |
| F12 | SQL原檔完整性 | PASS | 01～06、Inputs副本、執行證據SQL副本逐bytes SHA一致；SQL修改0 |
| F13 | 無非預期業務異動 | PASS | 交易前後全row key/hash差異僅29筆INSERT；UPDATE0、DELETE0；實際CSV再對After |
| F14 | 未寫入TestProcurixDb | PASS | 本輪僅連既有／新建LocalDB；正式入口負向授權測試在連線前拒絕 |
| F15 | 未操作PROD | PASS | 無PROD連線；共用Manifest policy拒絕PRODUCTION |
| F16 | VERSION / REVISION | PASS | 665 / R18與開始前raw bytes一致；213份E001/E002歷史檔SHA未變 |

唯一最終控制驗收為TargetedRuns-05（11項控制檢查全部PASS）；TargetedRuns及-02/-03為失敗定位留存，-04為中間PASS。最終修改僅共用封裝排除obj/bin/.git及雲端metadata驗證加強，這兩項另行封裝／回讀驗證，不重跑已PASS的交易／業務測試。

FIX-01完成：共用入口在執行後自動生成Before/、After/、Changes.csv、RelatedData/、Validation.json、ExecutionLog.txt、Result.zip、完整執行稽核報告.md、DeliveryManifest.json及DriveDeliveryPlan.json。完整隔離範例位於TargetedRuns-05/CompleteChain/Execution；雲端範例：https://drive.google.com/drive/folders/1myoAZykY6Dc4oCzZu8MX1YZULG7YxueQ 。

FIX-02完成：DB Audit仍為8筆；Vendor/Attribute/CategoryAttribute新增未找到必須另寫log.AuditLog的既有Create契約，不自行新增業務規則。每筆新增、FK、Actor、Execution、Manifest/SQL hash均在Execution Audit追溯。詳AuditCoverage.md。

FIX-03完成：正式執行從Business0002移至BusinessRunner，批次資料來自Manifest；原Business0002僅保留歷史fixture及相容轉接。原PREP Runner/Contract/Fixture不改、不重測。共用Drive階段由連接器adapter完成upload/fetch，再由通用VerifyDriveDelivery.py核對；不在Runner保存OAuth或下載簽章URL。

正式核准的唯一新契約為TEST_WRITE_MANIFEST.json，SHA256 5e6aa4481b4438106b68830dc1cb52a9f6eb5272a0cffec915d9ae0af043ea52。它取代E002硬編碼執行契約；SQL byte不變。預定真實執行使用新的TEST/E004；若Execution或即時Before發生變動，必須重凍結並重新核准，不覆寫E003。預期INSERT29（業務21+Audit8）、UPDATE0、DELETE0。

本文件是可核准狀態，不是寫入授權。尚未產生實際TEST ProductId/SkuId/VendorId；所有範例ID只屬隔離DB。
