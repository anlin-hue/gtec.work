# 659 R04 — Document Center Sidebar Template Fix

VERSION：659；Revision：R04；日期：2026-10-19。
依使用者要求直接讀取並修改現有Work工作樹；目前該工作樹為659 R03，
未取得或宣稱與10/19正式區其他後續修改相同。Full包延續此工作樹。

## 原因與正式參考

`GTec.Procurix.Web/Views/Shared/_Sidebar.cshtml` 文件中心的箭頭class用了
`ms-auto`，而正常「首頁管理」與實際Metronic Template使用
`ms-1 me-[-10px]`；右側位置因而不一致。
四個直接模組入口另外用了kt-menu-icon及Keenicon，未沿用Template次選單結構。

實際來源：`ThemeReference/metronic-9.5.0/demo1/index.html`。
讀取其中Sidebar根Accordion箭頭與Light/Dark Sidebar次選單DOM，直接使用
相同的arrow class及kt-menu-bullet class。bullet是Template標準狀態標記，
不是另加圖示，也沒有留下20px的kt-menu-icon容器。

## 最小修改

1. 文件中心根選單箭頭換成Template相同class，與其他主選單對齊。
2. 收發文管理／公司文件中心／ISO文件管理／電子表單四個直接入口，
   移除其kt-menu-icon + i，改用Template原生bullet結構。
3. 不修改模組內部第二頁Sidebar的其他項目、不新增自訂CSS、margin補丁、JS或套件。

權限、Localization、Active、Route、Parent判斷、Drilldown、程式導覽通知、
R08 Temporary Hold及全部script內容均保持。無Controller/Domain/DB/SQL/Migration/Snapshot異動。

## ChangedFiles

- GTec.Procurix.Web/Views/Shared/_Sidebar.cshtml
- CHANGELOG.md
- Documentation/659_R04_DocumentCenterSidebarTemplateFix_20261019.md
- VERSION（內容仍659，依交付規則包含）

完整包：659_R04_Test.Procurix_DocumentCenterSidebarTemplateFix_20261019.zip

異動包：659_R04_Test.Procurix_DocumentCenterSidebarTemplateFix_ChangedFiles_20261019.zip

## 交付前自我驗收結果

| 項目 | 結果 | 靜態證據／理由 |
|---|---|---|
| Template實際讀取 | PASS | demo1/index.html根箭頭與次選單DOM已比對 |
| 文件中心箭頭class | PASS | 與Template及首頁管理相同 |
| 四入口無圖示 | PASS | 四處icon/i改為Template bullet，各只有一次替換 |
| 無新CSS／JS／套件 | PASS | 異動Diff只有5處DOM替換及文件 |
| Route／權限／Active／Drilldown／Hold不變 | PASS | 還原5處DOM後Sidebar與R03原檔相同，所有script byte相同 |
| Changed Files Diff Review | PASS | 僅Sidebar、CHANGELOG與本文件；VERSION原內容659 |
| 無DB／SQL／Migration／Snapshot變更 | PASS | 其他原檔逐檔比對保持 |
| Full／ChangedFiles內容一致 | PASS | ZIP內同名檔案byte比對、CRC及根VERSION檢查 |
| Build／Run／Runtime／Deploy | N/A | 依既有工作限制不執行，使用者自行驗收 |
| 10/19正式區工作樹一致性 | N/A | 未提供正式區Source，本版只代表使用者授權的現有Work修改，不聲稱已核對部署來源 |

靜態驗收不代表已驗證實際瀏覽器畫面。完成後停止。
