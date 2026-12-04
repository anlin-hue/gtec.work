# Batch 0002 Targeted AT

以下結果限於本輪已執行來源／靜態／唯讀查核。02～06業務SQL與隔離Transaction測試尚未執行。此前28項PREP不重跑、不搬作本組PASS。

| ID | 項目 | 結果 | 證據與界限 |
| --- | --- | --- | --- |
| AT-01 | 來源W13規格 | PASS | RelatedData/Source/SourceMapping.json、PDF006_Printed004.png |
| AT-02 | Vendor身份 | NOT TESTED | 公開候選名稱／統編相符；TEST Vendors=0。公部門登記直接查詢與完整建立契約NOT TESTED；D01／D02待裁決 |
| AT-03 | Category／Unit／Brand | PASS | QueryResults/Category、Units、Brand.csv |
| AT-04 | Product查重 | PASS | QueryResults/Products.csv、ProductAliases.csv，候選範圍0筆 |
| AT-05 | SKU查重 | PASS | QueryResults/Skus.csv、AttributeValues.csv、TypedPlasticPipe.csv，候選範圍0筆 |
| AT-06 | Attribute表達完整 | FAIL | PIPE CategoryAttributes=0；四個新定義與五個分類關聯提案待核定，現況無法完整保存 |
| AT-07 | ProductCode | NOT TESTED | Vendor必填與屬性門檻未通過，本組隔離業務寫入尚未執行 |
| AT-08 | SkuCode | NOT TESTED | Vendor必填與屬性門檻未通過，本組隔離業務寫入尚未執行 |
| AT-09 | Default SKU | NOT TESTED | Vendor必填與屬性門檻未通過，本組隔離業務寫入尚未執行 |
| AT-10 | Profile | NOT TESTED | Vendor必填與屬性門檻未通過，本組隔離業務寫入尚未執行 |
| AT-11 | Typed Specification | NOT TESTED | Vendor必填與屬性門檻未通過，本組隔離業務寫入尚未執行 |
| AT-12 | Vendor／SKU關聯 | NOT TESTED | Vendor必填與屬性門檻未通過，本組隔離業務寫入尚未執行 |
| AT-13 | Audit Log | NOT TESTED | Vendor必填與屬性門檻未通過，本組隔離業務寫入尚未執行 |
| AT-14 | 單一Transaction | NOT TESTED | Vendor必填與屬性門檻未通過，本組隔離業務寫入尚未執行 |
| AT-15 | 中途失敗ROLLBACK | NOT TESTED | Vendor必填與屬性門檻未通過，本組隔離業務寫入尚未執行 |
| AT-16 | COMMIT UNKNOWN | NOT TESTED | Vendor必填與屬性門檻未通過，本組隔離業務寫入尚未執行 |
| AT-17 | 重送／併發 | NOT TESTED | Vendor必填與屬性門檻未通過，本組隔離業務寫入尚未執行 |
| AT-18 | 提交後SELECT | NOT TESTED | Vendor必填與屬性門檻未通過，本組隔離業務寫入尚未執行 |
| AT-19 | 無非預期資料異動 | PASS | PrecheckExecution.json只執行SELECT；BusinessWrites=0 |
| AT-20 | 不涉及價格寫入 | PASS | 本次只執行READ SQL，沒有價格寫入 |
| AT-21 | SQL環境中立 | PASS | SQL/0002_01_建檔前資料驗證.sql靜態檢查；僅此已產生SQL，02～06未製作 |
| AT-22 | SQL原檔SHA256 | PASS | SQLHashManifest；僅01實際產生／執行，其餘未製作 |
