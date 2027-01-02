# Western PDF Text Fidelity

## Purpose

Preserve supported Western text in invoice and expense statement PDFs and provide a readable fallback for unsupported characters without changing stored source text.

## Requirements

### Requirement: Generated PDFs preserve supported Western text

Newly generated invoice and expense statement PDFs SHALL preserve printable WinAnsi characters in rendered and selectable text, including common Western accents, punctuation, and currency symbols wherever those characters appear. Canonically equivalent character sequences SHALL render and extract in their composed form when that form is supported. PDF generation SHALL leave stored source text unchanged.

#### Scenario: Draft or issued invoice includes a gig title with an em dash

- **WHEN** a draft or issued invoice PDF is generated with `Winter Concert — Late Set` in its invoice description or a generated line item
- **THEN** the PDF SHALL show and retain `Winter Concert — Late Set` as selectable text wherever that title appears

#### Scenario: Existing invoice PDF is explicitly regenerated

- **WHEN** a user regenerates an existing invoice PDF and its invoice text contains a gig title with an em dash
- **THEN** the replacement PDF SHALL retain the original em dash in the rendered and selectable text

#### Scenario: Expense statement includes a gig title with an em dash

- **WHEN** an expense statement PDF includes a gig titled `Winter Concert — Late Set`
- **THEN** its gig heading and any included receipt appendix entry for that gig SHALL show and retain `Winter Concert — Late Set` as selectable text

#### Scenario: Names, venues, descriptions, and receipt filenames contain supported characters

- **WHEN** invoice or expense statement fields contain supported text such as `Beyoncé O’Connor`, `Café`, `£25`, or `Café–receipt.pdf`
- **THEN** the PDF SHALL display those characters in the relevant fields and retain them in selectable text

#### Scenario: A supported accent is entered as a combining character

- **WHEN** a name or description contains `Cafe` followed by a combining acute accent on the final `e`
- **THEN** the PDF SHALL display and return `Café` in selectable text, while the stored source text SHALL retain its original sequence

#### Scenario: Ordinary titles continue to render

- **WHEN** an invoice or expense statement PDF is generated for a gig titled `Winter Concert - Late Set`
- **THEN** the PDF SHALL retain `Winter Concert - Late Set` wherever that title appears

### Requirement: Unsupported characters do not prevent PDF generation

When invoice or expense statement text contains characters outside the supported repertoire after canonical composition, the renderer SHALL substitute `?` for unsupported characters while preserving the surrounding supported text.

#### Scenario: Text combines supported and unsupported characters

- **WHEN** an invoice or expense statement includes `Café — 東京`
- **THEN** the PDF SHALL generate successfully and display `Café — ??`, while the stored source text SHALL retain `Café — 東京`
