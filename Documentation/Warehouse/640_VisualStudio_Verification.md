# 640 — Visual Studio／測試環境驗證清單

Work 未執行 Build、SQL 或實際 API 測試。本文件是待使用者驗證的項目，並非 PASS 報告。

## 安裝

- 覆蓋 640 完整包，或使用相對「639 編譯修正版」的 ChangedFiles 包。異動包根目錄含 VERSION=640，保留 GTec.* 專案目錄；ChangesOnly 與 ChangedFiles 兩個檔名內容相同。
- 在正確 DB 先執行 `20261002_083300_640_OpeningImageAIImport.sql`，再跑純讀取 `20261002_083400_640_CheckOpeningImageSchema.sql` 核對兩表、四個 Restrict FK、Index／Unique／RowVersion。
- 在 Visual Studio Build 整個 Solution；未新增 NuGet。確認 Admin AI Provider 頁可正常載入、更新、測試既有設定。
- AI Provider 管理啟用支援圖片的既有 OpenAI／Gemini Model，設定原有 API Key。沒有可用 Provider 時圖片仍可上傳保存，頁面顯示提示；DeepSeek 文字模型不可被送圖片。

## 功能／回歸

| 項目 | 操作 | 預期 |
|---|---|---|
| 保存不辨識 | Draft 批次上傳 JPG、PNG 多張 | 原圖保存、排序、待辨識；無 AI usage、Draft Detail、Ledger／Balance 增加 |
| 格式／大小 | 非圖片內容改名 .jpg、超過 6MB、超過 10 張 | 錯誤提示；合法同次圖片可保存。明細／庫存不變 |
| 多圖辨識 | 勾選 2–3 張執行 | Loading 顯示第幾張／階段／耗時；結果 Modal 顯示每張成功／失敗與現有用量紀錄 |
| 單張失敗 | 成功圖片加無法讀取／無有效盤點列的圖片 | 成功候選保留；失敗原圖與錯誤可查看、重新辨識；不會整批丟棄成功結果 |
| 不確定資料 | 缺少 SKU、Location、Quantity 的圖片 | 空欄／NeedsReview，無自行猜值；Preview 可修改並人工確認 |
| Matching | 精確 SKU、未知 SKU、重複品名、另一倉庫儲位 | 沿用 639 結果，未知／不唯一／不屬倉庫為 Error；不建立物料主檔 |
| 成本 | Cost 空白、非空非法字串 | 空白允許且 Warning 可人工接受；非空非法值 Error |
| 單位／Lot／Serial | 基本單位不一致、重複 Serial（同圖／跨圖／既有庫存） | 使用 639／Core 規則，不可繞過；Lot 使用既有來源說明＋Posting 策略 |
| Preview 編輯 | 逐頁修正並按儲存、排除一筆 | 改動保存、人工確認狀態更新；尚無 Draft Detail 或庫存異動 |
| 未人工確認 | 未儲存確認直接 Import | Reject，明細／來源關聯／圖片狀態不部分完成 |
| Error 不匯入 | 不排除 Error 直接 Import | Reject；修正或明確排除後才可匯入，排除列保留來源 |
| Draft Import | 所選圖片所有未排除列通過，確認 Warning | Draft Detail 建立、候選 FK 連結、圖片 Imported；Ledger／Balance 不變 |
| 重送／雙擊 | 同一 Import 重送、兩個 Request 同時確認 | 只有一次成功；第二次 Reject／版本衝突，無重複明細 |
| 並行修改 | 另一頁 Save 後，用舊頁版本 Import | Reject，重新 Preview；不接受舊版本確認 |
| 並行辨識 | 同圖多次送 Recognition；過期 Lease 後明確重試 | 同時只持有一個有效 Lease；晚回應不能覆蓋新操作 |
| 重新辨識 | 已有候選，不勾重新辨識／明確勾選 | 未勾 Reject；勾選才可取代候選與修正。失敗保留舊候選，但不可匯入到成功重辨識為止 |
| 已匯入防護 | Imported 圖片再次 Run／Import／Edit | Reject，原圖與候選唯讀 |
| Transaction 回滾 | 測試 DB 模擬第二筆 Draft Insert 失敗（權限／約束或測試 harness） | 所有選取圖片的明細／候選 FK／Imported 狀態整筆 Rollback；不留半套 |
| 638 Posting | 正常匯入 Draft 後用既有確認／Post | 沿用 638 Ledger／Balance／Location／Lot 維度與 Duplicate Posting Protection |
| 637 Policy | 無 Opening Batch 用既有核心入口 Receive 10、Issue 4 | Balance=6；Opening 不變成硬性前置 |
| Excel 回歸 | 原 Excel Upload→Worksheet／Mapping→Preview→Import | 639 行為維持、成本 nullable；不直接 Posting |
| 唯讀／權限 | Posted 批次、另一 Batch ImageId、無 Manage 權限 | Posted 來源只看不改；跨批次讀取／修改 Reject，無權限不可操作 |
| 原圖保留 | 辨識／匯入／Posting 後重新開啟圖片 | 原圖可核對，不被暫存自動清除；圖片 Read Route private/no-store |

## 測試資料注意

上述 UI／AI 操作會在測試環境保存圖片、候選與 Draft；是真實服務操作，沒有自動 Rollback。請用隔離測試 DB／Storage，完成後清理專用測試資料或還原測試快照；不可把這份清單當成 Production 測試腳本。原有 637／638 Transaction Rollback harness 保留；本版只作模型相容性調整，未執行。

640 沒有附新增 committed fixtures 的 Test Seed／SQL。純讀取 Schema Check 不新增資料，可以在 Production 執行。正式建表 SQL 是 Schema 升級，與測試資料分開。
