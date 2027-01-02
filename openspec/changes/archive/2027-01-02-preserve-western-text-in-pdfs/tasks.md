## 1. PDF text encoding

- [x] 1.1 Add shared PDF text preparation and literal-string encoding that composes accents for PDF output only, emits WinAnsi text as ASCII-safe PDF source, escapes literal-string delimiters, and substitutes `?` for unsupported characters.
- [x] 1.2 Use the encoder and declare WinAnsi for both Helvetica fonts in the invoice and expense statement renderers.

## 2. Regression verification

- [x] 2.1 Extend existing invoice PDF tests to cover an em dash in the gig-derived description and line items through generation, issuance, and explicit regeneration. Also exercise supported accented text and smart punctuation in names or descriptions.
- [x] 2.2 Extend existing expense statement PDF tests to cover the em dash in the gig heading and receipt appendix, and supported accents and punctuation in venues or receipt filenames.
- [x] 2.3 Verify ordinary ASCII titles, PDF literal-string escaping, a decomposed accent, and mixed supported and unsupported text. Verify that the source text is unchanged.
- [x] 2.4 Generate both document types through their usual paths and use a PDF reader to verify visible and copied text for the original em dash and representative accents, punctuation, and symbols. Record expected and actual examples for #267 and run `dotnet test --solution glovelly.sln --max-parallel-test-modules 1`.

## 3. Release notes

- [x] 3.1 Add a user-facing entry under Unreleased in `CHANGELOG.md`.

## Verification for #267

Checked the PDFs returned by the invoice and expense statement endpoints. macOS PDFKit rendered all three pages and returned the expected strings as selectable text:

| Location | Expected | Observed |
| --- | --- | --- |
| Regenerated invoice description and fee line | `Winter Concert — Late Set` | `Winter Concert — Late Set` in both |
| Expense statement gig heading and receipt appendix | `Winter Concert — Late Set` | `Winter Concert — Late Set` in both |
| Invoice venue text | `Café (East) \ ?? £25` | `Café (East) \ ?? £25` |
| Expense statement venue and receipt filename | `Beyoncé O’Connor Studio`, `Café–receipt.pdf` | Both preserved |

Before the change, both renderers wrote the example title as `Winter Concert ? Late Set`.
