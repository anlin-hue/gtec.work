# 660 R08 Cookie regression

Run from the repository root:

```powershell
dotnet run --project Tests/OpeningValidationCookie660/OpeningValidationCookie660.csproj -m:1 -p:BuildInParallel=false
```

Uses EF InMemory and the actual CookieTempDataProvider with ephemeral keys. Covers persisted whole-batch summaries, paged reasons and the real Check/Details controller branches. Reproduces the previous Cookie growth with 201 realistic warning/excluded results and checks fixed payload size with 5,000 long-message results. No user DB, network SQL connection, real HTTP host or Posting. EF InMemory does not validate SQL Server query plans or constraints; localhost acceptance remains required.
