## 1. PDF text encoding

- [ ] 1.1 Add shared PDF text preparation and literal-string encoding that composes accents for PDF output only, emits WinAnsi text as ASCII-safe PDF source, escapes literal-string delimiters, and substitutes `?` for unsupported characters.
- [ ] 1.2 Use the encoder and declare WinAnsi for both Helvetica fonts in the invoice and expense statement renderers.

## 2. Regression verification

- [ ] 2.1 Extend existing invoice PDF tests to cover an em dash in the gig-derived description and line items through generation, issuance, and explicit regeneration. Also exercise supported accented text and smart punctuation in names or descriptions.
- [ ] 2.2 Extend existing expense statement PDF tests to cover the em dash in the gig heading and receipt appendix, and supported accents and punctuation in venues or receipt filenames.
- [ ] 2.3 Verify ordinary ASCII titles, PDF literal-string escaping, a decomposed accent, and mixed supported and unsupported text. Verify that the source text is unchanged.
- [ ] 2.4 Generate both document types through their usual paths and use a PDF reader to verify visible and copied text for the original em dash and representative accents, punctuation, and symbols. Record expected and actual examples for #267 and run `dotnet test --solution glovelly.sln --max-parallel-test-modules 1`.

## 3. Release notes

- [ ] 3.1 Add a user-facing entry under Unreleased in `CHANGELOG.md`.
