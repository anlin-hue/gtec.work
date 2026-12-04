# 580 Vendor Discovery Tutorial Session UI Standardization

## Scope

This release standardizes the Vendor Discovery Tutorial Session page on the existing GTec.Procurix KTUI / Metronic 9 patterns.

## Changes

- Page Sidebar uses the project sticky Page Sidebar behavior and remains visible while the Session content scrolls.
- Session, bound Vendor Search, and status are rendered as standard read-only form inputs.
- Vendor Search binding uses the standard form label/input spacing, a Chinese field label, and the simplified action text `綁定探索案件`.
- AI usage/cost synchronization remains automatic after binding and is described as helper text instead of button text.
- Card subtitles use small secondary text consistently.
- All tutorial Step cards share the same header, status, content spacing, expected-result panel, Action Tracking panel, and footer action layout.
- User-facing status text is localized while stored status values remain unchanged.

## Database

No schema change. No SQL migration is required.
