# AuditCoverage

Batch0002 / E003。SQL無修改；資料庫預期INSERT29不變。

| 異動 | 既有應用契約 | 本批DB Audit | Execution Audit |
|---|---|---|---|
| Vendor新增1 | VendorService.CreateAsync第247～295行：Normalize／unique／SaveChanges；無Audit呼叫 | 不新增額外DB事件 | 完整新Vendor row、實際Id、統編、NULL VendorCode、Actor、Execution及SQL02 hash |
| ProductAttribute新增4 | 專用主檔Create Audit呼叫未找到；DbContext SaveChanges只做Inventory guard，沒有全域自動Audit | 不推定額外必寫事件 | 四筆完整Attribute row與自然鍵/UnitId，SQL02來源 |
| CategoryAttribute新增5 | 同上，分類關聯實際為複合PK；未找到既有Create Audit契約 | 不推定額外必寫事件 | 五筆完整複合key row、flag/sort，SQL02來源 |
| Product新增1 | ProductsController.Create第374行呼叫Crud.AuditAsync(Create,Product) | Create/Product 1 | Product row及兩Profile row分別記錄 |
| SKU新增1 | ProductSkuCrudService.SkuCreate.cs第70行Create/ProductSku | Create/ProductSku 1 | SKU實際Id/code、Default與FK完整row |
| AttributeValue新增5 | ProductSkuCrudService.cs第141行AttributeAdd/ProductSku | AttributeAdd/ProductSku 5 | 五筆完整typed values及AttributeId、ProductId、SkuId |
| Vendor/SKU新增1 | CrudService第266行VendorAdd/ProductSku | VendorAdd/ProductSku 1 | 關聯Id、兩端FK、單位與NULL價格完整row |
| Profiles與Typed | 依既有Create流程所屬資料，未定義本批額外獨立DB Audit事件 | 由對應Product/SKU Create事件覆蓋 | 兩Profile與Typed row逐筆完整保存 |

合計DB Audit8；Execution Audit逐筆涵蓋全部29個INSERT，其中必要主檔10筆。ExecutionAudit.json在交易前保存UNCOMMITTED候選，僅獨立讀回成功後才將confirmed rows寫入Changes.csv/After。UNKNOWN的候選標示未確認，不當成After。

AuditLogService.AddPendingAsync第47～74行確認Action/TargetType必填；ActorUserId、ActorUserName、Summary、ChangedFieldsJson等為可空。既有UI由應用UserId歸因；本批使用已綁定Windows執行身份寫ActorUserName，ActorUserId不假造。SQL事件有TargetId、OccurredAt、NewValuesJson及DataJson BatchId/ExecutionId，提交前由共用Runner逐筆驗證事件分布、Actor及Execution。ChangedFieldsJson不是本批新增必要DB要求；其完整Before/After由Execution Audit提供。這是事件覆蓋與批次追溯的核對，不聲稱SQL payload與UI逐byte相同。

實測：完整鏈路Audit8筆，Execution29筆，其中Vendor/Attribute/CategoryAttribute10筆；CSV全29筆均與獨立SELECT After一致。Rollback後Audit0及全部資料row不變；UNKNOWN後觀察到8筆隔離Audit且重送被fence拒絕。

來源原檔與SHA：AuditSources/Hashes.json及對應.cs檔；原始應用程式完全未修改。
