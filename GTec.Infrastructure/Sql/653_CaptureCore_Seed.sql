-- 653 standalone codes / permissions. Rerunnable, inserts missing rows only.
-- Permissions are NOT auto-granted to ordinary roles. Configure the existing role matrix explicitly.
SET NOCOUNT ON;
SET XACT_ABORT ON;
IF @@TRANCOUNT <> 0 THROW 51653, 'Run Capture seed outside an existing transaction.', 1;
BEGIN TRY
 BEGIN TRANSACTION;
 DECLARE @seedLock int;
 EXEC @seedLock=sys.sp_getapplock @Resource=N'GTec.Inventory.Capture.653.Seed',@LockMode=N'Exclusive',@LockOwner=N'Transaction',@LockTimeout=30000;
 IF @seedLock<0 THROW 51653,'Cannot acquire capture seed lock.',1;
 IF OBJECT_ID(N'auth.Permission',N'U') IS NULL OR OBJECT_ID(N'cmn.CodeListTranslation',N'U') IS NULL THROW 51653,'652 permission/localization prerequisites missing.',1;
 DECLARE @codes TABLE(CodeType nvarchar(50),Code nvarchar(50),NameZh nvarchar(100),NameEn nvarchar(100),SortOrder int);
 INSERT @codes VALUES
 (N'INV_CAPTURE_SESSION_STATUS',N'Collecting',N'採集中',N'Collecting',10),
 (N'INV_CAPTURE_SESSION_STATUS',N'PendingReview',N'待整理',N'Pending review',20),
 (N'INV_CAPTURE_SESSION_STATUS',N'Reviewing',N'整理中',N'Reviewing',30),
 (N'INV_CAPTURE_SESSION_STATUS',N'Completed',N'已完成',N'Completed',40),
 (N'INV_CAPTURE_SESSION_STATUS',N'Archived',N'已封存',N'Archived',50),
 (N'INV_CAPTURE_DRAFT_STATUS',N'Draft',N'草稿',N'Draft',10),
 (N'INV_CAPTURE_DRAFT_STATUS',N'AiProcessing',N'AI 處理中',N'AI processing',20),
 (N'INV_CAPTURE_DRAFT_STATUS',N'AiCompleted',N'AI 處理完成',N'AI completed',30),
 (N'INV_CAPTURE_DRAFT_STATUS',N'PendingReview',N'待整理',N'Pending review',40),
 (N'INV_CAPTURE_DRAFT_STATUS',N'Reviewed',N'已確認',N'Reviewed',50),
 (N'INV_CAPTURE_DRAFT_STATUS',N'Excluded',N'已排除',N'Excluded',60),
 (N'INV_CAPTURE_DRAFT_STATUS',N'Converted',N'已轉正式入庫',N'Converted',70),
 (N'INV_CAPTURE_DRAFT_STATUS',N'Deleted',N'已刪除',N'Deleted',80),
 (N'INV_CAPTURE_SOURCE',N'PwaPhoto',N'PWA 拍照採集',N'PWA photo capture',10),
 (N'INV_CAPTURE_SOURCE',N'PwaDirectReceive',N'PWA 直接入庫',N'PWA direct receive',20),
 (N'INV_CAPTURE_SOURCE',N'OfficePhotoUpload',N'辦公室照片上傳',N'Office photo upload',30),
 (N'INV_CAPTURE_SOURCE',N'HandwrittenAiImport',N'手寫表格 AI 匯入',N'Handwritten AI import',40),
 (N'INV_CAPTURE_LOCATION_SOURCE',N'FormalLocation',N'正式儲位',N'Formal location',10),
 (N'INV_CAPTURE_LOCATION_SOURCE',N'LocationCard',N'位置卡',N'Location card',20),
 (N'INV_CAPTURE_LOCATION_SOURCE',N'Note',N'位置說明',N'Location note',30),
 (N'INV_CAPTURE_LOCATION_SOURCE',N'None',N'尚未指定',N'Unspecified',40),
 (N'INV_CAPTURE_PHOTO_TYPE',N'ItemPhoto',N'物料照片',N'Item photo',10),
 (N'INV_CAPTURE_PHOTO_TYPE',N'LocationCard',N'位置卡照片',N'Location card photo',20),
 (N'INV_CAPTURE_PHOTO_TYPE',N'HandwrittenForm',N'手寫表格',N'Handwritten form',30),
 (N'INV_CAPTURE_PHOTO_TYPE',N'Other',N'其他附件',N'Other attachment',40);
 INSERT cmn.CodeList(CodeType,CodeGroup,Code,Name,Description,SortOrder,IsActive,CreatedDate)
 SELECT c.CodeType,N'INVENTORY',c.Code,c.NameZh,NULL,c.SortOrder,1,SYSUTCDATETIME() FROM @codes c
 WHERE NOT EXISTS(SELECT 1 FROM cmn.CodeList x WITH(UPDLOCK,HOLDLOCK) WHERE x.CodeType=c.CodeType AND x.Code=c.Code);
 INSERT cmn.CodeListTranslation(CodeListId,Culture,Name,CreatedAt)
 SELECT x.Id,t.Culture,t.Name,SYSUTCDATETIME() FROM @codes c JOIN cmn.CodeList x ON x.CodeType=c.CodeType AND x.Code=c.Code
 CROSS APPLY(VALUES(N'zh-TW',c.NameZh),(N'en-US',c.NameEn))t(Culture,Name)
 WHERE NOT EXISTS(SELECT 1 FROM cmn.CodeListTranslation z WITH(UPDLOCK,HOLDLOCK) WHERE z.CodeListId=x.Id AND z.Culture=t.Culture);
 DECLARE @permissions TABLE(Code nvarchar(100),Name nvarchar(100),SortOrder int);
 INSERT @permissions VALUES
 (N'Inventory.Capture.Use',N'使用倉儲採集',6530),
 (N'Inventory.Capture.ManageAll',N'管理全部採集作業',6531),
 (N'Inventory.Capture.DirectReceive',N'採集直接入庫',6532),
 (N'Inventory.Capture.AiSingle',N'單筆採集 AI',6533),
 (N'Inventory.Capture.AiBatch',N'批次採集 AI',6534),
 (N'Inventory.Capture.AiLog',N'檢視採集 AI 紀錄',6535),
 (N'Inventory.Capture.Review',N'整理與確認採集',6536),
 (N'Inventory.Capture.Convert',N'轉正式入庫',6537),
 (N'Inventory.Capture.Restore',N'恢復採集／重新開啟',6538),
 (N'Inventory.Capture.Admin',N'採集系統管理',6539);
 INSERT auth.Permission(ModuleCode,PermissionCode,PermissionName,Description,SortOrder,IsSystemPermission,IsActive,CreatedAt)
 SELECT N'INVENTORY',p.Code,p.Name,N'653 Capture Core; display key: Capture.Permission.'+SUBSTRING(p.Code,LEN(N'Inventory.Capture.')+1,100),p.SortOrder,1,1,SYSUTCDATETIME()
 FROM @permissions p WHERE NOT EXISTS(SELECT 1 FROM auth.Permission x WITH(UPDLOCK,HOLDLOCK) WHERE x.PermissionCode=p.Code);
 COMMIT;
END TRY
BEGIN CATCH
 IF XACT_STATE()<>0 ROLLBACK;
 THROW;
END CATCH;
