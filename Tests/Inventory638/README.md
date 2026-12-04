# 638 Application Service Checks — TEST ONLY

Run from the delivered project root with .NET 10:

```
dotnet run --project Tests/Inventory638/Inventory638.Checks.csproj -m:1 /nodeReuse:false /p:BuildInParallel=false /p:UseSharedCompilation=false
```

39 checks, including requested A–H, draft CRUD, read-only posted items, serial/quantity/unit validation, supplementary opening, four stock states and stale rowversion rejection.

Data: adds fixtures ONLY to disposable SQLite `:memory:` databases. Each database is completely destroyed at fixture disposal. Case G injects failure after an actual SaveChanges inside the existing PostAsync transaction and checks persisted state after clearing ChangeTracker.

Production: not an application initializer or Production seed. Does not read production config, run migration or contact SQL Server. Do not register it in Production startup. The narrow SQLite mapping and synthetic rowversion generator are test-only, not changes to Domain/production mapping.

SQL Server: validates original SQL Server provider model offline, but does NOT verify actual triggers, locking, SQL Server transactions or concurrent requests. Browser end-to-end UI is not covered. See the included validation report for remaining integration checks.
