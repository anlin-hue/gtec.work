# 659 R03 — SOP Support ISO Child Row UI Fix

VERSION：659。Revision：R03。唯一來源：最新659 R02工作樹。

使用者截圖已確認SOPS-001/002/003存在且能展開，這次修正是呈現方式。
R01/R02採展開區內嵌第二張Table，未充分沿用指定ISO同表Child Row。

## 參考來源

`GTec.Procurix.Web/Areas/Iso/Views/Documents/Index.cshtml`：
RelatedForms的hidden bg-muted/20子列、箭頭縮排、文件名稱、版本/狀態Badge、
與主列相同欄位及三點操作。本版不複製ISO獨立Expand欄，仍依原規格整合在編號欄。

## 最終結構

主SOP的一個Parent tr下面直接接每份配套的Child tr，共用同一個tbody。
沒有Child Card、巢狀Table、Child表頭、colspan展開容器或大塊按鈕空白區。

8欄與Parent对齊：

| 主清單欄位 | Child呈現 |
|---|---|
| 文件編號 | 縮排箭頭＋SOPS編號，連到既有Details |
| 文件名稱 | 文件名稱；下方小字顯示該配套自身的適用SOP版本 |
| 類型 | SOP配套文件Badge |
| 分類 | 配套類型，例如其他／一般配套文件 |
| 目前版本 | 配套自身版本Badge |
| 發布日期 | 配套CurrentPublishDate |
| 狀態 | 沿用在地化狀態Badge |
| 操作 | 既有三點View/Edit/Versions/Download/Archive及Parent批次上傳 |

Name/Code Link、Download與各操作仍沿用既有Permission/Access/ManagementScope。
批次上傳入口保留主SOP三點，Child三點也提供；不再需要空白高度的獨立按鈕列。
無配套不產生Expand或空Child Area。

展開JS使用原data-internal-document-child-row，沒有第二套狀態機。
原expandSop返回後自動展開/定位保留。Keyword/Filter/Sort/Paging/PageSize不變。
Child查詢只補投影CurrentPublishDate，仍為一次父Id集合查詢，無逐筆查詢。
配套Type/Applicable Version不使用父SOP版本覆蓋。

## 修改清單

- GTec.Procurix.Web/Areas/Documents/Views/Documents/Index.cshtml
- GTec.Procurix.Web/Areas/Documents/Views/Documents/_SopSupportChildList.cshtml
- GTec.Infrastructure/Services/Documents/InternalDocumentService.SopSupport.cs（只補日期投影）
- CHANGELOG.md
- Documentation/659_R03_SopSupportIsoChildRowFix_20261012.md
- VERSION（內容仍659，依交付規則包含）

無新增CSS、Localization Key、套件或Controller。
R02標準上傳區、服務、Sequence/Transaction、Storage補償保持。
無DB/Schema/SQL/Migration/Snapshot異動，無新SQL需執行。

只做靜態DOM欄數/語意/Query/異動範圍及ZIP比對。
未Build／Run／Runtime Test／Deploy／執行SQL。
實際畫面與功能待使用者Visual Studio驗收，不宣稱已Runtime測試。

## 交付

- 659_R03_Test.Procurix_SopSupportIsoChildRowFix_20261012.zip
- 659_R03_Test.Procurix_SopSupportIsoChildRowFix_ChangedFiles_20261012.zip

ChangedFiles保留Repo-relative paths，VERSION659，無Flatten。
完成後停止，不開始R04。
