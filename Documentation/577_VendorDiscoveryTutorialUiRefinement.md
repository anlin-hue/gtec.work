# 577 Vendor Discovery Tutorial UI refinement

## Scope

This release refines the Vendor Discovery Tutorial UI only. There is no database schema change.

- Move the Vendor Discovery Tutorial sidebar entry below System Complete Test.
- Match the Tutorial page title-to-tab spacing with the main Vendor Discovery page.
- Remove the internal Tutorial Framework description from the scenario card.
- Merge scenario name, flow, purpose, and effect into one wider information column.
- Keep all table headers in Chinese and on one line.
- Replace inline action buttons with the project-standard three-dot KTUI dropdown.
- Rename the user-facing Generation entry to AI 執行紀錄.

## Database

No SQL migration is required for 577. Continue using the schema already applied in 576.
