# 操作文件維護說明

## 目錄

- `basic/index.md`：系統基本操作
- `projects/index.md`：專案管理
- `documents/index.md`：公司文件中心
- `iso/index.md`：ISO 文件管理
- `assets/index.md`：資產管理

## 標題與頁內目錄

頁內導覽會讀取二級與三級標題。為避免修改中文標題後連結位置改變，請保留明確 ID：

```markdown
## 新增專案 {#projects-create}
### 欄位說明 {#projects-create-fields}
```

## 截圖 Placeholder

使用下列 Shortcode：

```markdown
{{screenshot:projects-create-01|新增專案入口}}
```

實際圖片放置位置：

```text
wwwroot/images/operation-manuals/projects/projects-create-01.webp
```

圖片不存在時，頁面自動顯示 1920 × 1080、16:9 Placeholder；加入同名 WebP 後會自動顯示實際圖片。

## 支援格式

- 二級、三級標題
- 一般段落
- 項目清單與編號清單
- 粗體
- 行內程式碼
- 內部及外部連結
- 引用提示
- 程式碼區塊
- Screenshot Shortcode

## 全文搜尋

操作文件會自動建立章節級搜尋索引，搜尋範圍包含：

- 系統名稱
- 二級與三級標題
- 操作步驟與注意事項
- 連結顯示文字
- 操作畫面說明文字

Markdown 檔案修改後，系統會依檔案更新時間自動重新建立索引，不需新增資料表或手動執行同步作業。
