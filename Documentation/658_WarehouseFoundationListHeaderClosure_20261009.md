# 658 Warehouse Foundation List Header Closure

2026-10-09；VERSION=658。

直接延續上一輪 **Warehouse Foundation UI Closure Fix** 最新 `stock-ui-work`。未重新解壓或套用舊 Baseline。只補三個管理 List 的 Table Header Title 與必要對齊修正。

## 最終結構

| 管理頁 | 左側 DataTable Title | 右側既有 Controls |
| --- | --- | --- |
| Warehouse | 倉庫清單 | Keyword Search，Enter 查詢，無 Filter／Search Button |
| Location | 儲位清單 | Keyword Search＋Filter Icon；原 Warehouse／LocationType／Status Accordion、Clear／Apply 不變 |
| Bin | 箱子清單 | Include Retired KTUI Switch＋BIN- 數字 Input Addon；無 Filter／Accordion／Search Button |

Title 使用同一標準 DOM：

```html
<div class="kt-card-heading">
    <h3 class="kt-card-title">Localized List Title</h3>
</div>
```

Foundation/Index 的 Warehouse／Location 分支，以及 WarehouseBins/Index，將此 Heading 加入既有 kt-card-header 左側。Controls 保留原 ms-auto，Desktop 維持左標題／右操作；保留原 flex-wrap／gap-2／Bin Form flex-wrap，小尺寸可依既有 Pattern 換行，Input Addon 內部 DOM 不變。

## 垂直對齊／Spacing

`Views/Shared/_Layout.cshtml` 的 `.gtec-datatable-card-header` 明訂 `align-items: flex-start !important`，會覆蓋 KTUI 的原生置中。三頁 Header 只移除此輔助 Class，保留 `kt-card-header py-7 px-7 flex-wrap gap-2`（Location 另保留原 Accordion Class／Active 狀態），使用 assets/css/styles.css 的 `.kt-card-header { align-items: center; }`。

原 py-7／px-7 不變，沒有新增 mt／mb／padding、固定高度或自訂 Header CSS。Page Tab／外層 Grid Gap 完全不變。Location 的 Accordion 仍在同一 Header 節點內，不重做結構或功能。

## 實際成熟 View 參考

- `GTec.Procurix.Web/Areas/Inventory/Views/OpeningBalances/Index.cshtml`：kt-card-heading 包含 kt-card-title；右側 GET Search Form 使用 ms-auto，Filter Icon 位於右側。
- `GTec.Procurix.Web/Areas/Masters/Views/Vendors/Index.cshtml`：Header 左 Heading／Title，右 Search 與 Filter；原正式 KTUI Card Header、wrap 結構。
- `GTec.Procurix.Web/Areas/AgentTools/Views/VendorDiscovery/Index.cshtml`：Header Title 與右側 Search／Filter Pattern。
- `GTec.Procurix.Web/wwwroot/assets/css/styles.css`：KTUI 原生 Header flex-wrap／align-items:center、kt-card-title 字體樣式。
- `GTec.Procurix.Web/Views/Shared/_Layout.cshtml`：確認共用 gtec helper 的頂端對齊與原 padding，未修改此檔。

未套用 Stock Lookup 不重複顯示類型的例外規則；本次只處理三個管理清單，Stock Lookup 不變。

## Localization

搜尋既有 Resources，未找到對應清單名稱，因此新增以下 Keys；View 僅使用 InventoryText，沒有硬編碼中文。

| Key | neutral／zh-TW | en-US |
| --- | --- | --- |
| Management.WarehouseList | 倉庫清單 | Warehouse List |
| Management.LocationList | 儲位清單 | Location List |
| Management.BinList | 箱子清單 | Bin List |

## 修改檔案（7 個）

1. GTec.Procurix.Web/Areas/Inventory/Views/Foundation/Index.cshtml
2. GTec.Procurix.Web/Areas/Inventory/Views/WarehouseBins/Index.cshtml
3. GTec.Procurix.Web/Resources/Inventory/InventoryResource.resx
4. GTec.Procurix.Web/Resources/Inventory/InventoryResource.zh-TW.resx
5. GTec.Procurix.Web/Resources/Inventory/InventoryResource.en-US.resx
6. CHANGELOG.md
7. Documentation/658_WarehouseFoundationListHeaderClosure_20261009.md（新增）

ChangedFiles 另包含未改動的 VERSION=658。保持 Repository-relative Path，不 Flatten。

## 靜態確認

1. Warehouse Header 左側為倉庫清單。
2. Location Header 左側為儲位清單。
3. Bin Header 左側為箱子清單。
4. 三者皆使用 kt-card-heading／kt-card-title。
5. Warehouse Search 原表單、欄位、Enter 行為不變。
6. Location Search／Filter／Clear／Apply 原樣保留。
7. Bin Switch／Input Addon 原樣保留。
8. 無新增 Search Button。
9. 無新增 Bin Filter。
10. Sort Header／Controller／Query 不變。
11. Paging／QueryString 不變。
12. Footer 不變。
13. Common.Empty 不變。
14. Page Tab spacing 不變。
15. Breadcrumb 不變。
16. Create Button 不變。
17. 無新增／修改 CSS（含 inline CSS）。
18. 無新增 UI Framework。
19. VERSION=658。

View 去掉本次新增 Heading 和必要 helper Class 移除後，與修改前來源相同；Resource XML 可解析且既有 Key／Value 不變。Controller、ViewModel、Service、JS、Domain、DB Schema／Seed、SQL、Migration／Snapshot 均未修改。沒有發現阻擋本次交付的靜態問題。

**未 Build、Run、Runtime Test、測試、部署或執行 SQL。** 實際 C#／Razor 編譯與 Responsive 呈現由使用者 Visual Studio 驗收，不宣稱執行結果已驗證。

## 交付

- 658Test.Procurix_WarehouseFoundationListHeaderClosure_FromLatestWork_20261009.zip
- 658Test.Procurix_WarehouseFoundationListHeaderClosure_ChangedFiles_FromLatestWork_20261009.zip

主名稱完全相同，只差 _ChangedFiles。完整包為目前約 34MB 的完整累積成果，保留 ThemeReference／vendors／media、全部必要程式與既有 TSQL／Migration／Snapshot，不產生 Discussion Baseline。不包含 git／vs／bin／obj／Runtime Cache，不做 Repository Cleanup。

完成後停止，待使用者 Visual Studio 驗收。
