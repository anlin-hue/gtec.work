# 595 Tutorial Lab Session Start Drawer + Page Tools Alignment

## Scope
- Align Tutorial Lab/Official pages with the existing Vendor Discovery Page Header/Page Tab/Page Tools pattern.
- Move Session creation choices out of the Page Title area into a small KTUI Drawer.

## Changes
- Page Title uses the standard `pb-7.5 mb-7.5` gap before Page Tab.
- Page Tools are rendered on the right side of the Page Tab row.
- Main page exposes one create action only: `建立 Lab Session` or `建立正式教學`.
- Create action opens a 440px small KTUI Drawer.
- Drawer source mode:
  - `不承接既有案件`: create a new Tutorial case; prerequisites may be auto-filled by the existing Framework flow.
  - `承接既有案件`: enable VendorSearch search and require a selected result.
- Existing VendorSearch data is queried on demand only after inheritance is selected.
- Search is scoped to the current user and matches SearchNo or RequirementName.

## Database
No schema change. No SQL execution required.
