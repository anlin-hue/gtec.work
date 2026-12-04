# 604 Vendor Discovery Second Batch Providers and Multi-Source Merge

- Added METAL, TEEIA, TAMI and LIGHTING providers to the existing association provider framework.
- Providers are industry-gated and source-domain restricted.
- Search Source defaults now include the public directory/search URLs for the four sources.
- Existing candidate matching continues to merge by normalized company name, website domain or tax ID before creating a new candidate.
- Candidate source traces remain additive, so the same candidate can retain WEB, association and GCIS evidence together.
- Existing Provider Execution Trace and Candidate Source Trace UI require no database changes.
