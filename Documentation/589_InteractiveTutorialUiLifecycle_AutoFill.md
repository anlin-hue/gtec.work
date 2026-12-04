# 589 Interactive Tutorial UI Lifecycle / Auto Fill

## Scope

589 keeps the 587 database schema and focuses on two areas:

1. Interactive Tutorial UI lifecycle and KTUI consistency.
2. Tutorial instructor-generated S01/S02 prerequisite data.

## Interactive Tutorial UI

- Tutorial status uses a lighter KTUI info alert instead of the full Primary-blue banner.
- Highlighting is rendered by a floating, pointer-transparent target ring rather than by modifying the target element's own outline/z-index.
- Hints are dismissed immediately when the target operation is invoked.
- Agent Modal suppresses stale hints from the previous Step/action.
- Drawer/Menu state changes trigger target recalculation.
- The Research Drawer uses native `kt-drawer-header`, `kt-drawer-content`, and `kt-drawer-footer` spacing.
- Drawer close includes defensive cleanup of stale drawer backdrops/body scroll lock and notifies the Tutorial layer to recalculate its target.

## Auto Fill

For Local/Test/UAT Lab sessions starting from S03+ without an explicitly selected VendorSearch:

- Existing business cases are not mined/reused automatically.
- The Tutorial Agent creates a new `[自動補齊]` teaching case.
- A teaching topic is randomly chosen from diverse procurement domains.
- The prompt explicitly forbids reusing or inferring existing database content and avoids repetitive sign/doorplate examples.
- All available S01/S02 fields receive coherent defaults where applicable.
- At least seven specifications are required: 3 Required, 3 Normal, 1 Bonus.
- S03+ remains learner-driven.

## Database

No schema change from 587. `CreatedByTutorialSessionId` remains the traceability field introduced in 587.
