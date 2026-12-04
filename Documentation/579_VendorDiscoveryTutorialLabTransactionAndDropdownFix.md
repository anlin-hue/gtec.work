# 579 Vendor Discovery Tutorial Lab Transaction and Dropdown Fix

## Scope

- Fix Lab Session creation transaction failure.
- Fix row-action dropdown stacking over sticky DataTable columns.
- Normalize "建立 Lab Session" spacing.
- Keep Root `VERSION` as the only physical version file.

## Transaction fix

`CreateSessionAsync` previously began a local `DbTransaction` and then called `ResolveUserDisplayNameAsync`, which executes an EF Core query over the same `ApplicationDbContext` connection. SQL Server rejects that command because the connection already owns a pending local transaction while the EF command itself is not initialized with that transaction.

579 resolves the user display name before `BeginTransactionAsync`, then uses that value inside the transactional insert. All TutorialSession / Step / Action writes remain in the same explicit transaction.

## DataTable dropdown layering

The Tutorial scenario card now participates in the project's existing `kt-card-table` DataTable stacking rules. The row-action menu therefore receives the standard dropdown z-index/context when open, while the fixed start/end columns retain their normal sticky levels.

The fixed start columns use the shared primary and secondary sticky classes. The scenario column is 110px so the shared secondary offset aligns the 640px name column correctly.

## Database

No database schema or data migration is required.
