# WORK-EXECUTE｜Batch 0002｜W13 TEST 業務建檔續作
SPEC 版次：SPEC-v0.7.0-0002-02｜2026-11-18
狀態：SPEC 凍結並核准必要主檔的業務規格；**TEST 業務資料 WRITE 尚未獲使用者核准**；PROD 禁止。
本文件是既有 Batch 0002 從 E001 BLOCKED/REVIEW_REQUIRED 後的明確續作指令，不是新增 PREP、不是重新選料。

## 四份資料包完整性
根目錄：Google Drive 百宸企業_2025牌價本建檔／0002_PVC自來水用塑膠管_W13建檔／SPEC／SPEC-v0.7.0-0002-02
三份配套檔案的原始位元組 SHA256：
- `0002_建檔需求規格.md`：`5ea8f0e8a9952ace75ae4e4077b2b5f4dbb527c381ab10c3fa316b3b5a6df270`
- `0002_ProductSku_Data.xlsx`：`8903be6f48a1c1727e49161dad0913883fb5d35a4e65d5abda7fa4b85a962cc1`
- `0002_決策與疑義.md`：`55a70f2cb694534f0c3c9f9749c50daadbd679480914b837b7476fa2f5354d6e`
本指令自身 SHA256 與四份 Google Drive File ID 由 ChatGPT 上傳完成後另行提供；Codex 必須下載原始位元組核驗，不得以轉換後 Google Sheet 的雜湊替代 XLSX 原檔 SHA256。
新版四份檔案取代 SPEC-v0.7.0-0002-01，舊版及 TEST/E001 均不得覆寫。

## 唯一指定範圍／業務來源
2025牌價本.pdf（File ID 1_CDI5wcFW2RTjbx4gB5zl59UxDcTbfg_；SHA256 ebfb0e87f94a5c31080372e4e71a2c0439b3a3b9302dd5c029149b0fb3117993）；PDF 第 6 頁／印刷第 4 頁。
Product：PVC 自來水用塑膠管；PIPE、M、南亞。SKU：W13；公稱3/8吋、近似內徑13mm、近似厚度2.5mm、長4m、CNS4053-1。不將13mm寫入外徑。不新增單位換算。不寫任何價格。
Vendor：百晨企業有限公司／ShortName 百晨／VendorCode SQL NULL／統編候選 22198499（必須先核驗）；Vendor 僅關聯 SKU。

## 本輪直接執行的工作
1. 從原中斷點續作，不重做 0002_01 全量 READ、不重做 PREP 28 測試，不解壓、不回退、不改 VERSION／REVISION；工作樹沿用 C:\dev\repos\wave0707\Test.Procurix 的最新狀態。
2. 依四份新版 SPEC 直接修正上一輪 D01/D02/D03：Vendor ShortName、VendorCode NULL、四項新 Attribute 與五項 PIPE CategoryAttribute 的明確核准規格；不再回報『必要 Vendor／Attribute／CategoryAttribute 是新增需求』。
3. 實際產生並凍結所需 `0002_02_必要基礎主檔建置.sql`、`0002_03_Product物料建置.sql`、`0002_04_SKU品項建置.sql`、`0002_05_供應商品項關聯.sql`、`0002_06_建檔結果驗證.sql`；01 維持先前已交付 SQL，必要時僅對候選做增量即時 Precheck，不覆寫舊執行。
4. 02 應於同一 Batch Transaction 中依現況新增或安全沿用 Vendor、四筆 Attribute、五筆 CategoryAttribute；03/04/05 實作 Product、SKU、五筆 AttributeValue、適用 Typed/Profiles/Audit、SKU→Vendor 關聯；06 負責提交前驗證與提交後讀回 SQL。不得修改 Schema、UI 或現有業務 Service。
5. Runner：修正獨立 BC2025 Tooling 的最小業務 Allowlist/Target 及提交證據契約，保留現有安全限制與單 Connection／單 Transaction、Rollback、UNKNOWN、重試保護；禁止直接解除所有 allowlist。使用隔離相容業務 Schema 跑本次 Targeted AT；不能拿 PREP fixture PASS 代替真實業務 PASS。
6. 每份 SQL 僅 Schema.Table，不含 USE、硬編碼 DB/Server/Identity，並留原始位元 SHA256；寫入步驟在同一交易；VendorCode SQL NULL，不假設自動產碼；不得使用未知 Vendor ID／原廠料號，亦不寫價格。
7. 完成真實業務隔離 AT、精確 ExpectedChanges／Target／SQL SHA256 後，提交 `TEST_WRITE_APPROVAL_REQUEST`；**未取得使用者針對本批已凍結 SQL 的明確授權前，不得在 TestProcurixDb 執行業務 INSERT/UPDATE/DELETE／COMMIT**。
8. 取得核准後才可續行 TEST 的 Before／Transaction／After／Changes／Result.zip／完整稽核／Drive 回讀與 ChatGPT 獨立驗收。PROD 本輪一律禁止。
9. 如果必要的 Vendor 法定識別、屬性定義、原 Runner 安全契約或業務 AT 無法通過，精確列出 FAIL 與阻擋並停止；不可再任意挑一個產品、擴張新批次或回退原工作樹。
10. 所有版本與歷史交付不可覆寫。交付新版 SPEC 的 File ID、SHA256、SQL 檔案與雜湊、Targeted AT、預期異動和核准關卡狀態即可停止，不得自行觸發 PROD。

END WORK-EXECUTE
