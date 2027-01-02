## Why

Both PDF renderers serialize text as ASCII, so they lose accents, typographic punctuation, and currency symbols in user-entered text. The em dash reported in [#267](https://github.com/alexhowgego/glovelly/issues/267) reproduces in invoices and expense statements, including the receipt appendix, and the same encoding affects names, venues, descriptions, and receipt filenames.

## What Changes

- Preserve common Western accents, punctuation, and symbols in visible and selectable text across newly generated invoice and expense statement PDFs. The supported repertoire is printable WinAnsi text, including canonically equivalent accent sequences where the composed form is supported.
- Keep ASCII text rendering as before and leave stored text unchanged. Characters outside the supported repertoire retain a readable replacement fallback; full Unicode font coverage is outside this change.
- Use the existing explicit regeneration flow to produce corrected bytes for previously generated invoices when needed.

## Capabilities

### New Capabilities

- `western-pdf-text-fidelity`: Preserve supported Western text in generated invoices and expense statements, including the receipt appendix.

### Modified Capabilities

## Impact

- Backend invoice and expense statement PDF rendering and their existing tests.
- No API, persistence schema, or PDF dependency changes are expected.
