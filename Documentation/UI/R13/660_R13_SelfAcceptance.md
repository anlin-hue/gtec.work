# 660 R13｜第二層 Sidebar 固定／暫時展開修復

日期：2026/10/30（台灣）。VERSION 維持 660。

## 工作樹與實際修改

本輪發現前次最新工作樹已不存在；使用者補回 R12 Full ZIP、核對完整性後，於「開始處理」授權下恢復至獨立 r13-work，沒有採用現存舊 660-work 或覆蓋其他工作樹。
來源：660_R12_Test.Procurix_OpeningBatchClosure_MaterialSchemaFix_20261030.zip。
SHA-256：2a9ceb1c3ca324311a56359adf55c9a4f50a15d07208f5c4f5aee416b7d0ae77。

**正式程式只改 Script：** `GTec.Procurix.Web/wwwroot/js/gtec-sidebar-navigation-hold.js`。
沒有修改 Razor、data-attribute、CSS、Layout、CRUD、API、Service、Domain、DB 或套件；沿用原有 `menu.dataset.drilldownLevel`。其餘 3362 個 R12 檔案逐位元相同。

## 原因與修正

原 prepareNavigation 對每次 Level 2+ 導覽都記錄 pending，包含已展開及第二層內換頁。下頁初始化不檢查固定偏好，直接 held=true；mouseleave 再 release(true) 強制收合。因此使用者的固定展開會在換頁後被暫時狀態取代。

修正順序：明確 Pinned／Collapsed 偏好優先，只有沒有明確偏好、從關閉第一層進入第二層才允許 TemporaryExpanded。

- 第二層明確偏好使用 localStorage `gtec.sidebar.level2.preference`，值限定 Pinned／Collapsed。第一層手動切換不寫入此鍵。
- sessionStorage 原 navigationHold 鍵只記錄一次目的 URL；初始化立即消耗，不再因第二層換頁重建。
- 暫時展開時，按既有 Toggle 代表固定目前展開狀態：在原 KTToggle 的 pre-toggle 事件取消收合、記錄 Pinned。之後再次按 Toggle 可明確關閉。
- 一般手動切換由原 toggled 事件保存完成後狀態；程式自行 toggle 有 guard，不會假冒使用者設定。
- mouseleave 只作用於 held 的暫時狀態。Pinned 不會進入此分支。
- 同頁進入第二層沿用既有 drilldownLevel 標記與 MutationObserver；未新增 Razor 標記或改 Drawer／Menu 結構。
- 第一層原生 hover/CSS、行動版 Drawer 不變。

## Build 與驗證範圍

Web/Razor Build：PASS，0 Errors、149 Warnings。SDK 10.0.100；先以單節點還原既有套件，再執行一次正式 Build；未更動套件版本。還原時 NuGetAudit=false 僅為本機命令參數，本輪沒有執行套件弱點稽核。
JavaScript `node --check`：PASS。
靜態驗證：19 PASS、0 FAIL。
互動狀態驗證：13 PASS、0 FAIL。

13 項驗證在 Node VM 隔離 DOM fixture 執行，載入專案原版 KTToggle module 與原 Layout persistence script；Component/DOM adapter 為驗證替身，無新 Test Project 或正式程式架構。它驗證事件先後、pending 消耗、storage、換頁及 marker 切換；不宣稱完整站台瀏覽器實測。環境無法啟動 Chromium（socket Operation not permitted），實際站台滑鼠/CSS互動待本機確認。

## 交付前自我驗收結果

| 項目 | 結果 | 證據／範圍 |
|---|---|---|
| 情境 1：第一層關閉進第二層，暫時展開後離開收合 | PASS | 原 KTToggle + Layout script 隔離 DOM 驗證 |
| 情境 2：暫時展開後手動固定，離開不收合 | PASS | pre-toggle 取消收合，Pinned 保存 |
| 情境 3：固定後第二層換頁持續展開 | PASS | 儲存／重新載入偏好，不重設 pending |
| 情境 4：明確關閉後換頁不自動展開 | PASS | Collapsed 優先於 temporary |
| 情境 5：第一層展開進第二層不套 temporary | PASS | 沒有 pending，不因 mouseleave 收合 |
| 明確偏好覆蓋舊 pending／同頁切換／暫時換頁不重設 | PASS | 額外狀態情境驗證 |
| 優先只改 Script、既有 KTUI 元件與標記 | PASS | 1 個既有 JS，無新增正式程式檔 |
| Web/Razor Build | PASS | 0 Errors、149 Warnings，完整 log 附件 |
| JS 語法 | PASS | node --check |
| Static Verification | PASS | 19 PASS、0 FAIL |
| Changed Files Diff Review | PASS | 原因與修正逐段核對；3362 個原檔相同 |
| Full／ChangedFiles 封裝 | PASS | CRC、內容一致、根 VERSION 與 GTec 專案路徑核對 |
| DB／Migration | N/A | 本版無資料庫異動，不需執行 SQL |
| 完整使用者站台瀏覽器驗證 | 待本機確認 | 隔離 DOM 驗證不取代實際站台滑鼠與 CSS 操作 |

Warnings 屬原有 C# nullable/obsolete 與重複 Resource 等；本次沒有修改相關檔案。

## 套用順序

1. 停止網站，套用 Full ZIP 或 ChangedFiles ZIP（後者相對這次 R12 Full ZIP）。
2. 重新建置並啟動網站，重新載入頁面；原 Script 引用含 asp-append-version，未新增引用。
3. 依上表五個情境操作。首次暫時展開時按既有 Toggle 會固定；再次按下可收合。
4. 第二層的明確偏好跨頁保留；沒有新固定按鈕、CSS、資料庫或 SQL 操作。
