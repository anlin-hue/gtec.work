# 585 Vendor Discovery Interactive Tutorial Continuous Session

## Scope

Version 585 changes the interactive tutorial from scenario-isolated sessions to one continuous S01-S06 session.

## Behaviour

- A new session contains the complete S01-S06 step chain.
- Users may request a mid-flow starting scenario and optionally select an existing Vendor Search.
- The framework validates prerequisites and automatically falls back to the earliest missing scenario.
- The same Vendor Search is carried through the session; its database ID is not directly editable in the Session UI.
- Completed sessions are read-only. Lab sessions can be explicitly reset without removing AI usage/cost history.
- During an active Local/Test interactive tutorial, AI execution is allowed only at S03-01, S03-04 and S06-04. Outside tutorial mode, Vendor Discovery behaviour is unchanged.

## Database

No schema migration is required. Existing `uat.TutorialSession`, `TutorialSessionStep`, `TutorialSessionAction` and `TutorialGeneration` tables are reused. New sessions store globally ordered S01-S06 steps while preserving each original `StepCode` (for example `S02-03`).
