# 496 供應商探索 Agent 驗收 Scenario

| 編號 | 情境 | 驗收重點 |
|---|---|---|
| S01 | 台灣搜尋正常完成 | 只產生台灣候選，完成後分區、排序、站內通知與 AI Usage 可追溯。 |
| S02 | 開啟海外搜尋 | 台灣優先；海外候選顯示 Badge，不會因家數不足自行啟用海外。 |
| S03 | PDF Parse + 人工修改 | 保存原始 PDF、Parser 原始結果及人工確認結果；Agent 使用人工確認內容。 |
| S04 | Required 不符合 | Candidate 不得進正式推薦。 |
| S05 | Required Pending | Candidate 最多進部分符合／待補資料。 |
| S06 | 外部 Candidate Evidence 不足 | Candidate 進待查證，不以論壇或社群作關鍵證據。 |
| S07 | 公司登記異常 | 解散、撤銷、廢止、停業等狀態不得正式推薦。 |
| S08 | 官方身分查不到 | 統編／登記號留空且不得正式推薦，不得由 AI 猜測。 |
| S09 | Partial Source Failure | 有可用 Candidate 時案件 Completed，顯示部分資料取得失敗。 |
| S10 | Cancel Analyzing | 停止後續 Stage；保留 Candidate、Evidence、Token 與費用，狀態 Cancelled。 |
| S11 | Re-search | Clone Input 與 Confirmed Specs，產生新 AGV 並保留 ParentSearchId。 |
| S12 | Settings 改變 | 已完成 AGV 使用原 Settings Snapshot，不重新評分。 |
| S13 | 相似歷史搜尋 | Create/Edit 顯示本地規則提示，不阻止建立且不呼叫 AI。 |
| S14 | External Candidate 轉正式 Vendor | 進既有 Vendor Create，人工確認後建立並回填 VendorId/VendorCode/ConvertedAt。 |
| S15 | Duplicate Vendor | 按 TaxId、Domain、FullName、ShortName 顯示可能重複，人工確認後直接關聯。 |
| S16 | Vendor 轉正後 Snapshot | Vendor Master 修改後，AGV 名稱、聯絡、Score、Evidence、Spec Match 不變。 |
| S17 | PM 權限 | 透過專案成員 Permission 進入，只能查看自己建立的 AGV，Project Selector 只列有權限專案。 |
| S18 | Procurement / Admin 權限 | 可查看全部 AGV；Sidebar、Dashboard 與 Action 使用相同 Permission。 |
| S19 | Production Default Disabled | 初始 Enabled=false；可查歷史，不可新增、重搜或啟動 Agent。 |
| S20 | Background Resume / Failed | 中斷後依最後持久化 Stage 接續且不重做已保存結果；無法安全續跑則 Failed。 |

## 固定評分驗收

- 六項權重預設為 40 / 20 / 15 / 10 / 10 / 5，執行前加總必須為 100。
- Total Score 與 Specification Score 唯讀，人工只能修改 Decision 與 Note。
- 正式推薦同時要求官方身分已驗證、公開來源足夠、Total Score >= 80、Specification Score >= 70，且所有 Required 都 Matched。
- 同一分區中 Existing Vendor 與 External Candidate 一起依 Total Score DESC 排序。
