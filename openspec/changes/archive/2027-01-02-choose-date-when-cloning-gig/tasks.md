## 1. Shared confirmation dialog

- [x] 1.1 Extract the compact native modal shell and responsive action layout from `InvoiceActionConfirmation`. Keep accessible labelling, Escape handling, and focus restoration in the shared shell.
- [x] 1.2 Migrate invoice confirmation to the shared shell and verify its existing controls, busy and error states, and focus return from invoice details.

## 2. Gig cloning

- [x] 2.1 Open clone options for the selected saved gig with required title and native date inputs prefilled with its saved values and an unchecked expense option only when expenses exist.
- [x] 2.2 Move the unsaved-edit check to confirmation and pass the chosen title, date, and expense flag to the existing clone request. Guard duplicate submissions, keep errors inline while the dialog stays open, and preserve session handling, the success notification, and the handoff to the saved draft editor.

## 3. Verification and release notes

- [x] 3.1 Update the existing cloning browser coverage for the confirmation step. Preserve the source-status matrix and cover the original and changed titles and dates in the saved draft, plus cancellation without a create request.
- [x] 3.2 Update the cloning journey in `docs/uat/pre-merge-regression.md` to cover required title and date validation, unsaved-edit protection, both expense choices, focus return, and dialog use at mobile and tablet widths. Include inline failure and success notification checks.
- [ ] 3.3 Add an Unreleased entry in `CHANGELOG.md`. Run frontend tests, lint, and build locally; run browser UAT through Ubuntu CI.
