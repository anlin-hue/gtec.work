# Targeted Business Verification

Batch 0002 / TEST E002 / SPEC-v0.7.0-0002-02

Authoritative attempt: BusinessAT-10. 34 PASS, 0 FAIL. These are isolated business-schema results, not actual TEST writes. Actual TEST WRITE / real-target COMMIT / actual TEST After: NOT TESTED (not authorized). PREP 28 fixture tests were not rerun.

| Check | Status | Evidence |
|---|---|---|
| ApprovedObjects | PASS | All five actual SQL candidates parse under the dedicated business object allowlist; legacy dbo.PrepItems policy unchanged. |
| UnapprovedObject | PASS | Rejected before opening any write connection |
| PriceObjectDenied | PASS | Rejected before opening any write connection |
| UpdateDenied | PASS | Rejected before opening any write connection |
| TransactionControlDenied | PASS | Rejected before opening any write connection |
| DdlDenied | PASS | Rejected before opening any write connection |
| PinnedTestScope | PASS | Scope validation only, without TEST write: batch/environment/server/database/identity/objects/files/ExpectedChanges. |
| ProductionDenied | PASS | Rejected before opening any write connection |
| WrongTargetDenied | PASS | Rejected before opening any write connection |
| WrongIdentityDenied | PASS | Rejected before opening any write connection |
| MissingApprovalDenied | PASS | Untrusted PRE-APPROVAL document rejected before connection open. |
| Isolation | PASS | Unique LocalDB database; actual TEST receives SELECT only; original business columns, defaults, indexes, checks, foreign keys cloned. |
| SkuName | PASS | Naming.json; original validator with approved five attribute inputs. |
| Step2Rollback | PASS | Rollback2.json; intended failure point reached and all business table counts unchanged. |
| Step3Rollback | PASS | Rollback3.json; intended failure point reached and all business table counts unchanged. |
| PreCommitRollback | PASS | Rollback6.json; intended failure point reached and all business table counts unchanged. |
| SingleTransaction | PASS | Normal.json; same SPID and @@TRANCOUNT=1 at every precommit step. |
| PostCommitSelect | PASS | Normal.json; identical 06 SQL read after commit. |
| ProductCode | PASS | Actual isolated Product SELECT. |
| SkuCode | PASS | Compared with original SkuCodeRules.Next. |
| Product | PASS | Actual isolated Product readback. |
| Sku | PASS | Actual isolated SKU readback. |
| Default | PASS | Actual IsDefault=true and filtered unique index cloned. |
| FiveAttributeValues | PASS | Actual five typed numeric/text values. |
| TypedSpecification | PASS | Actual typed specification; 13mm never assigned OuterDiameter. |
| Profiles | PASS | Actual required profile values. |
| Vendor | PASS | Actual Vendor natural identity. |
| SkuVendor | PASS | Actual SKU foreign key relation, no vendor price. |
| Audit | PASS | Product Create, SKU Create, 5 AttributeAdd, VendorAdd; same transaction. |
| Idempotency | PASS | Repeat.json; durable attempt fence denies resubmission after commit. |
| CommitUnknown | PASS | Unknown.json/UnknownRetry.json; commit executed then acknowledgement failure injected; durable fence rejects retry. No automatic rollback or fence removal. |
| NoPrice | PASS | All supported prices remain SQL NULL; no other price object in SQL allowlist. |
| NoUnexpectedChanges | PASS | Normal.json; exact per-table counts, UPDATE/DELETE rejected by AST policy. |
| Concurrency | PASS | Two SQL sessions contend for the identical batch lock; second session timeout=-1. |

Earlier development attempts remain for traceability and are superseded. BusinessAT-03 reported count-preservation PASS despite failing before the intended injection point; this was corrected to require the injected error and the exact reached step. Only BusinessAT-10 is acceptance evidence. Empty attempt directories resulted from fail-closed SQL policy setup and made no writes.
