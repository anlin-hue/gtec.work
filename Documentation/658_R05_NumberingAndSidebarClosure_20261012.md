# 658 R05 Closure Pack — Numbering Phase 1 + Sidebar Hold Open

VERSION：658
REVISION：R05
DATE：2026-10-12

版號更正：本包延續剛才的 Closure 工作成果，僅更正重複使用的 R04 交付版號為 R05；功能與 SQL 修復邏輯不變。檔名、文件、CHANGELOG、程式註解、SQL Header／temp table 名稱同步更正。下次正式交付使用 R06。

基準為上一輪最新 R03 Work 工作樹；開始前逐檔核對 R03 完整 ZIP，差異為零。沒有改用較早 Baseline。
R03 曾由使用者清除方案後 Build 成功；R05 未 Build／Run／Runtime Test／Deploy，待使用者 Visual Studio 驗收。

## 修改摘要與檔案

| Repository-relative path | 本次變更 |
| --- | --- |
| GTec.Procurix.Web/Views/Shared/_Layout.cshtml | 暫時 Hold 期間跳過既有展開偏好套用／保存；引用共用 JS |
| GTec.Procurix.Web/wwwroot/js/gtec-sidebar-navigation-hold.js | Desktop Level 2+ 一次性 Navigation Hold，原生 KTToggle API |
| GTec.Infrastructure/Sql/658_R05_DocumentsNumberingSequence_Reconciliation_20261012.sql | 七組 Documents Counter 動態 Audit／Reconcile；資料修復 Query，未執行 |
| Documentation/658_R05_NumberingClosureAudit_20261012.md | 五組核心、七組文件序列、資產資料、附件、全 Solution 與 Phase 2 風險盤點 |
| Documentation/658_R05_NumberingAndSidebarClosure_20261012.md | 本交付說明、Sidebar 靜態核對與 ChangedFiles Manifest |
| CHANGELOG.md | VERSION 658 / REVISION R05 紀錄 |

ChangedFiles 另包含原值 VERSION=658。五組業務服務／Controller／DTO／表單全部保持 R03，未重寫。
沒有刪檔、沒有修改 Warehouse／Stock Lookup／Document List／Procurement／Project UI。

## Numbering Closure

詳見 658_R05_NumberingClosureAudit_20261012.md。
五組 Preview 都只讀；Auto Create 重新計算且不信任 Candidate；Documents Serializable＋UPDLOCK/HOLDLOCK，其他四組 Serializable＋transaction-owned sp_getapplock。
序列與正式 Entity 寫入都在正式 Create 交易內。Manual Product／Announcement／Asset Code、SOP 修訂、B/D 共用流水保留。
目前 DB 匯出確認 IDOC_REG CurrentNo 4 > master max2；IDOC_SOP CurrentNo2 > master max0；其他五組一致。
SOP 預覽 SOP-003 是歷史虛高 counter 結果。本次 SQL 重新計算正式最大值，非全部歸零；SOP／SOPS soft-deleted 已發號文件也算入。
SQL 若資料或設定無法安全辨識，輸出 BLOCK 並回滾；不修改 Asset Counter／INV_*／Daily Sequence。
SQL 尚未執行，因此不宣稱 DB 已修好。正式使用者執行後結果以當下資料為準。
公告附件以正式 ReferenceId 與保存的 ObjectName 關聯／讀寫，Candidate folder 不必搬；詳細六項檢查已記錄。
PAY 空號風險、Receipt／ISO 併發風險仍列 Phase 2；本次不改。

## Sidebar 實際來源與 API

| 實際路徑 | 使用依據 |
| --- | --- |
| ThemeReference/metronic-9.5.0/demo1/index.html | 原生 Sidebar／Toggle／Menu／Drawer DOM 與資源引用 |
| GTec.Procurix.Web/wwwroot/assets/vendors/ktui/ktui.min.js | 官方 KTToggle.getOrCreateInstance、isActive、toggle、on('toggle') 公開 API |
| GTec.Procurix.Web/wwwroot/assets/js/layouts/demo1.js | 原生 Layout Toggle integration 與動畫處理，未修改 vendor script |
| GTec.Procurix.Web/wwwroot/assets/css/styles.css | demo1.kt-sidebar-collapse .kt-sidebar:hover 原生 CSS hover，未修改 |
| GTec.Procurix.Web/Views/Shared/_Sidebar.cshtml | 既有 drilldown：Level 2 項目提升至 DOM root，dataset.drilldownLevel='child'；未改 Active／Menu 設計 |
| GTec.Procurix.Web/Views/Shared/_Layout.cshtml | 既有使用者 Sidebar 偏好持久化，本次只加 Temporary Hold guard |

實際版本没有獨立 Sidebar.expand()/collapse() 或 Hover Script 事件，Hover 由 Template CSS 控制。
因此使用公開 KTToggle.toggle()＋isActive() 對既有 kt-sidebar-collapse 狀態做暫時展開／回復，沒有私有 API、沒有 style.width、沒有複製 Sidebar CSS。
不假設 Component Ready：腳本在 vendor／layout script 後引用，呼叫 getOrCreateInstance 明確完成原生 Toggle 初始化，KTUI 後續 init 重用 instance。

## Hold 邏輯

1. Desktop >=1024px 且使用者原為 collapse/hover 模式時，Level 2+ Sidebar Link 正常 click 導覽前保存 sessionStorage key `gtec.sidebar.navigationHold`；值是目標 pathname+search，防止其他頁誤套用。
2. Keyboard Enter 沿用 anchor 原生 click；Ctrl/Meta/Shift/Alt、新分頁、download、hash、外站不存 Hold；不改 Router、不 preventDefault。
3. logical depth = 原 menu 根1（drilldown child 根2）＋kt-menu-accordion 祖先數，支援未來更深層，無硬編碼 Documents／Inventory 等路由。
4. 新頁確認目標與 Desktop、原生 instance 後，設定 runtime Hold=true，呼叫原生 Toggle 展開；ReleaseArmed=false。沒有 timer。
5. 既有 Layout apply/save preference 在 Hold 期間略過，避免把暫時展開寫入既有永久 localStorage 偏好。Hold 本身僅使用 sessionStorage，未新增 localStorage state。
6. 第一次 mouseenter 僅 ReleaseArmed=true；第一個 armed mouseleave 才清除 pending/runtime、原生 Toggle 回 collapse，恢復 Template 原本 hover。
7. 不進 Sidebar、不 Leave 就保持 Hold。再點 Level 2+ 更新下一頁 pending target，繼續一次新的 Hold。
8. 原生 on('toggle') 辨識使用者操作，先清除 Hold，不再自動展開；內部 API 操作另有小範圍 guard，不取消 native toggle。
9. Level 1 Link 不建立 Hold並清除 pending；固定展開的使用者不被改成 hover。Responsive 進 Mobile 清理 Hold並回原 collapsed 偏好，Drawer API 不修改。
10. 一份 shared JS、一次 listener 安裝 guard。Template Hover 沒有既存 JS enter/leave handler，因此只綁一組 mouseenter/mouseleave，沒有 duplicate pointer listener。

PWA 使用 Areas/Pwa/Views/_ViewStart.cshtml 的 _PwaLayout，未引用此 Desktop JS；Mobile Drawer／PWA Footer 保持原程式。
未新增 CSS／UI Framework／第三方套件；沒有修改 Sidebar HTML、menu classes、Active marker、parent group，因此保留既有 Active 判斷／drilldown／Active Scroll。
Temporary 展開以原生 Toggle 呈現，解除後回復原生狀態；沒有改永久 pin 設定。

## 靜態確認／驗收邊界

- R03 五組業務取號核心、DTOS、服務與 Controller 未回退／未修改。
- Documents 七組序列對應及正式資料 Max 已盤點，Asset 差額只報告，不回退。
- SQL 含 Before／Max／Expected／Update差異／After／TRY/CATCH／transaction／rollback，未執行。
- Level 1 不建 Hold；Level 2及3+ 共用；First Enter不收；First Leave才釋放；沒有自動收回 timer。
- User Toggle 優先；saved preference 不被 Temporary 展開覆寫；Mobile/PWA 不新增行為。
- Menu Active／Expanded Parent 沿用 R03，沒有重設 KTMenu 或改 accordion。
- No DB Schema／Migration／Snapshot 變更；新增 SQL 只為資料修復。沒有 Seed Query／Schema Query。
- R05 未做 Build 或實際 Sidebar／併發／附件操作測試，以上為靜態核對結果。執行 SQL／實際互動由使用者驗收。
- 沒有發現需擴張本次範圍的 Blocking Issue；Asset 歷史差額及 Phase 2 風險保留追蹤。

## 正式交付包

658_R05_Test.Procurix_NumberingAndSidebarClosure_20261012.zip

658_R05_Test.Procurix_NumberingAndSidebarClosure_ChangedFiles_20261012.zip

同一主名称，ChangedFiles 只多 _ChangedFiles。VERSION 檔仍為658。完整包保留 Source/Razor/JS/CSS/RESX/ThemeReference/vendor/media/Migration/Snapshot/Documentation/scripts/T-SQL。
排除 .git/.vs/bin/obj/App_Data/LocalStorage/runtime cache/log；無其他 Cleanup。
本次正式交付為R05；下次新交付遞增R06，未開始659或Numbering Phase2。
