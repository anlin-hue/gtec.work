# 598 Search Source Management

- Baseline: 597 AI Provider DeepSeek model shortlist fix.
- Added Admin/SearchSources management page using existing cfg.SystemSetting; no schema migration required.
- Seeded manageable sources: Web Search, GCIS, TEEMA, TMBA, TPCA, metal association, TEEIA, TAMI, lighting association.
- Each source stores country/region, type, industries, query URL, adapter, enabled/public flags, priority and search capabilities.
- Search Source is intentionally separated from AI Provider.
- 598 only establishes management/configuration. Multi-provider routing and execution are planned for subsequent versions.
- Added system management sidebar and breadcrumb integration.
