# 605 Vendor Discovery Procurement Intent / Supplier Role Guard

## Goal
Prevent Vendor Discovery from treating upstream material or brand companies as direct suppliers when the actual procurement target is a finished product or service. The initial regression case is a wall-mounted office signage / door-sign request returning large upstream material suppliers.

## Flow
1. Web Search prompt first classifies the procurement target as finished goods, custom goods, engineering/service, equipment, component, or raw material.
2. It derives the target supplier role from that procurement intent.
3. Every candidate returns `supplierRole`, `roleFitStatus`, and `roleFitReason`.
4. Only Direct or evidence-backed Conditional candidates are expected from the model.
5. A deterministic guard runs after parsing and removes explicit role mismatches.
6. For signage-related finished goods, upstream-only plastic/PVC/resin/tape/adhesive/film/substrate candidates are removed unless direct signage/fabrication/installation evidence exists.
7. Industry-association hits use the same signage role-fit protection before merging with existing candidates.
8. The WEB provider execution trace records excluded candidate count and short reasons for diagnostics.

## Regression test
Re-run the prior request `貼壁式空間標示門牌詢價｜公司層級`. Expected behavior:
- Direct signage / sign-system / advertising engineering / custom fabrication suppliers should rank ahead of upstream material suppliers.
- Companies whose evidence only shows plastic, PVC, resin, tape, adhesive, film, or substrate supply should not remain candidates unless there is direct evidence that they manufacture or install the requested signage product.
- Existing specification / evidence / GCIS / multi-provider trace behavior remains intact.

## Database
No schema change.
