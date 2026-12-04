# 662 R05 T-SQL verification

PASS: GTec.Infrastructure/Sql/662_R05_ProductSkuPhoto.sql executed twice on the isolated SQL Server database TestProcurixDb_R05. SQL Server accepted actual syntax and object/index/trigger definitions; the second run preserved the objects and fixture data.

Reviewed: prd.ProductSkuPhoto; bigint identity key; SKU and FileMaster FK constraints (no cascade); nullable fixed PhotoType check; caption length; audit fields consistent with product convention; rowversion; read/file-FK indexes; filtered unique active-primary index; transactional TRY/CATCH with XACT_ABORT and rollback; existing-object/constraint/index guards. The trigger serializes affected SKU parents using UPDLOCK/HOLDLOCK and rejects multi-row writes exceeding five active photos. DB guards complement the service's metadata validation and protect concurrent writers; no Photo CRUD API is added.

Executed rejection tests: duplicate active primary fails; inserting three additional active rows into a SKU with three active rows fails; the failed statement leaves the original three rows intact. Inactive primary falls back to the first active photo ordered by SortOrder/Id. Tests use only synthetic metadata.

No Production seed, real photo seed, EF Migration, Snapshot update or modification of previous SQL scripts. Future rollout requires the schema script before R05 application startup; no deployment was executed.

## Continuation confirmation

Read-only catalog inspection confirmed both ProductSku/FileMaster FKs, the filtered unique active-primary index, read/FileMaster indexes, rowversion schema and enabled active-limit trigger in TestProcurixDb_R05. The already-passed apply-twice/rollback tests were retained rather than rerun. Local Identity/role data was provisioned separately through normal Identity services; no local account or role assignment was added to formal R05 SQL.
