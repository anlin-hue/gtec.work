# 658 R08 — Sidebar Module Navigation Hold Fix

VERSION: 658  
Revision: R08  
Date: 2026-10-12  
Baseline: latest R07 work tree, preserving all prior changes.

## Confirmed gap

The company document center module control is a div. The existing shared
enterModule function navigates to its first child landing page with
window.location.assign. R07 only recorded a pending destination for anchor
clicks. The browser diagnostic showed R07 initialized but no pending destination
on Documents/Dashboard/Index; inspection confirmed this navigation path was absent
from the anchor listener.

## Fix

- Views/Shared/_Sidebar.cshtml: immediately before the existing location.assign,
  dispatch gtec:sidebar-module-navigation with the actual destination URL.
  Existing mouse and Enter/Space handlers both use this same enterModule function.
- wwwroot/js/gtec-sidebar-navigation-hold.js: one prepareNavigation function
  validates desktop/same-origin navigation and records pending. Both anchors and
  programmatic module landing navigation call it. Module landing enters the
  logical second sidebar level; ordinary level-1 anchor behavior is unchanged.
- The shared hook covers existing module landing navigation without route lists
  or a separate company-documents handler. Menu-only expansion and same-page
  navigation keep their existing behavior and do not create pending navigation.
- Pending matching the new page enters held=true, armed=false. Native KTToggle
  toggles only if collapse mode is active. isActive=true means the target body has
  kt-sidebar-collapse. No simulated hover, width modification or custom CSS.
- No interaction with the sidebar: hold remains. First mouseenter arms release;
  next mouseleave clears pending/held/armed and restores native collapse/hover.
  User selected this option; no timer is added.
- Repeated level-2 navigation replaces the destination. Manual toggle wins.
  Desktop gate, mobile/PWA behavior, persistent preference isolation and R07
  explicit preference-ready initialization remain unchanged.

## Scope and delivery

Changed: the two shared sidebar files, CHANGELOG, this document. VERSION remains
658 and is included in ChangedFiles as required. No Controller, Domain, DB, SQL,
Migration, Snapshot, menu structure, permission, localization or other module
changes. Full and ChangedFiles ZIPs retain repository-relative paths.

Static verification only: JavaScript syntax check and byte comparison of ZIP
entries against R07. No Build, Run, Runtime Test, SQL execution or deployment.
Browser behavior remains pending user verification; no runtime success is claimed.

User acceptance: click Company Document Center -> Company Overview, verify hold
without touching sidebar, then mouseenter -> mouseleave to collapse. Also verify
SOP child link, keyboard module entry, repeated navigation and manual collapse.
