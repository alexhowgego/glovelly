## Context

`useGigsWorkspace` currently guards unsaved edits, optionally asks about expenses via a browser prompt, then creates a draft with `POST /gigs` using the selected gig's saved title and date. A successful response lets the workspace reveal the new gig and open its editor. `InvoiceActionConfirmation` already uses a compact native modal with Escape handling and focus restoration.

## Goals / Non-Goals

**Goals:**

- Let users set the title and date and opt into copying expenses before creating a draft, using the same flow on desktop, tablet, and mobile.
- Share compact modal behavior with the invoice confirmation while keeping workflow-specific state with each caller.

**Non-Goals:**

- A dedicated **Use today** shortcut, a custom date picker, or additional clone options.
- A clone-specific endpoint, storage changes, or changes to when the draft is first saved.

## Decisions

1. **Prefill required title and date fields.** Match the gig editor with a text input for **New gig title** and a native date input for **New gig date**, initialized from the saved source on each open. Require a nonblank title and trim surrounding whitespace on submission. Carry the date-only `YYYY-MM-DD` value through to the creation payload without converting it to a timestamp. Prefilling makes keeping both original values as easy as confirming.
2. **Extract the compact dialog shell from `InvoiceActionConfirmation`.** Share native modal opening and closing, accessible labelling, Escape handling, focus return, and the compact responsive layout. Keep invoice-specific controls, clone options, validation, and submission in their own workflows. Reusing the shell avoids maintaining two copies of modal behavior; folding both into a generic options form would couple unrelated workflows.
3. **Separate opening options from creating the clone.** In the Gigs workspace, tie the dialog to the saved source gig and reset the options each time. Use the existing unsaved-edit guard on confirmation so opening and cancelling the dialog leaves the editor alone. If the user declines to discard changes, do not submit. Use the existing clone request and reveal flow with the chosen title, date, and expense flag. Preserve the current copy rules, including omission of receipt attachments and invoice links.
4. **Keep the confirmation visible while the request runs.** Prevent repeat submissions and dismissal while the request is in flight. Show a recoverable creation error inline and retain the options; use the existing session-expiry handling. On success, close the dialog, keep the success notification, and hand off to the new draft editor.

## Risks / Trade-offs

- **Native date controls differ across devices.** Check that the field and actions fit at narrow and tablet widths and that choosing today's date is practical even without a native shortcut.
- **Shared modal behavior affects invoices.** Preserve existing invoice confirmation behavior, including busy and error handling and focus when launched from invoice details. Extend the existing checks where needed to cover the shared behavior.
- **Changing the title or date may put the draft outside active filters.** Keep the existing reveal and filter adjustment path so the saved draft still opens.
