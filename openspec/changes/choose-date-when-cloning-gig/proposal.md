## Why

Cloning a gig currently saves the copy with the original title and date. When reusing a gig for another booking, users have to correct those details after the draft has already been created. This change lets users choose the title and any valid date up front ([#318](https://github.com/alexhowgego/glovelly/issues/318)).

## What Changes

- Open a compact confirmation dialog from **Clone gig**, with **New gig title** and **New gig date** prefilled from the source.
- Move the existing expense choice into the same dialog. Show **Copy expenses** only when the source has expenses, and leave it unchecked by default.
- Create a separate saved draft with the chosen title and date only after confirmation, then open it for editing. Cancelling creates nothing.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `gig-cloning`: Users choose the title, date, and whether to copy expenses before creating a draft.

## Impact

- Affects the Gigs workspace, its browser coverage, and its UAT journey. The invoice confirmation shares the compact dialog behavior.
- Uses the existing gig creation API and data model.
