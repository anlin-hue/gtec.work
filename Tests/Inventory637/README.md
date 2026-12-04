# 637 Inventory checks (Test Only)

Run from the delivered project root with .NET 10:

```powershell
dotnet run --project Tests/Inventory637/Inventory637.Checks.csproj
```

This standalone console verification project is intentionally outside the existing Solution. It uses EF InMemory only for application behavior, creates no real database data, and checks the SQL Server provider model plus ScriptDom syntax. Its test DbContext supplies rowversion placeholders and ignores InMemory transaction warnings. It does not prove real FK/unique/check constraints, triggers, SQL Server rollback, concurrency or SQL authentication. Run the independent 637 SQL on an isolated test database for those database-level checks. No production connection strings or startup seed are used.
