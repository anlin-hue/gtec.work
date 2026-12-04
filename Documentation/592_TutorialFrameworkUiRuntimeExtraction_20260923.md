# 592 Tutorial Framework UI Runtime Extraction

592 promotes the interactive Tutorial UI from the Vendor Discovery implementation into a reusable shared framework layer.

## Shared Framework ownership

- Tutorial Bar rendering
- Hint / Coachmark rendering
- Floating target highlight ring
- 6-second Hint + Highlight auto-dismiss
- Manual replay via 「教學提示」
- Modal / Drawer lifecycle refresh
- Overlay / z-index / pointer-events behavior
- Active Context polling and current Step refresh

## Module adapter ownership

Vendor Discovery now supplies only business-specific definitions through `VendorDiscoveryTutorialUiAdapter`:

- Scenario / Step target selectors
- User-facing target labels and instructions
- Progressive-disclosure behavior such as menu -> menu item -> execution
- Vendor Discovery navigation / validation / guard logic remains in the existing business runtime/controller layer

This separation allows future Tutorial modules to reuse the shared framework UI without copying Vendor Discovery Razor, JavaScript, or CSS.

No database migration is required.
