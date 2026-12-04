# 653 未執行驗證說明

依本版指令未執行：Build、C#／Razor 編譯、單元／整合測試、瀏覽器／PWA／手機測試、SQL／Migration／Seed 執行、Storage／AI API 呼叫、部署。

已做的靜態檢查：652 Baseline 逐檔比對、相關 Core／既有正式入庫邊界與授權原始碼檢查、XML resource key／csproj 解析、JavaScript 語法解析、ZIP 相對路徑／VERSION／完整差異比對。這些不是執行測試，不能取代編譯及資料庫／併發實際驗證。

已知架構限制：652 歷史 EF Snapshot 不涵蓋完整 runtime model，653 只加入 scoped metadata，不修復全庫 pending-model 差異。正式區使用 653 scoped Production SQL；未宣稱 EF database update 可直接重播歷史 Migration。後續完整 Snapshot 重整需另行授權及編譯。

新 Session 的第一次建立／準備需要網路；本版沿用已準備作業的離線照片佇列，不增加新離線 Session 同步协议。一般角色需在既有矩陣配置 Inventory.Capture.Use，未自動擴權。
