# Vendor Discovery Interactive Tutorial Context Persistence (584)

The active Tutorial Session is carried by the existing secure tutorial session cookie and is now hydrated through a global MVC action filter on Vendor Discovery and Vendor Master pages. This prevents ordinary redirects or navigation inside those flows from hiding the interactive tutorial context.

Unexpected navigation does not complete or cancel the current Step. The execution bar remains visible and displays a non-blocking notice. The user can return to the Session or explicitly leave interactive mode.

The Tutorial Scenario table keeps the scenario/name columns at the left and action at the right, but the name column is reduced to 560px so the three middle count columns remain visible while the table still supports horizontal scrolling.
