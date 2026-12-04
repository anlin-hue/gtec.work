# 662 R05 Runtime Identity inspection

PASS. Target is localhost / TestProcurixDb_R05 only. No other database, credential copy, manual PasswordHash calculation, reset, cookie injection or authentication bypass.

| Item | Result |
|---|---|
| Identity User | wave0707@hotmail.com exists |
| NormalizedEmail | WAVE0707@HOTMAIL.COM |
| org.UserProfile.IsActive | true |
| EmailConfirmed | true |
| Existing RequireConfirmedAccount | false; unchanged |
| LockoutEnabled / LockoutEnd / AccessFailedCount | true / null / 0 |
| Local role | R05_LOCAL_RUNTIME |
| Effective permissions | Inventory.StockLookup.Use; Product.Products.Edit |
| Administrator role | Not assigned |
| Normal HTTPS login page | PASS |
| Edit permission removed / restored | Button hidden / visible; view and photos remain allowed |

The LOCAL/TEST ONLY console bootstrap in Tests/R05LocalIdentity uses UserManager/RoleManager and the existing EF Identity stores. It copies only the existing non-password Identity option settings from Program.cs and leaves all Password options/validators unchanged. The preferred user-specified credential was rejected for missing non-alphanumeric/lowercase/uppercase characters; the user-specified compliant fallback was accepted. The selected value is reported only in the final chat reply, not stored in source, reports or delivery archives. No PasswordHash is printed or exported.

The bootstrap fixes its connection to localhost/TestProcurixDb_R05 and additionally requires the existing R05 synthetic-database ownership marker. Credentials are supplied through the invoking process environment and removed afterward. Setup refuses to modify credentials if a user already exists. It is not part of the application startup or production SQL execution list.

Inventory.StockLookup.Use was already defined in source and the existing 658_StockLookup_Permission_Supplemental_20261009.sql. That existing seed was applied to the isolated database; no permission-definition source or authorization architecture change was needed. Item Detail and private photo reads reuse this existing policy. Product.Products.Edit was already defined; only the local role association was added, temporarily removed for the negative browser case, then restored. No full administrator permission grant was necessary.

The formal 662_R05_ProductSkuPhoto.sql contains no local email, credential, user or role assignment. Existing application cookies retain Secure/HttpOnly/__Host settings. Runtime uses https://localhost:7065.
