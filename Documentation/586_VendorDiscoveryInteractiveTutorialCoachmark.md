# 586 Vendor Discovery Interactive Tutorial Coachmark

- Adds a guided coachmark / spotlight to Local/Test/UAT interactive tutorial execution.
- The current Tutorial Step highlights the first expected real Vendor Discovery control or section.
- The coachmark displays the next action and concise guidance while keeping the underlying business control clickable.
- A lightweight ActiveContext endpoint lets the page refresh Step/Progress and move the coachmark automatically after server-side validation advances the Session.
- If the current page does not contain the expected target, the execution bar tells the user what the next action is without blocking normal navigation.
- Normal Vendor Discovery usage is unchanged when no active interactive tutorial Session exists.
- No database migration is required.
