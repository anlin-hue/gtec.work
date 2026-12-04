# 601 Vendor Discovery GCIS + Source Trace

- Register `GcisProvider` in the Multi-Provider Search Framework.
- Web Search remains the discovery source; after candidates are parsed, Taiwan candidates are verified through GCIS.
- Add provider-level execution trace table `agv.VendorSearchProviderExecution`.
- Add candidate source trace table `agv.VendorSearchCandidateSource`.
- Web evidence is recorded as `WEB` candidate source trace.
- GCIS hits update candidate registration identity, create registry snapshots, and append `GCIS` candidate source trace.
- Database deployment script: `GTec.Infrastructure/Sql/20260929_150000_601_VendorDiscoveryProviderAndCandidateSourceTrace.sql`.
