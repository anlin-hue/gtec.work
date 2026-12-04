# 電子表單模組規劃（2026-08-26）

## 1. 模組定位
「電子表單」是獨立大模組，用來承接不一定經過請購／採購流程的公司內部申請表單。第一階段先建立「一般請款單」，後續可再納入 IT、總務、人事等表單。

## 2. 第一階段選單
- 電子表單
  - 表單總覽
  - 一般請款單

後續建議擴充：
- 我的表單
- 待我處理
- 已完成
- 表單設定（管理者）

## 3. 請款資料分流
### 採購請款
保留既有 `prx.PurchasePaymentRequest`，一定來源於 PO / 到貨驗收。

### 一般請款
新增 `frm.PaymentRequest` + `frm.PaymentRequestItem`，不需要 PR、採購案件、PO 或到貨單。

兩者資料表分離，避免既有採購流程大量 Nullable 與分支判斷；但使用相同 PAY 單號規則與未來相同 A4 請款單版型。

## 4. PAY 編號規則
統一：`PAY-yyMMdd-SSS`。

採購請款與一般請款共用 `com.DailyNumberingSequence`，以 `(DocType, SequenceDate)` 唯一，避免兩張請款表產生相同 PAY 編號。

例如：
- 採購請款：PAY-260826-001
- 一般請款：PAY-260826-002
- 採購請款：PAY-260826-003

## 5. 一般請款流程
第一階段沿用既有紙本流程：
`草稿 → 待紙本簽核 → 簽核完成／已送財務 → 財務已付款`

未來可在不改 RequestNo 與主表架構下，加入電子簽核節點、退回、作廢與簽核歷程。

## 6. 一般請款欄位
Header：
- RequestNo
- RequestType = GENERAL
- DepartmentProjectCode（專案編號或成本中心）
- VendorId（預留，可空）
- PaymentTarget
- RequestDate
- CurrencyCode
- Amount
- Status
- Remark
- Created/Updated audit fields

Item：
- LineNo
- Description
- Spec
- Unit
- Quantity
- UnitPrice
- Amount
- Remark

## 7. 後續階段
1. 公司／角色切換帶入 `CompanyId`，與請購單申請公司規則統一。
2. 支付對象 Picker：供應商／員工／其他受款對象。
3. 專案／成本中心 Picker，不允許自由輸入錯誤代碼。
4. 一般請款套用目前 A4 SVG 請款單，與採購請款共用列印元件。
5. 建立附件、簽核歷程、付款日期／付款人／付款備註。
6. 建立電子表單權限：View / Create / Process / Finance / Admin。
7. PWA「我的表單／待我處理」。
