-- 657 Fix01: AI provider defaults. Baseline 657 SQLFIX. No migrations.
-- Seed only missing keys; preserve every existing administrator value.
-- Models/prices use the supplied baseline, not a live provider API validation.
SET NOCOUNT ON;
SET XACT_ABORT ON;
BEGIN TRY
 BEGIN TRANSACTION;
 IF OBJECT_ID(N'cfg.SystemSetting',N'U') IS NULL
  THROW 51657,'657 Fix01 prerequisite missing: cfg.SystemSetting.',1;
 IF COL_LENGTH(N'cfg.SystemSetting',N'Id') IS NULL THROW 51657,'657 Fix01 required column missing: Id.',1;
 IF COL_LENGTH(N'cfg.SystemSetting',N'SettingGroup') IS NULL THROW 51657,'657 Fix01 required column missing: SettingGroup.',1;
 IF COL_LENGTH(N'cfg.SystemSetting',N'SettingKey') IS NULL THROW 51657,'657 Fix01 required column missing: SettingKey.',1;
 IF COL_LENGTH(N'cfg.SystemSetting',N'SettingName') IS NULL THROW 51657,'657 Fix01 required column missing: SettingName.',1;
 IF COL_LENGTH(N'cfg.SystemSetting',N'SettingValue') IS NULL THROW 51657,'657 Fix01 required column missing: SettingValue.',1;
 IF COL_LENGTH(N'cfg.SystemSetting',N'ValueType') IS NULL THROW 51657,'657 Fix01 required column missing: ValueType.',1;
 IF COL_LENGTH(N'cfg.SystemSetting',N'Description') IS NULL THROW 51657,'657 Fix01 required column missing: Description.',1;
 IF COL_LENGTH(N'cfg.SystemSetting',N'IsEncrypted') IS NULL THROW 51657,'657 Fix01 required column missing: IsEncrypted.',1;
 IF COL_LENGTH(N'cfg.SystemSetting',N'IsSystem') IS NULL THROW 51657,'657 Fix01 required column missing: IsSystem.',1;
 IF COL_LENGTH(N'cfg.SystemSetting',N'IsEditable') IS NULL THROW 51657,'657 Fix01 required column missing: IsEditable.',1;
 IF COL_LENGTH(N'cfg.SystemSetting',N'SortOrder') IS NULL THROW 51657,'657 Fix01 required column missing: SortOrder.',1;
 IF COL_LENGTH(N'cfg.SystemSetting',N'CreatedAt') IS NULL THROW 51657,'657 Fix01 required column missing: CreatedAt.',1;
 IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'cfg.SystemSetting') AND name=N'Id' AND TYPE_NAME(system_type_id)=N'int' AND is_identity=1)
  THROW 51657,'657 Fix01 SystemSetting.Id identity definition differs.',1;
 -- Existing databases need not have a single-column unique SettingKey index.
 -- Match the runtime resolver: serialize missing-key seeds with the same
 -- transaction-owned application lock and retain UPDLOCK/HOLDLOCK below.
 -- Do not change existing index definitions or administrator settings.
 DECLARE @lockResult int;
 EXEC @lockResult=sys.sp_getapplock @Resource=N'GTec.AIProvider.DefaultSeed',@LockMode=N'Exclusive',@LockOwner=N'Transaction',@LockTimeout=15000;
 IF @lockResult<0 THROW 51657,'657 Fix01 AI provider seed lock unavailable.',1;
 IF NOT EXISTS(SELECT 1 FROM cfg.SystemSetting WITH(UPDLOCK,HOLDLOCK) WHERE SettingKey=N'AIProvider.DEEPSEEK')
  INSERT cfg.SystemSetting(SettingGroup,SettingKey,SettingName,SettingValue,ValueType,Description,IsEncrypted,IsSystem,IsEditable,SortOrder,CreatedAt)
  VALUES(N'AIProvider',N'AIProvider.DEEPSEEK',N'AI Provider - DeepSeek',N'{"code":"DEEPSEEK","name":"DeepSeek","model":"deepseek-v4-flash","baseUrl":"https://api.deepseek.com","enabled":true,"isDefault":true,"priority":10,"supportsVision":false,"supportsWebSearch":true,"supportsStructuredOutput":true,"timeoutSeconds":90,"inputCostPerMillionUsd":0.44,"cachedInputCostPerMillionUsd":0.014,"outputCostPerMillionUsd":1.32,"apiKeySettingPath":"DeepSeek:ApiKey","apiKeyEnvironmentVariable":"DEEPSEEK_API_KEY","remark":"657 Fix01; API keys are not stored in DB."}',N'Json',N'657 Fix01; API keys remain outside the database.',0,1,1,10,SYSUTCDATETIME());
 IF NOT EXISTS(SELECT 1 FROM cfg.SystemSetting WITH(UPDLOCK,HOLDLOCK) WHERE SettingKey=N'AIProvider.OPENAI')
  INSERT cfg.SystemSetting(SettingGroup,SettingKey,SettingName,SettingValue,ValueType,Description,IsEncrypted,IsSystem,IsEditable,SortOrder,CreatedAt)
  VALUES(N'AIProvider',N'AIProvider.OPENAI',N'AI Provider - OpenAI / ChatGPT',N'{"code":"OPENAI","name":"OpenAI / ChatGPT","model":"gpt-5.6-terra","baseUrl":"https://api.openai.com/v1","enabled":true,"isDefault":false,"priority":20,"supportsVision":true,"supportsWebSearch":true,"supportsStructuredOutput":true,"timeoutSeconds":90,"inputCostPerMillionUsd":2,"cachedInputCostPerMillionUsd":0.2,"outputCostPerMillionUsd":12,"apiKeySettingPath":"OpenAI:ApiKey","apiKeyEnvironmentVariable":"OPENAI_API_KEY","remark":"657 Fix01; prices must match the configured model."}',N'Json',N'657 Fix01; API keys remain outside the database.',0,1,1,20,SYSUTCDATETIME());
 IF NOT EXISTS(SELECT 1 FROM cfg.SystemSetting WITH(UPDLOCK,HOLDLOCK) WHERE SettingKey=N'AIProvider.GEMINI')
  INSERT cfg.SystemSetting(SettingGroup,SettingKey,SettingName,SettingValue,ValueType,Description,IsEncrypted,IsSystem,IsEditable,SortOrder,CreatedAt)
  VALUES(N'AIProvider',N'AIProvider.GEMINI',N'AI Provider - Gemini',N'{"code":"GEMINI","name":"Gemini","model":"gemini-3.5-flash","baseUrl":"https://generativelanguage.googleapis.com/v1beta","enabled":true,"isDefault":false,"priority":30,"supportsVision":true,"supportsWebSearch":true,"supportsStructuredOutput":true,"timeoutSeconds":90,"inputCostPerMillionUsd":1.5,"cachedInputCostPerMillionUsd":null,"outputCostPerMillionUsd":9,"apiKeySettingPath":"Gemini:ApiKey","apiKeyEnvironmentVariable":"GEMINI_API_KEY","remark":"657 Fix01; API keys are not stored in DB."}',N'Json',N'657 Fix01; API keys remain outside the database.',0,1,1,30,SYSUTCDATETIME());
 -- No Testing permission seed: SYSTEM_ADMINISTRATOR remains the sole testing role.
 COMMIT TRANSACTION;
END TRY
BEGIN CATCH
 IF XACT_STATE()<>0 ROLLBACK TRANSACTION;
 THROW;
END CATCH;
