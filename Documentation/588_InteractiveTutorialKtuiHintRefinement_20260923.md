# 588 Interactive Tutorial KTUI Hint Refinement

## Scope
- UI-only refinement of interactive tutorial guidance.
- Uses existing KTUI classes for the compact status bar and hint card.
- Preserves runtime, validators, context persistence, guards and database behavior.

## Interaction
- The top tutorial area is a compact `kt-alert`.
- The current target receives a lightweight primary outline.
- A small `kt-card` hint is positioned next to the target.
- For S03 completed searches, the first hint targets `供應商探索操作`; once expanded, the hint automatically retargets `重新搜尋`.

## Database
No schema or SQL changes.
