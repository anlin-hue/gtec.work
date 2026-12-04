"""Source and preservation checks; does not claim browser/runtime acceptance."""
from pathlib import Path
import hashlib, json, re, subprocess

root = Path.cwd()
assert str(root).lower() == r"C:\dev\repos\wave0707\Test.Procurix".lower()
out = root / "Documentation/Warehouse/662/R05"
baseline = json.loads((out / "662_R05_R04Baseline.json").read_text(encoding="utf-8"))
checks = {}
def check(name, condition):
    checks[name] = "PASS" if condition else "FAIL"
def read(path):
    return (root / path).read_text(encoding="utf-8-sig")

existing = [line[3:] for line in baseline["status"].splitlines()]
preserved = [p for p in existing if p not in ("REVISION", "GTec.Procurix.Web/REVISION")]
check("Existing R04 files preserved byte-for-byte", all(hashlib.sha256((root/p).read_bytes()).hexdigest() == baseline["sha256"][p] for p in preserved))
check("VERSION 662 and both REVISION R05", read("VERSION").strip() == "662" and all(read(p).strip() == "R05" for p in ["REVISION", "GTec.Procurix.Web/REVISION"]))
check("No physical Web VERSION", not (root / "GTec.Procurix.Web/VERSION").exists())
protected = [p for p in baseline["sha256"] if p.startswith(("GTec.Infrastructure/Migrations/", "scripts/CloudRun-", "GTec.Procurix.Web/appsettings"))]
check("Historical migrations, deployment scripts and configuration unchanged", all(hashlib.sha256((root/p).read_bytes()).hexdigest() == baseline["sha256"][p] for p in protected))
service = read("GTec.Infrastructure/Services/Inventory/ItemLookupService.cs")
sql = read("GTec.Infrastructure/Sql/662_R05_ProductSkuPhoto.sql")
view = read("GTec.Procurix.Web/Views/StockLookup/Item.cshtml")
desktop = read("GTec.Procurix.Web/Views/StockLookup/_DesktopIndex.cshtml")
js = read("GTec.Procurix.Web/wwwroot/js/inventory/stock-item-detail.js")
list_js = read("GTec.Procurix.Web/wwwroot/js/inventory/stock-lookup-desktop.js")
controller = read("GTec.Procurix.Web/Areas/Inventory/Controllers/StockLookupController.cs")
check("One shared active/primary/SortOrder/Id photo query", service.count("private IQueryable<ProductSkuPhoto> Photos()") == 1 and "OrderByDescending(x => x.IsPrimary).ThenBy(x => x.SortOrder).ThenBy(x => x.Id)" in service and "Take(SkuPhotoRules.MaxActive)" in service)
check("List metadata projection and no image bytes", "Photo = photos.Where" in service and "Select(p => (long?)p.Id).FirstOrDefault()" in service and "ImageBytes" not in service)
check("All seven item list columns", 'new[] { "Thumbnail", "Name", "Specification", "Code", "Stock", "Positions", "Trace" }' in desktop)
check("Shared sticky, table, accordion and action-menu patterns", all(x in desktop+list_js for x in ["gtec-datatable-sticky-start-secondary", "gtec-datatable-sticky-end", "gtec-datatable-scroll", "kt-accordion", "kt-menu-dropdown", "ktMenuItemTrigger"]))
check("Item Enter search with no suggestions per keystroke", "currentKind === 'Item' || !q" in list_js and "event.key === 'Enter'" in list_js and "forgetSelection()" in list_js)
check("Five item advanced filters", all('name="'+x+'"' in desktop for x in ["BrandId", "WarehouseId", "InventoryStatus", "HasInventory", "IsActive"]))
check("Item defaults to ProductName sort", 'q.OrderBy(x => x.Product.ProductName)' in service and "name === 'Sort' && currentKind === 'Item' ? 'Name'" in list_js)
check("Detail is standard hero plus one tabbed content card", view.count('id="item-hero"') == 1 and view.count('id="item-content"') == 1 and "kt-tabs" in view and "kt-table kt-table-border" in view)
check("Existing sidebar framework and native responsive drawer", all(x in view for x in ["data-gtec-page-sidebar-shell", "data-gtec-page-tools", "data-kt-scrollspy", "data-kt-drawer-class", "lg:[--kt-drawer-enable:false]"]))
check("Independent URL states and history handler", all(x in js for x in ["section + name", "'PageSize'", "'Page'", "popstate", "history.pushState", "history.replaceState", "data-item-nav"]))
check("Safe list return URL", "Url.IsLocalUrl(returnUrl)" in controller and 'returnUrl.StartsWith("/Inventory/StockLookup?"' in controller and "url.searchParams.set('returnUrl'" in list_js)
check("Read-only permission-protected private photo route", "Authorize(Policy = StockLookupPermissions.Use)" in controller and '"private, no-store"' in controller and "nosniff" in controller and "files.TryReadAsync" in service)
check("No upload/delete CRUD added", not any(x in controller for x in ["HttpPost", "HttpDelete", "HttpPut"]))
check("Service validation and DB constraints", "Task ValidatePhotoAsync" in service and all(x in sql for x in ["BEGIN TRANSACTION", "BEGIN TRY", "BEGIN CATCH", "ROLLBACK TRANSACTION", "OBJECT_ID", "COL_LENGTH", "FOREIGN KEY", "CREATE UNIQUE INDEX", "WHERE IsActive=1 AND IsPrimary=1", "COUNT_BIG(*)>5", "UPDLOCK,HOLDLOCK", "rowversion"]))
check("Explicit photo CSS fits", "object-fit:contain" in read("GTec.Procurix.Web/wwwroot/css/stock-item-detail.css") and "object-fit:cover" in read("GTec.Procurix.Web/wwwroot/css/stock-item-detail.css") and "object-fit:cover" in read("GTec.Procurix.Web/wwwroot/css/stock-lookup-desktop.css"))
check("No new gallery/datatables libraries", "PackageReference" not in "\n".join(read(p) for p in baseline["sha256"] if p.endswith(".csproj") and hashlib.sha256((root/p).read_bytes()).hexdigest() != baseline["sha256"][p]))
for name in ["stock-item-detail.js", "stock-lookup-desktop.js"]:
    check("JavaScript syntax: " + name, subprocess.run(["node", "--check", str(root / "GTec.Procurix.Web/wwwroot/js/inventory" / name)], capture_output=True).returncode == 0)

result = {"scope": "Static source contracts only; browser/responsive acceptance remains blocked by missing Identity test data", "checks": checks, "r04PreservedFiles": preserved, "protectedFileCount": len(protected)}
(out / "662_R05_StaticVerification.json").write_text(json.dumps(result, ensure_ascii=False, indent=2), encoding="utf-8")
print(json.dumps({"PASS": list(checks.values()).count("PASS"), "FAIL": list(checks.values()).count("FAIL")}, ensure_ascii=False))
raise SystemExit(1 if "FAIL" in checks.values() else 0)
