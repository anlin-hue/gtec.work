# 643 Inventory Opening 第一階段整合收尾

日期：2026-10-02。唯一基準：修正 CS0833 後、使用者確認可編譯的 642 完整專案。
基準 ZIP SHA-256：`e7cfe7deef9275b92b29b823668ef5eb32db33790cb970a85278d4ad8486faba`。

## 實際異動

- 手動 Header／Detail 與 Excel、圖片、PWA 寫入統一只允許 Draft；Reviewing／ReadyToPost 可撤回至 Draft 後修改。Posted／Reversed／Cancelled 不提供輸入操作。
- 保留原本「檢查 → 確認明細（ReadyToPost）→ 確認正式入庫」核心；沒有把 Posting 改成直接從 Draft 執行。Posting 與 Reversal 方法保留原始實作，仍做最終庫存驗證及交易防重。
- Excel 解析完成後，在 Serializable Transaction 中重查 Batch／Warehouse，才保存 Import Session，避免上傳解析期間批次已被確認或入庫。
- 圖片 Upload／Recognition／修正／Import 統一檢查有效倉庫；只允許辨識完成／需確認圖片編輯候選。待上傳圖片不能送 AI；辨識中仍使用既有 lease 防重及到期重試。
- AI 結構化結果建立後才進辨識完成／需確認狀態，再送既有 Excel 共用 PreviewCandidatesAsync。批次部分辨識失敗仍保留其他成功圖片。
- Excel／Image／PWA 使用既有 MaterialMatchingService、Alias、人工確認與共用 Excel Validation。共用工作值清理包含 Warehouse／Location／數量／成本基本正規化、Unit 清理、Lot／Serial／Remark Trim；保留原始來源快照，不改正式主檔或歷史序號。
- 手動 SKU 選擇顯示同一 Matching Service 的候選風險與人工比較入口。使用者的手動選擇不被自動替換；已儲存明細可到 Draft 人工判斷／清理頁修改，仍需重新檢查。
- Location Picker 在 Batch 不存在時不會退回查詢所有倉庫。
- Draft 與 Posted 均可從明細三點選單追溯來源。圖片採實際 Candidate→Item FK，區分桌面圖片與有 ClientUploadId 的 PWA 圖片；顯示原圖、候選列、拍照／上傳資訊。Excel 利用既有 SourceDescription 的 Session ID 顯示原檔、Worksheet、標題列及匯入資訊。
- 尚未建立 Lot 的 Draft 不會查詢其他 null-Lot Balance 當作本明細庫存。
- 共用批次／明細／驗證／庫存狀態及人工決定文案。修正上傳全部失敗仍回 ok=true；安全錯誤呈現不洩漏巢狀 EF／SQL／Provider Exception，既有 Log 保留。
- 主檔編輯／Alias 啟停按鈕依現有 Product.Products.Edit 呈現；Inventory Opening／圖片／PWA 仍沿用 Inventory.Foundation.Manage。

## 沿用、防重與政策

PWA IndexedDB Blob Queue、Owner 分隔、本機待上傳／上傳中／已上傳／失敗提示、網路恢復補傳均沿用 641。本版不新增 PWA framework 或 queue。

Server 仍是同一 OpeningBalanceImage／FileMaster／既有 File Storage。PWA ClientUploadId＋內容 Hash＋既有 filtered unique index／transaction lock 保留；有網路只上傳，不呼叫 AI。

已 Posted Batch 不新增 Server Image。若照片先前已成功上傳但回應遺失，相同 Owner／Batch／Warehouse／ClientUploadId／內容的重試仍可取得既有回執；不建立新圖、不重設圖片狀態、不執行 AI。這是回執冪等性，並非允許 Posted 寫入。

Excel Confirm 保留 Session Status／Revision／Serializable 防重；Image Import 保留 RowVersion、人工確認、Imported 狀態與 Candidate→Item 防重；Posting 保留既有狀態、transaction 與唯一來源 index。三層未合併成新機制。

InventoryTestOperationService、InventoryPolicyOptions、637 No-Opening 設定、Receive／Issue 測試入口及主程式註冊均未修改。沒有新增 Opening Lock。

## DB／SQL

Schema、Entity Table Mapping、DbContext、既有 EF Migration／Snapshot 都沒有變更。**無新 EF Migration，無 643 升級 SQL。** 已完成 642 T-SQL 的資料庫不需再升級。

新增 `GTec.Infrastructure/Sql/20261002_150000_643_CheckOpeningPhase1.sql`：唯讀 sys metadata 檢查，不新增業務或測試資料、不執行 DDL、不需 Transaction／Rollback，可在 Production 查詢 metadata（需權限）。檢查 Table／int PK、關鍵 unique indexes、FK、Check Constraint、immutable／Posted protection triggers；只列出結果，不自動修復。

本版未執行此 SQL。metadata PASS 不代表 Workflow／Concurrency 已實測通過；缺少舊版物件時，應依完整包內對應版本的原始 T-SQL 檢查及升級，勿自行新增第二套表。

## 驗證狀態及既有界線

依指示 **未 Build、未執行實際測試、未呼叫 AI API**。只做相關程式碼與封裝內容核對；請依 `643_VisualStudio_Mobile_Verification.md` 在測試環境驗證。

- 既有 Lot 仍由 Posting 按 Batch／Item 建立；Excel／AI 的現場 Lot 值保留來源說明，不在 643 引入另一套 Lot 機制。
- Excel Completed Session 原有設計會清除 DataJson／MappingJson；本版只追溯尚存 metadata，沒有聲稱可以還原已清除 Mapping。
- Excel 來源描述若被人工整段移除，既有 Session 字串追溯可能無法辨識；圖片 FK 追溯仍有效。沒有為追溯新增重複 Schema。
- Excel 可回 Mapping 調整，資料內容錯誤可修正原 Excel 再上傳；圖片可於 Preview 修正；Draft 可人工修改並重新檢查。
- 已有附件／圖片匯入來源的 Draft 刪除限制保留，不為整合而解除追溯 FK。

## 套用交付

完整包與 ChangesOnly 均由上述 642 基準產生。異動包根目錄有 VERSION，保留 GTec.* 路徑；不包含 bin／obj 產物或未修改檔案。沒有刪除或搬移舊檔。

`643_ChangedFiles.txt` 列出所有 New／Modified，`643_ChangedFiles_SHA256.tsv` 列出相對路徑與 before／after hash。封裝時核對：642＋異動檔案逐位元等於 643 完整包、ZIP CRC 完整、VERSION=643。
