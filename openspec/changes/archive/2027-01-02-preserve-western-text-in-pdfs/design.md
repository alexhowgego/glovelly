## Context

`InvoicePdfRenderer` and `ExpenseStatementPdfRenderer` each build a PDF with standard Helvetica and Helvetica-Bold. Both interpolate text into PDF literal strings, then serialize the document as ASCII. Investigation showed `Winter Concert ? Late Set` directly in the content streams for draft and issued invoices, expense statements, and the receipt appendix. The hyphenated control title came through unchanged. The same text-writing boundary handles names, venues, descriptions, and receipt filenames.

Invoice generation, issuance, and explicit regeneration use the same renderer; invoice preview and download read the stored artifact. Expense statement download renders the request on demand.

## Goals / Non-Goals

**Goals:**

- Preserve printable WinAnsi characters in both rendered glyphs and extracted PDF text, including common accents, typographic punctuation, and symbols.
- Apply one text-encoding rule to both renderers while preserving PDF layout, invoice watermarking, and document publication behavior.

**Non-Goals:**

- General Unicode font coverage, font embedding, and typography or layout redesign.
- Backfilling invoice PDFs or changing persisted user input or invoice text snapshots.

## Decisions

- **Pair the page fonts with an explicit PDF encoding.** Declare `/WinAnsiEncoding` for both Helvetica font resources in both renderers. At the text-writing boundary, use a shared helper that encodes text into matching WinAnsi bytes and escapes PDF literal-string syntax before those bytes are emitted as ASCII-safe PDF source. For example, U+2014 maps to byte `0x97`, which can be emitted as `\227` inside the literal string. This lets the builders keep ASCII serialization, stream lengths, and cross-reference offset calculations. Writing raw UTF-8 would still mismatch the font's byte encoding; substituting a hyphen would lose the original punctuation.
- **Normalize for PDF output only.** Use Unicode NFC so a base letter followed by a combining accent renders like the supported precomposed character. Apply it within rendering; do not write that text back to the source or invoice snapshot. Use `?` for unmappable characters so surrounding supported text can still be rendered and copied.
- **Keep the existing renderers and document workflows.** Limit sharing to text preparation, encoding, and escaping. A renderer with embedded fonts, broader glyph coverage, and Unicode extraction would better serve international scripts, but is a separate change. Existing explicit regeneration can produce corrected output from the invoice's stored text.

## Risks / Trade-offs

- WinAnsi cannot represent all text, including many Latin extended letters, non-Latin scripts, and emoji → verify fallback explicitly and scope the feature to printable WinAnsi, rather than promising support for all accented names.
- PDF syntax and font encoding must agree → preserve escaping for backslashes and parentheses, and verify output in a PDF reader as well as through automated regression checks.
- Existing invoice previews and downloads use stored bytes → verify the corrected result after explicit regeneration; previously delivered copies are unaffected.

## Migration Plan

Deploy with the normal application release. No data migration or automatic regeneration is needed. A rollback changes future generation only; it does not modify stored PDFs.
