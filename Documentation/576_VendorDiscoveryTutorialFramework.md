# 576 Vendor Discovery Tutorial Framework

## Scope

576 is the first complete Vendor Discovery Tutorial implementation.

- Independent route: `/AgentTools/VendorDiscoveryTutorial`
- Vendor Discovery Page Tab: `使用教學`
- Site Sidebar entry: `供應商探索教學`
- Scenarios: S01-S06
- Shared `uat` framework: Scenario / Session / SessionStep / SessionAction / Generation
- Lab and Official sessions share the same scenario definition and UI.
- Official sessions are locked for retention after completion; there is no delete endpoint.
- Lab reset clears Step/Action results and PDF association only. Generation Token/cost/duration remains.
- Session can bind an existing `agv.VendorSearch`; actual `agv.VendorSearchExecution` usage is snapshotted into `uat.TutorialGeneration`.
- Tutorial PDF is generated with QuestPDF and returned as `application/pdf`, so the existing global `PdfPreviewActionFilter` opens the standard PDF.js viewer.

## Database

Apply:

`GTec.Infrastructure/Sql/20260923_100000_576_VendorDiscoveryTutorialFramework.sql`

New tables:

- `uat.TutorialScenario`
- `uat.TutorialSession`
- `uat.TutorialSessionStep`
- `uat.TutorialSessionAction`
- `uat.TutorialGeneration`

All Tutorial PK/FK keys are `int`. Existing business data is referenced through FK only:

- `uat.TutorialSession.SearchId -> agv.VendorSearch.Id`
- `uat.TutorialSession.GeneratedPdfFileId -> doc.FileMaster.Id`
- `uat.TutorialGeneration.SourceExecutionId -> agv.VendorSearchExecution.Id`

## Build check

The artifact build environment used to assemble 576 did not contain the .NET SDK (`dotnet` command unavailable), so a local compilation could not be executed here. Run the normal project check after extraction:

`dotnet restore && dotnet build GTec.Procurix.Web/GTec.Procurix.Web.csproj`

The source package was statically checked for scenario JSON validity, matched C# brace structure, referenced entity/table names, and route/view wiring.
