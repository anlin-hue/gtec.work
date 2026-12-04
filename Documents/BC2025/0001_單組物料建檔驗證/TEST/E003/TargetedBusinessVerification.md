# Batch 0001 單組 Targeted Business AT

本輪實際來源與唯讀查核已完成。以下PASS表示來源或查詢已執行。查重與Vendor仍保留人工裁決。兩個Runner整合FAIL已有執行證據。14項單組寫入等價驗證目前NOT TESTED。未重跑PREP的28項共用測試。

| ID | Requirement | Mode | Evidence | Result |
| --- | --- | --- | --- | --- |
| AT-01 | Source PDF讀取與雜湊 | STATIC / ACTUAL SOURCE / READ SQL | SourceManifest.json；PDF124頁，來源SHA256及大小相符 | PASS |
| AT-02 | 頁碼與單組候選 | STATIC / ACTUAL SOURCE / READ SQL | SourceSelection.md與SourceEvidence/PDF-008.png；候選與印刷頁碼已辨識 | PASS |
| AT-03 | TEST連線及加密身份 | STATIC / ACTUAL SOURCE / READ SQL | DatabaseIdentity.json；本機服務listener ownership、E002 pinned host、TCP、加密、Windows身份相符；無持久Environment extended property | PASS |
| AT-04 | Category／Unit／Brand／Attribute | STATIC / ACTUAL SOURCE / READ SQL | PrecheckResults/Category、Units、Brand、CategoryAttributes.json | PASS |
| AT-05 | 候選Product／SKU查重 | STATIC / ACTUAL SOURCE / READ SQL | PrecheckResults/Products、Skus、AttributeValues.json與DuplicateCandidateComparison.json；查核完成，REVIEW_REQUIRED | PASS |
| AT-06 | Vendor身份比對 | STATIC / ACTUAL SOURCE / READ SQL | PrecheckResults/Vendors.json；0筆匹配；來源為百晨，法定識別／沿用新增待核定 | PASS |
| AT-07 | Runner真實目標整合 | STATIC RUNNER GATE | RunnerProbes/BusinessTarget.json；TARGET_NOT_ISOLATED | FAIL |
| AT-08 | Runner業務物件整合 | STATIC RUNNER GATE | RunnerProbes/BusinessObject.json；OBJECT_NOT_ALLOWED | FAIL |
| AT-09 | ProductCode | NOT EXECUTED | Runner業務契約尚未支援，未執行本組物料的隔離業務寫入 | NOT TESTED |
| AT-10 | SkuCode | NOT EXECUTED | Runner業務契約尚未支援，未執行本組物料的隔離業務寫入 | NOT TESTED |
| AT-11 | Product建立 | NOT EXECUTED | Runner業務契約尚未支援，未執行本組物料的隔離業務寫入 | NOT TESTED |
| AT-12 | SKU建立 | NOT EXECUTED | Runner業務契約尚未支援，未執行本組物料的隔離業務寫入 | NOT TESTED |
| AT-13 | Default SKU | NOT EXECUTED | Runner業務契約尚未支援，未執行本組物料的隔離業務寫入 | NOT TESTED |
| AT-14 | Attributes | NOT EXECUTED | Runner業務契約尚未支援，未執行本組物料的隔離業務寫入 | NOT TESTED |
| AT-15 | Typed Specifications | NOT EXECUTED | Runner業務契約尚未支援，未執行本組物料的隔離業務寫入 | NOT TESTED |
| AT-16 | Profiles | NOT EXECUTED | Runner業務契約尚未支援，未執行本組物料的隔離業務寫入 | NOT TESTED |
| AT-17 | Vendor Relation | NOT EXECUTED | Runner業務契約尚未支援，未執行本組物料的隔離業務寫入 | NOT TESTED |
| AT-18 | Audit Log | NOT EXECUTED | Runner業務契約尚未支援，未執行本組物料的隔離業務寫入 | NOT TESTED |
| AT-19 | Single Transaction | NOT EXECUTED | Runner業務契約尚未支援，未執行本組物料的隔離業務寫入 | NOT TESTED |
| AT-20 | Rollback | NOT EXECUTED | Runner業務契約尚未支援，未執行本組物料的隔離業務寫入 | NOT TESTED |
| AT-21 | Post-Commit Readback | NOT EXECUTED | Runner業務契約尚未支援，未執行本組物料的隔離業務寫入 | NOT TESTED |
| AT-22 | Repeat Execution Protection | NOT EXECUTED | Runner業務契約尚未支援，未執行本組物料的隔離業務寫入 | NOT TESTED |
