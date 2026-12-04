# 578 - Vendor Discovery Tutorial scrollable table and sidebar hierarchy

- 將「供應商探索教學」移入 Site Sidebar「系統完整測試」的子選單，沿用既有 KTUI Accordion / Active 樣式。
- 教學情境 Data Table 改採專案既有 `gtec-datatable-scroll` 水平捲動模式，不再將所有欄位壓縮在可視寬度內。
- Table 設定較大的最小寬度，名稱欄擴至 640px；情境與名稱固定於左側，操作固定於右側，中間欄位可水平捲動。
- Header 維持中文且不換行。
- 名稱欄資訊層級調整：名稱為主資訊；流程步驟使用較小字級並加重；用途／達成效果再縮小，並與流程步驟保留較明顯的垂直間距。
- 無資料庫 Schema 異動，不需執行 SQL。
