# 658 R06 Sidebar Hold-Open Logic Fix — 2026-10-12

VERSION：658；Revision：R06。唯一基準為最新 R05 工作樹，已逐檔確認與已交付 R05 完整 ZIP 一致。
本次僅修 Sidebar Shell Temporary Hold；未 Build／Run／Runtime Test／Deploy，實際第7步「新頁保持展開」待使用者驗收。

## R05 Bug 與修正

R05 把 Toggle 狀態混入兩個業務門檻：

```js
if (depth(link) < 2 || (!held && !toggle.isActive())) { clearPending(); return; }
if (desktop.matches && pending === currentUrl && toggle.isActive()) { /* Hold */ }
```

當 isActive()=false、且未 held 時，第一處直接清掉 pending；第二處則讓已展開的新頁無法进入 Hold。
兩處都不應以收合／展開狀態決定 Navigation Hold。本次未把問題歸因為 Document Loaded，也未修改初始化架構。

R06：

```js
if (depth(link) < 2) { release(held); return; }
// Every eligible Level 2+ navigation writes the latest target URL.
sessionStorage.setItem(key, target.pathname + target.search);

if (desktop.matches && pending === currentUrl) {
    held = true;
    armed = false;
    window.gtecSidebarNavigationHold = true;
    setCollapsed(false); // Only toggles if currently collapsed.
}
```

Desktop／正常同分頁 Sidebar Link 適用原有判斷；Ctrl/Meta/Shift/Alt、新分頁、download、外站／hash 導覽不新增 Hold。
Keyboard Enter 使用 anchor 原生 click，href Navigation 不攔截。

## Template／API 真實語意

- ThemeReference/metronic-9.5.0/demo1/index.html，sidebar_toggle 使用 data-kt-toggle="body"、data-kt-toggle-class="kt-sidebar-collapse"。
- GTec.Procurix.Web/Views/Shared/_Sidebar.cshtml 同樣設定。
- GTec.Procurix.Web/wwwroot/assets/vendors/ktui/ktui.min.js 的 toggle component：isActive() 檢查 target body 是否包含設定的 class；toggle() 呼叫原生 class 更新流程。
- GTec.Procurix.Web/wwwroot/assets/css/styles.css 的 demo1.kt-sidebar-collapse .kt-sidebar:hover 使用原生 CSS hover 視覺展開。
- GTec.Procurix.Web/wwwroot/assets/js/layouts/demo1.js 沿用既有 Toggle integration，未修改。

isActive()==true：body 有 kt-sidebar-collapse，收合模式。
isActive()==false：body 沒有該 class，展開模式。
純 CSS hover 的視覺展開本身不必移除 body class，因此畫面看起來展開不等於 API 必為 false；兩種 API 狀態在 R06 都可進入 Hold。
實際使用公開 getOrCreateInstance(control)、isActive()、toggle()、on('toggle')；沒有假設或呼叫未核實的 activate()/deactivate()。
getOrCreateInstance 明確取得／建立原生 instance；沿用 R05 在 vendor/layout script 之後載入的初始化位置。

## 最終行為

| 情境 | R06 行為 |
| --- | --- |
| Level 2+，已展開或收合 | 一律寫 pending target，正常 href navigation |
| Hold 中再點 Level 2+ | 更新 pending 到新的目的頁，下一頁重新 held=true、armed=false |
| 新頁 pending URL 命中 | 一律 held=true、armed=false；只有 collapsed 才原生 toggle 展開 |
| 初始滑鼠在 Sidebar 外 | armed=false；不因初始未 hover 而解除 |
| 完全不碰 Sidebar | 保持 Hold，沒有 timer／scroll／blur 自動釋放 |
| First Enter | held 時僅 armed=true，不收合 |
| First Leave | held且armed才 clear pending/held/armed、原生 collapse，回復原生 hover |
| Level 1 Link | release(held) 清除三項狀態；原來 held 才回復 hover，不改非 held 使用者偏好 |
| 使用者 Toggle／Collapse | 原生 toggle 事件先 release(false)，接著原生操作，後續 hover 不重新 Hold |
| Mobile／PWA | Desktop media gate及既有resize release保留；PWA獨立Layout未引用此JS |

logical depth 計算、既有 drilldown Level 2 項目提升、Active／Permissions／Localization／Parent Expand全部不改。
保留一組 mouseenter/mouseleave、nativeChange guard及避免重複初始化的data guard；沒有新增第二套hover state machine。
R05 Layout 的 temporary preference guard 保留；本次沒有改 Layout、Sidebar HTML、CSS或Vendor API。

## 靜態核對與限制

Click gate 與初始化 gate 都不再含 isActive；該 API 只出現在 setCollapsed 的「需要改變原生狀態嗎」判斷。
setCollapsed(false) 不會把已展開的 Sidebar 反向收合；新頁明確 armed=false；Level1完整清除，manual toggle優先。
沒有 Timer、width/transform/display hack、force-open CSS、Debug Log、第三方套件。
JS僅做靜態語法檢查，未執行 DOM／瀏覽器／互動測試。依使用者16步流程，第7步與Active可見須由使用者Run驗收；不宣稱Runtime已通過。
Numbering核心／R05 Reconciliation SQL／Inventory／Warehouse／StockLookup／DocumentCenter／Migration／Snapshot與R05逐檔保持一致。

## Changed Files

1. GTec.Procurix.Web/wwwroot/js/gtec-sidebar-navigation-hold.js
2. Documentation/658_R06_SidebarHoldOpenLogicFix_20261012.md
3. CHANGELOG.md

ChangedFiles另外包含VERSION原值658，使用Repository-relative path，不Flatten。
R05文件保留為歷史交付記錄；Sidebar最新行為以R06文件為準。

## 正式交付

658_R06_Test.Procurix_SidebarHoldOpenLogicFix_20261012.zip

658_R06_Test.Procurix_SidebarHoldOpenLogicFix_ChangedFiles_20261012.zip

完整包保留統一Baseline內容；兩包主名稱一致，ChangedFiles只多_ChangedFiles。
本次R06；未開始R07、659或其他模組修改。
