# 587 Vendor Discovery Tutorial Auto Fill + Dynamic Coachmark

## Scope
- Local/Test/UAT Lab only: when S03+ starts without a usable VendorSearch, Tutorial Framework calls DeepSeek to generate S01/S02 prerequisite content.
- Generated drafts use the `[自動補齊]` prefix.
- `agv.VendorSearch.CreatedByTutorialSessionId` records which Tutorial Session created the draft.
- S03+ actions are never auto-executed; learner interaction remains required.
- Lab Reset discards/replaces an auto-filled draft. If the old draft already has Execution/cost audit, it is retained and the Session detaches before creating a fresh draft.
- TutorialGeneration records auto-fill provider/model/token/cost/duration.
- S03 Coachmark is state-aware: Draft can target start-search; Completed/Failed/Cancelled targets the operation menu then `重新搜尋`.

## DB
Run `GTec.Infrastructure/Sql/20260923_150000_587_VendorDiscoveryTutorialAutoFillTrace.sql` once.
