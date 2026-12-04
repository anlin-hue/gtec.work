# 660 R14｜TemporaryExpanded 跨頁保留修復

2026/10/30（台灣）。VERSION 維持660。

## Baseline／修改範圍

沿用存在的最新R13工作樹 r13-work，未重新解壓、重建或退回舊版。
R13 Full ZIP SHA-256：27f93544e6073afc4f715eed6d3dc815eb10fa1cefd358eb2e37e8ec65c8bf8e。
正式程式只修改 `GTec.Procurix.Web/wwwroot/js/gtec-sidebar-navigation-hold.js`；其餘3368個R13檔案逐位元相同。
沒有修改Razor、Layout、CSS、CRUD、API、Controller、Service、Domain、DB或Package；沒有新增Test Project、DOM Fixture、Browser Automation或驗證Adapter，也未執行R13舊fixture。

## 修正原因及行為

R13在初始化立即clearPending，且第二層連結click也clearPending，所以temporary只留在單頁記憶體。R14將已進入第二層的hold保存在原sessionStorage鍵 `gtec.sidebar.navigationHold`，值為 `TemporaryExpanded`。

- 第一層關閉首次進入第二層，仍沿用原目的URL辨識入口；確認第二層後轉為temporary session。
- 已是TemporaryExpanded時不重寫session值；第二層Action／GET Reload／正常URL導覽載入時繼續恢復，不consume、不重建。
- 移除第二層普通連結click清除hold的handler；不攔截正常連結導覽。
- 還原temporary時armed=true：跨頁後滑鼠可能已在Sidebar內，不應等待新的mouseenter，真正mouseleave就能結束。
- mouseleave沿用release(true)：清除session、收合；不寫入Pinned。
- Pin／Collapsed的toggle處理與R13逐字相同，仍優先於temporary；明確偏好清除stale temporary。保留R13既有Toggle語意：temporary時按Toggle固定，再按Toggle收合，不新增控制項。
- 返回第一層、無第二層的頁面或Mobile不保留Desktop temporary hold；第一層Toggle不寫入第二層偏好。

## 驗證範圍

只執行node --check、必要Static Verification、一次正式Web/Razor Build、Changed Files Diff Review。
Build命令：dotnet build Web.csproj --no-restore -m:1 -p:BuildInParallel=false -p:RazorCompileOnBuild=true --nologo。
本輪增量Build：0 Errors、0 Warnings，Build succeeded；使用既有R13套件與建置輸出，沒有再次restore或更新套件。
靜態檢查21 PASS、0 FAIL；逐項原始碼／Diff核對，並非執行互動情境測試。

## 交付前自我驗收

| 項目 | 結果 | 證據／範圍 |
|---|---|---|
| 情境1：TemporaryExpanded跨第二層Action換頁保留 | PASS | 靜態：持續session標記，載入恢復，不consume |
| 情境2：跨A/B/C頁面保持同一temporary session | PASS | 靜態：已有標記不重寫，第二層導覽不清除 |
| 情境3：跨頁後真正mouseleave才收合清除 | PASS | 靜態：armed還原，release(true)清session，不寫永久偏好 |
| 情境4：跨頁後Pin覆蓋temporary | PASS | 靜態：R13 pre-toggle固定與release保持原樣 |
| 情境5：明確Collapse覆蓋temporary | PASS | 靜態：R13 toggled保存Collapsed並release，後續載入偏好優先 |
| Navigation不consume temporary | PASS | 移除初始化consume與普通連結清除handler |
| Pinned跨頁與mouseleave Regression | PASS | 靜態：明確偏好先release，再保持展開 |
| Collapsed跨頁／不被stale temporary打開 Regression | PASS | 靜態：偏好優先，收合並清session |
| 第一層已展開不建立temporary Regression | PASS | 靜態：仍需root且isActive為collapsed且無明確偏好 |
| Mobile／第一層Toggle Regression | PASS | 靜態：Desktop與child guard保留 |
| JS syntax | PASS | node --check |
| Build | PASS | 一次正式增量Build，0 Errors、0 Warnings |
| Static Verification | PASS | 21 PASS、0 FAIL |
| Changed Files Diff Review | PASS | 僅1個JS正式差異，其餘3368檔原樣 |
| Full／ChangedFiles封裝 | PASS | CRC、bytes、根VERSION及GTec專案目錄核對 |
| DB／Migration | N/A | 本次無資料庫異動，無SQL需要執行 |

**實際滑鼠互動由使用者於Test Site進行UAT，尚未宣稱實測PASS。** 上表功能PASS僅指本版授權的靜態驗收範圍；沒有建立或執行模擬瀏覽器。

## 套用

停止網站，套用Full或相對R13的ChangedFiles；重新建置、啟動並重新載入頁面。本版不需執行SQL。
UAT依序核對：第一層收合進第二層→未離開Sidebar連續切換多頁→仍展開→真正移出才收合；另確認Pin與明確收合後跨頁各維持設定。
