# 662 R05 Runtime / Browser verification

PASS for the R05 scope. A real browser signed in through the existing HTTPS login page, against localhost/TestProcurixDb_R05, with the authorized local UserManager-created account. No fabricated principal/session/cookie, anonymous test page or auth bypass.

## Executed checks

- Item list: seven required columns; blank thumbnail header; single shared primary metadata selection; 48px square lazy cover thumbnail; fallback placeholder; disabled badge; Available quantity/unit and distinct position count; no full status breakdown; standard 3-dot menu. All five entry links target the same SKU detail route. Name, code, thumbnail and menu were activated with mouse controls; the specification link was also activated with normal keyboard navigation.
- Search: partial ProductName, SkuName, SkuCode, ProductCode and Brand. Editing retains existing rows until Enter, clears a selectedId, and does not require a candidate. Location/bin terms return zero item matches. Existing 7 frontend cancellation checks remain evidence and were not rerun during this continuation.
- Advanced accordion: initially collapsed without filters; active Brand/Warehouse/InventoryStatus/HasInventory/SKU-active filters restore expanded; each filter and Clear exercised. Filter counts: 66 / 1 / 1 / 65 / 22 for the documented synthetic cases.
- Sort/paging/return: ProductName default; Code descending; PageSize 50, Page 2, search and Brand filter; Detail -> Return List restored the exact original URL and range 51-66. Information hint visible. Table-native horizontal scrolling changed the inner scroll offset to the end and back to zero while the page horizontal offset stayed zero.
- Detail shell: localized title/breadcrumb/single page tab; existing edit route; existing desktop sidebar toggle and native mobile drawer; three-line List icon; one hero card and one tabbed content card. Hero measured at the 2:3 image/information split on Desktop, stacked on Tablet/Mobile.
- Photos: actual primary selection; inactive primary fallback matched List/Detail; three actual thumbnails; thumbnail/main/modal/caption/counter synchronization; previous/next and close; landscape 1920x1080 inside a square contain area without stretching. No-photo SKU has a square icon/text placeholder, no thumbnails, no counter and no broken image. Disabled SKU retains images/stock/positions/detail/history access.
- Caption variants: type+caption, type only, free text only, neither (caption area hidden). Optional ModelNumber/Category/Brand absent values hide; ProductCode blank displays dash; blank Unit and stock unit display dash. Empty-stock/history states verified. Temporary synthetic metadata changes were restored.
- Stock table: warehouse/location/bin/status filters, location-only search (item-name search returns no rows), quantity sort, Page 3 with 41-45 of 45 rows. Transaction table: reference search, warehouse/location/bin/type/date filters, sort and Page 2 with 21-40 of 45. All required table columns and footer controls present.
- Specification: formal name/value/unit, long text wrapping, two-column table, no filtering/sort/paging/badge/chip/group controls.
- State: Stock Page 3 -> Spec -> Transaction Page 2 -> Stock -> Transaction preserves independent URL filters/sorts/pages. Sidebar entries synchronize section/tab/scroll. Reload, Back and Forward restored the selected section and table states.
- Authorization: edit button visible with Product.Products.Edit, hidden after removing just that local role permission; view and photos stayed available; permission restored and button visible again.

## Responsive

Actual sizes: 1920x1080, 1536x960, 1440x900, 1280x900, 768x1024, 390x844. Computed main aspect ratio = 1; main object-fit=contain; thumbnail object-fit=cover. No unexpected page horizontal overflow. Stock/transaction tables retain bounded inner horizontal overflow. Item list uses the existing desktop sticky offsets 0 / 110px and right 0, background/stacking/border; the existing shared framework releases sticky columns at Tablet/Mobile. Normal, disabled and placeholder rows retain equal heights at each tested viewport.

Rapid Desktop -> Mobile -> Desktop with an opening drawer: final position static, transform none, left/right auto, width 230px, no inline mobile geometry, no backdrop and no body scroll lock. Collapsed desktop preference also retained. See SidebarTransition.json and responsive measurements/screenshots.

## Narrow fixes made for observed failures

1. Item route breadcrumb mapping and exact localized table labels; Return List uses a three-line icon.
2. Native KTUI drawer lifecycle integration closes an opening drawer after a fast return to Desktop; the shared Layout toggle remains the preference owner. Info navigation updates its highlight.
3. Post-query unit formatting treats blank symbols as dash (no EF query/SQL translation changes).
4. Scoped Stock Lookup breadcrumb wrapping resolves narrow English breadcrumb overflow; item table has an explicit supported minimum width and code/badge nowrap to preserve row geometry.

## Existing baseline issue (not introduced by R05)

Separate PWA read-only stock lookup smoke loaded the expected 45 positions and quantities; Location/Bin tabs loaded 45 / 1 rows. Its unchanged attachment module reported ReferenceError: showBrowserOnlyNotice is not defined at wwwroot/pwa/js/gtec-attachments.js:1033. The current asset is byte-identical to the saved R04 baseline, including the unresolved reference. This unrelated attachment-module issue is preserved under the explicit no-unrelated-fix rule; no new R05-page console error was observed. This is not a claim that all preexisting PWA attachment functionality is error-free.

Evidence: BrowserEvidence.json, ResponsiveMeasurements.json, ListResponsiveMeasurements.json, SidebarTransition.json and prefixed JPEGs in this folder.
