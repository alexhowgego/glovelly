## Purpose

Define the behaviour for creating draft copies of existing gigs.

## Requirements

### Requirement: Cloned gigs start as drafts
The system SHALL create every gig cloned through the Gigs workspace with lifecycle status `Draft`, regardless of the source gig's lifecycle status.

#### Scenario: Clone a planned gig
- **WHEN** a user clones a gig whose status is `Confirmed` (shown as Planned)
- **THEN** the newly created and opened clone has status `Draft`

#### Scenario: Clone a completed gig
- **WHEN** a user clones a gig whose status is `Completed`
- **THEN** the newly created and opened clone has status `Draft`

#### Scenario: Clone a cancelled gig
- **WHEN** a user clones a gig whose status is `Cancelled`
- **THEN** the newly created and opened clone has status `Draft`

#### Scenario: Clone a draft gig
- **WHEN** a user clones a gig whose status is `Draft`
- **THEN** the newly created and opened clone has status `Draft`

### Requirement: Users choose the clone's title and date before creation
The Gigs workspace SHALL open a confirmation dialog with a required **New gig title** and **New gig date**, prefilled with the source gig's saved values. Users SHALL be able to keep or change either value on desktop, tablet, and mobile. The system SHALL require a nonblank title and a valid date, SHALL create a saved draft only after confirmation, and SHALL open the saved draft in the editor.

#### Scenario: Keep the original title and date
- **WHEN** a user confirms cloning without changing the prefilled title or date
- **THEN** the saved draft opens in the editor with the source gig's title and date

#### Scenario: Change the title or date
- **WHEN** a user edits the title or date and confirms cloning with valid values
- **THEN** the saved draft opens in the editor with the chosen title and date

#### Scenario: Leave a required field blank or invalid
- **WHEN** a user attempts to confirm with a blank title or a missing or invalid date
- **THEN** the dialog indicates which field needs attention and no draft is created

#### Scenario: Cancel the clone
- **WHEN** a user cancels the dialog before confirming
- **THEN** no draft is created and any existing unsaved gig edits remain in place

#### Scenario: Decline to discard unsaved edits
- **WHEN** a user confirms the clone options but declines to discard unsaved gig edits
- **THEN** no draft is created and the unsaved edits remain in place

### Requirement: Cloning preserves reusable gig details without changing the source
The system SHALL preserve the existing cloning behaviour for other reusable gig details and SHALL use the title and date chosen in the dialog. The dialog SHALL offer **Copy expenses** only when the source has expenses and SHALL leave it unchecked by default. The system SHALL omit invoice linkage and receipt attachments from the clone and SHALL NOT modify the source gig.

#### Scenario: Clone a gig with copied expenses
- **WHEN** a user chooses to copy expenses and confirms the clone
- **THEN** the clone retains the source gig's other reusable details and expense descriptions and amounts, uses the chosen title and date, has no invoice linkage or receipt attachments, and the source gig remains unchanged

#### Scenario: Clone a gig without copied expenses
- **WHEN** a user confirms the clone with **Copy expenses** unchecked or the source gig has no expenses
- **THEN** the clone retains the source gig's other reusable core details, uses the chosen title and date, has no expenses or invoice linkage, and the source gig remains unchanged
