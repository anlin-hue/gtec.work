# 659 R02 — SOP Support KTUI Upload Block Fix

VERSION：659；Revision：R02；延續659 R01最新成果。

R01錯誤：原生file input加kt-input並非要求的標準上傳區塊。
本版只修批次上傳UI與待提交檔案操作，保留R01後端與Seed。

## Template來源及實際使用方式

- `ThemeReference/metronic-9.5.0/demo1/account/home/settings-plain.html`：
  file-upload、dropzone/dropzone-clickable、dropzone-message、icon/text/title/desc、
  dropzone-browse-btn及file-upload-list/dropzone-previews。
- `ThemeReference/metronic-9.5.0/demo1/account/appearance.html`：確認手動處理上傳選項。
- `GTec.Procurix.Web/wwwroot/assets/js/core.bundle.js`：KTDropzone元件
  `getPreviewTemplate`的dropzone-file-item/icon/content/header/info/name/size/actions/remove結構。
- `GTec.Procurix.Web/wwwroot/assets/css/styles.css`：以上標準元件的既有CSS及dz-drag-hover。
- `GTec.Procurix.Web/Areas/Project/Views/ProjectDocuments/_ProjectDocumentInlineVersionPartial.cshtml`：
  專案成熟的Template DOM配原生input、DataTransfer、表單提交模式。

沒有另外拼造上傳區外框或自訂樣式。檔案列採正式Template class/structure，
額外顯示本版要求的唯讀驗證狀態；不顯示選檔時尚不存在的上傳進度或成功狀態。

KTDropzone wrapper本身會攔截form submit、呼叫processQueue及AJAX，
預設格式/大小亦與SOP既有規則不同。因此本版使用標準Template呈現及既有Project
表單整合模式，設定data-kt-dropzone=false避免auto-init；**沒有建立KTDropzone instance**。
不呼叫processQueue，不新增逐檔API，不啟用Template示例的圖片格式限制。
既有Dropzone vendor保留，未新增或載入額外套件，未修改共用Layout或core.bundle。

## 最終行為

- 點標準Browse Button／上傳區，或拖曳，可追加多檔至本地queue。
- 檔案列表顯示檔名、大小、驗證狀態及Template移除操作。
- 同批重複、超過20檔等無效選擇仍顯示，整批阻擋，不偷偷丟掉其中幾檔。
- 可移除問題檔，再重新驗證；沒有編輯名稱/類型/適用版本的Preview Grid。
- 取消選檔保留既有queue；正式submit前重新同步hidden file input。
- 無檔或驗證失敗時批次建立Disabled；Keyboard操作亦檢查整批有效性。
- 點批次建立只送一次既有multipart POST，包含Files、Parent Token、版本、AntiForgery。
- 送出期間鎖定選檔/移除/再次submit。選檔或拖曳本身不Upload、不呼叫取號。
- 沒有以hidden required file input觸發不可聚焦的原生Validation錯誤。

## 不變項目

R01 Controller、Command Service、重複名稱Server Validation、Parent鎖定、
Serializable/UPDLOCK/HOLDLOCK、SOPS正式Allocate、Audit、Version/Attachment、
Storage Compensation、Seed SQL均逐檔保持。DB/Schema/Migration/Snapshot無異動。
R08 Sidebar與其他模組保持。

Localization：新增Documents.SopBatch.ChooseOrDrop/Browse/Remove，
補齊neutral/zh-TW/en-US；其餘欄位文字沿用R01。
新增CSS：No。Controller修改：No。Service修改：No。SQL修改/執行：No。

## 驗證與交付

只做JS靜態語法、Resources XML/Key、Template DOM比對、R01 bytes及ZIP確認。
未Build／Run／Runtime Test／Deploy。等待使用者Visual Studio驗收，
未宣稱拖曳或上傳已Runtime通過。若R01 Seed SQL已執行，本版沒有新SQL要執行。

- Full：659_R02_Test.Procurix_SopSupportUploadKtuiFix_20261012.zip
- ChangedFiles：659_R02_Test.Procurix_SopSupportUploadKtuiFix_ChangedFiles_20261012.zip
- ChangedFiles含本次View、JS、三份Resources、CHANGELOG、本說明及VERSION659。
  VERSION內容未變，依既定交付規則仍放ZIP root；其他檔案維持Repo-relative path。

完成後停止，不開始R03。
