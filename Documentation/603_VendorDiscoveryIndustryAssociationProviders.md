# 603 Vendor Discovery - TEEMA / TMBA / TPCA Providers

## Scope

603 adds the first three industry-association providers to the Multi-Provider Search Framework:

- TEEMA 電電公會 — https://b2b.teema.org.tw/
- TMBA 工具機公會 — https://www.tmba.org.tw/zh-TW/member-search
- TPCA 台灣電路板協會 — https://www.tpca.org.tw/web/company_search_list.php

## Execution flow

1. WEB discovers and parses the initial candidate list.
2. TEEMA / TMBA / TPCA are evaluated for industry relevance.
3. Relevant association providers run a source-constrained public web search.
4. Returned evidence is accepted only when `sourceUrl` belongs to the provider's association domain.
5. Existing candidates are matched by reference id, normalized company name, domain or tax id and receive Candidate Source Trace.
6. Association-only candidates may be added only while the configured candidate-count target still has room.
7. GCIS runs after association providers so newly discovered Taiwan candidates can also receive official registry verification.

## Trace

No new schema is required. 603 reuses the 601 tables:

- `agv.VendorSearchProviderExecution`
- `agv.VendorSearchCandidateSource`

Provider Execution Trace records status, adapter, AI provider/model, HTTP status, candidate count and duration. Candidate Source Trace records the association source URL and evidence text.

## Safety / correctness rules

- Association evidence URL must be HTTP/HTTPS and remain under the expected association domain.
- Irrelevant sources return `Skipped` and do not run an AI search call.
- A provider failure does not replace or remove the WEB candidate list.
- Existing candidate count behavior is preserved; association-only candidates fill remaining capacity rather than automatically expanding the list.

## Database

No schema migration is required for 603.
