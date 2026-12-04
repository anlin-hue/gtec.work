# WORK-EXECUTE｜Batch 0002｜W13 Single Product/SKU/Vendor

SPEC 版次：SPEC-v0.7.0-0002-01｜2026-11-18
模式：WORK-EXECUTE，先完成 SQL／業務等價測試／精確寫入核准清單；**未授權實際 TestProcurixDb 寫入**。PROD 禁止連線及寫入。

## 唯一作業來源／檔案完整性
本指令必須與同批三份凍結資料包配套讀取，禁止依聊天文字或自行選料替代。

| File | SHA256 |
|---|---|
| 0002_建檔需求規格.md | `0b56d86bad1c935cf2c663b4ac612b74a63809071547a9ab74a392b6bdc820c6` |
| 0002_ProductSku_Data.xlsx | `f82f5a7947115ffec76cf3d90188f98e2e694712237e38be70a8327fca37d253` |
| 0002_決策與疑義.md | `a1a6e4dc6e923a2bf1c57c05175598532d27bdf1d78ad43cbb5828b9e022de1a` |

本文件自身 SHA256 及四份 Google Drive File ID 由 ChatGPT 在交付後另以訊息附送，不得自行假設。當 File ID／版次／Hash 與交付訊息不符時停止。
規範：`GTec.Procurix_AI資料庫建檔協作流程_v0.7_草案`，Google Doc ID `1bf7KwOjT2kVbzDOAW4bzu09ug9PLQQOIb7y0RZ9wmSs`。
來源 PDF File ID `1_CDI5wcFW2RTjbx4gB5zl59UxDcTbfg_`；SHA256 `ebfb0e87f94a5c31080372e4e71a2c0439b3a3b9302dd5c029149b0fb3117993`；PDF 第 6 頁／印刷第 4 頁。

## 指定唯一範圍
- Product：PVC 自來水用塑膠管；Category PIPE；BaseUnit m；Brand 南亞；Standard CNS 4053-1。
- SKU：W13（來源規格代號）；公稱 3/8 吋、近似內徑 13mm、近似壁厚 2.5mm、長 4m、重量 0.174kg/m。
- SKU 名稱建議：PVC 自來水用塑膠管 / 3/8吋 / 厚2.5mm / 長4m / CNS4053-1，須遵守既有集中 Formatter。
- Vendor：百晨企業有限公司；統編 22198499 是公開來源候選，正式 INSERT 前先核實公信資料、現有 Vendor 及必填欄位；不得與百宸混淆。
- 任何價格（9/m、36/支、成本、報價、成交價）皆不寫入；不新增價格 Schema。4m/支為來源包裝資訊，不新增單位或 UnitConversion。
- 不得自行更換 SKU 或新增其他物料。

## 唯一現有工作樹及歷史
工作樹 `C:\dev\repos\wave0707\Test.Procurix`；上次觀察 VERSION 665／REVISION R18。以現有最新工作樹為起點，禁止重解壓／回退／改既有 C# 業務 Service／UI／Schema／VERSION／REVISION。
0001 TEST/E002、PREP/E001、TEST/E003 為歷史驗證證據，不重新執行全量 PREP 也不覆寫歷史。前次 Runner fixture 28 PASS，實際業務物件 Target 有 `TARGET_NOT_ISOLATED`／`OBJECT_NOT_ALLOWED`。

## Codex 必須完成的實作與安全 Gate
1. 核對四份凍結資料包版次／雜湊及來源 PDF，不再進行開放式業務分析。若候選衝突、來源不符：`SPEC_MISMATCH` 並停止，回交 ChatGPT 定案。
2. 在 TEST 僅執行指定 W13 的即時 READ：Product 名稱／Alias／規格／歷史軟刪、SKU、Vendor 統編、Category、Unit、Brand、Attribute、Typed Specification；查到等價或疑似重複不可自動新增／合併。
3. 驗證現有 ProductCode／SkuCode Generator、Serializability／Numbering Lock 順序、Default、Profiles、Attribute、Typed Spec 及 Audit，不能只有資料表欄位 INSERT。
4. 對獨立 BC2025 Runner 做**最小必要**業務執行契約擴充，精確限制 Batch、TEST Server/DB、業務物件、SQL Hash／授權；保留唯一 Connection／Transaction、XACT_ABORT、ROLLBACK、UNKNOWN、重送保護。不得粗暴刪除白名單、不得修改既有應用程式。
5. 在獨立隔離 SQL Server 中，用實際相容的業務 Schema 驗證本批的真正業務寫入與錯誤回復；不是單純 fixture 28 PASS。若需未核准永久 Schema 或修改既有應用程式則停止回報。
6. 生成環境中立 `0002_01_建檔前資料驗證.sql`、視核准缺項生成 `0002_02_必要基礎主檔建置.sql`、`0002_03_Product物料建置.sql`、`0002_04_SKU品項建置.sql`、`0002_05_供應商品項關聯.sql`、`0002_06_建檔結果驗證.sql`。不需要的可選步驟記錄 N/A；所有 SQL 以 Schema.Table、不含 USE/DB 名稱/硬編碼 Identity，SQL 自身不 COMMIT。保留原始 SQL 位元 SHA256，未來 PROD 使用同一凍結版本但須獨立核准及 Precheck。
7. 在真正 TEST WRITE 前提交一次 `TEST_WRITE_APPROVAL_REQUEST`：目標 Server/DB、單組 Product/SKU/Vendor 法定資訊、所有預期 INSERT／UPDATE／DELETE、Attribute 新增、每份 SQL 名稱／SHA256、Runner Allowlist、業務 AT 證據、交易範圍及未決事項。
8. **未取得使用者針對該批凍結 SQL 的明確 TEST WRITE 授權前，不得執行任何 TestProcurixDb 業務 INSERT／UPDATE／DELETE 或 COMMIT。** 一般「繼續／開始」不構成寫入授權。
9. 待明確授權後才可從核准關卡續作 TEST（不重做 PREP），同批唯一原子 Transaction；提交後真實查詢 Before／After／Changes、Result.zip、完整稽核及 Drive 回讀。PROD 本輪絕對禁止。
10. 如任一業務必要 Gate FAIL／NOT TESTED：回報 BLOCKED 而不是虛報 TEST WRITE PASS。

## 保存位置及驗收
Google Drive 根目錄：`15jw_IsPBTYRoa3LDAV6j7OqOA1mIr9SL`。本批 `0002_PVC自來水用塑膠管_W13建檔/` 下保留全部原始 SQL、SQLHashManifest、BatchManifest 及分環境不可變 E### 執行證據。
每次 Execution 報告實際 SQL 身分／Hash、Execution ID、查重、授權、AT PASS/FAIL/NOT TESTED、實際異動／Transaction、ZIP CRC/SHA256、Drive File ID 與位元回讀。失敗不可覆寫既有交付。
完成後只回報具體 `AWAITING_TEST_WRITE_APPROVAL` 或確實 BLOCKER；停止，不自行觸發其他批次或 PROD。

END WORK-EXECUTE
