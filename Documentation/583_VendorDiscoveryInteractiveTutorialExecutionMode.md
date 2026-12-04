# 583 Vendor Discovery Interactive Tutorial Execution Mode

- Version: 583
- Base: 582
- Database schema change: none
- Target environment: Local / Test / UAT (production remains non-interactive unless environment configuration enables a test/uat prefix)

## Goal

Upgrade Vendor Discovery Tutorial from a guidance/checklist page into a real guided execution flow that reuses the existing Vendor Discovery screens and data.

## Runtime design

- `VendorDiscoveryTutorialRuntime` keeps the current tutorial Session in an HTTP-only cookie.
- The active Step is always resolved from persisted `uat.TutorialSessionStep` state, so the user can leave the page and resume later.
- The runtime automatically binds the first real Vendor Search used by an unbound tutorial Session.
- Real Vendor Discovery operations emit tutorial events and the runtime validates the current Step against actual persisted business data.
- Successful validation marks both `TutorialSessionStep` and its `TutorialSessionAction` complete, refreshes Session progress, and opens the next Step.
- AI execution snapshots update `uat.TutorialGeneration`; Lab reset continues to preserve historical token/cost/duration data.

## S01-S06 coverage

- S01: list entry, draft creation, basic requirement input, draft save.
- S02: natural-language requirement, specifications, supplemental/PDF save, execution readiness/start.
- S03: execution creation, background status observation, completion/usage, repeated execution.
- S04: result overview, candidate detail, score/specification match, Evidence/registry source review.
- S05: registry lookup, human decision, existing Vendor comparison, Vendor link/conversion.
- S06: list return, execution history, PDF/Excel comparison export, clone/re-execution, final return to list.

## UI

- Tutorial Session exposes Start/Continue Interactive Tutorial in enabled environments.
- Real Vendor Discovery pages display the active Scenario/Step, instruction, completion condition, progress, manual validation fallback, return-to-Session, and exit actions.
- Vendor Master Create also keeps the tutorial context for S05 conversion.
- Production/non-interactive environments retain the previous manual Step status controls.
