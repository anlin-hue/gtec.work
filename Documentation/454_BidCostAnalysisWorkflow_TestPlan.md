# 454 工程投標成本分析版本／紙本簽核測試

1. V01 Draft：預覽 PDF 應有草稿浮水印；成本項目與 BOQ Mapping 可維護。
2. 點「產生紙本簽核版」：產生無浮水印 PDF Snapshot，狀態轉 ReadyForSubmission。
3. ReadyForSubmission 若再儲存表單或單筆成本項目：簽核 Snapshot 失效，狀態退回 Draft。
4. ReadyForSubmission：送出紙本簽核 Modal 確認後轉 Submitted；表單與 Mapping 唯讀。
5. Submitted：核准 Modal 必須上傳有效 PDF；副檔名、MIME 與 `%PDF-` 都驗證；成功後 Approved。
6. Submitted：退回並作廢／作廢皆要求原因，狀態轉 Voided。
7. Voided：版本清單可建立 V02；Approved 不可建立下一版。
8. V02「複製上一版本」：複製成本項目、BOQ Snapshot 與 Mapping，舊 V01 保留。
9. V02「重新執行備標 Agent」：從備標清單開 Agent；分析完成後更新外部招標主檔欄位、建立新版 BOQ / Mapping / 成本分析，VersionSource=AGENT_REANALYSIS。
10. 報價授權單送簽：必須存在 Approved 的工程投標成本分析版本，並鎖定 ReferencedBidCostAnalysisFormId。
11. 報價授權單 Approved 後：工程投標成本分析不可再修改或新增版本。
