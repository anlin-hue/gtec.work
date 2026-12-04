# 658 R07 Sidebar Hold-Open Initialization Fix — 2026-10-12

VERSION=658；Revision=R07；基準為已交付 R06 完整包。由該包恢復最新工作成果，未套用舊 Baseline。

## 問題與證據邊界

使用者回報 R06 仍無法在新頁保持展開。已提供的 Console 截圖顯示首頁／公司文件總覽 initialized=true、Toggle API=function、pending=null、held=undefined，證明腳本可載入，但並未提供 SOP 子頁的 pending／Hold 結果。
因此這些截圖不足以證明某個 runtime 根因，本次不宣稱已重現或已驗收成功。
靜態來源可確認 R06 Hold script 在 DOMContentLoaded 前立即初始化，而既有 Sidebar preference 到 DOMContentLoaded 才套用。本次依使用者確認的「先套用設定、再主動展開」順序補上明確協調。

## 修改

1. GTec.Procurix.Web/Views/Shared/_Layout.cshtml：既有設定套用／持久化初始化完成後設 gtecSidebarStateReady=true，發出 gtec:sidebar-state-ready。
2. GTec.Procurix.Web/wwwroot/js/gtec-sidebar-navigation-hold.js：等待 DOM ready與上述設定完成；事件若先來，只記 ready，直到自身 DOM callback 再初始化。此 callback 註冊在 vendor/layout ready callbacks之後，並以公開 getOrCreateInstance 取得原生 instance。
3. 導覽 listener 改成 document capture，仍只處理 #sidebar_menu 內正常同分頁 anchor。不攔截 href、不改 Router；避免 parent/menu capture 的 stopPropagation 阻止記錄 pending。
4. 保留 R06 門檻：Level2+ 每次記目標，不檢查 expanded/collapsed；新頁 pending URL命中一定held=true、armed=false。isActive只判斷是否需要原生toggle展開。
5. FirstEnter只armed、FirstLeave才release；ManualToggle優先；Level1清除三項狀態；沒有Timer／CSS強制展開／寬度修改。
6. 保留 Layout temporary preference guard：Hold 不覆寫使用者既有 localStorage設定。Hold本身仍只存sessionStorage。
7. 新增只讀支援函式 gtecSidebarNavigationHoldState()，輸出revision、preferencesReady、desktop、held、armed、pending、current、collapsed。沒有Console Log，無附件或敏感資料，無DB／外部API。

## 原生來源與語意

ThemeReference/metronic-9.5.0/demo1/index.html 的 sidebar_toggle；實際 _Sidebar.cshtml 亦使用 data-kt-toggle=body、data-kt-toggle-class=kt-sidebar-collapse。
實際 API 來自 wwwroot/assets/vendors/ktui/ktui.min.js：KTToggle.getOrCreateInstance、isActive、toggle、on('toggle')。
isActive=true 是 body存在collapse class。CSS hover可能只改視覺寬度，不代表API一定false；Pending／Hold與這個狀態分離。
現有 wwwroot/assets/css/styles.css、assets/js/layouts/demo1.js 均未改。
後端Sidebar／Active／權限／Localization／parent展開均未改。Mobile Drawer、PWA _PwaLayout均未改；Desktop gate保留。

## 使用者驗收

以左側Sidebar进入SOP主文件，不使用中間Dashboard快速入口：
初始收合→Hover展開→展開標準作業程序→點SOP主文件→新頁在滑鼠外仍展開→Parent與Active可見→不碰Sidebar仍展開→FirstEnter仍展開→FirstLeave才收合→恢復Hover。
若仍失敗，在新頁Console執行：

```js
gtecSidebarNavigationHoldState()
```

若函式未定義，檢查Console紅色錯誤與靜態檔載入；若preferencesReady未完成，確認此次Layout與JS均已同步。一次回傳上述狀態即可，不要求反覆盲測。

## 異動檔案

- GTec.Procurix.Web/Views/Shared/_Layout.cshtml
- GTec.Procurix.Web/wwwroot/js/gtec-sidebar-navigation-hold.js
- Documentation/658_R07_SidebarHoldOpenInitializationFix_20261012.md
- CHANGELOG.md

ChangedFiles加原值VERSION=658，保留Repo-relative path。
未修改Numbering、Reconciliation SQL、Warehouse、Inventory、StockLookup、Controller、Domain、DB、Migration／Snapshot；未新增CSS。
JS靜態語法、異動範圍與ZIP完整性檢查；未Build／Run／Runtime Test／Deploy／SQL。本次仍待使用者實際驗收，不能以靜態檢查代替第7步結果。

## 交付

658_R07_Test.Procurix_SidebarHoldOpenInitializationFix_20261012.zip

658_R07_Test.Procurix_SidebarHoldOpenInitializationFix_ChangedFiles_20261012.zip

完整包延續約34MB統一規格；不展開其他模組、不開始659。
