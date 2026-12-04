# 582 Vendor Discovery Tutorial Session Resume

- Version: 582
- Database schema change: none

## Goal

Allow a tutorial Session to be paused and reopened later instead of forcing the user to create a new Session.

## Changes

- The scenario action menu exposes **繼續上次 Session** when the current user has an `InProgress` Session for that scenario.
- The action menu exposes **Session 紀錄** for all persisted sessions in the scenario.
- Session history combines Lab and Official sessions and shows type, status, progress, linked Vendor Search, creator, created time, last update time, and an action.
- `InProgress` / `Pending` sessions use **繼續**; completed sessions use **檢視**.
- Existing `uat.TutorialSession`, `TutorialSessionStep`, and `TutorialSessionAction` persistence remains unchanged.
