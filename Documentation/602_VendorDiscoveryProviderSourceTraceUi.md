# 602 Vendor Discovery Provider / Candidate Source Trace UI

- Agent execution modal now displays Search Provider execution trace for each execution.
- Execution Status API returns WEB / GCIS provider trace metadata including status, adapter, AI provider/model, HTTP status, candidate count and duration.
- Candidate Details now displays Candidate Source Trace before public Evidence.
- Candidate Source Trace supports multiple sources per candidate and keeps Source Code / Name / URL / Evidence / External Reference / Primary / RetrievedAt.
- No database schema change. Uses the 601 trace tables.
