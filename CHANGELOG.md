# Changelog

Notable changes to the Glovelly app and API. Stable release tags use
`vMAJOR.MINOR.PATCH` and take their notes from the top numbered section.

## [Unreleased]

## [1.0.2] - 2027-01-02

- Choose a title, date, and whether to copy expenses before creating a draft with **Clone gig**.
- Open **What’s new** next to the version without shifting the footer. Preview the same dialog in staging and local development.
- Em dashes, common Western accents, and symbols like £ now display and copy correctly in generated invoice and expense statement PDFs.

## [1.0.1] - 2027-01-01

### Changed

- See the running version and its release notes under **What’s new** in the signed-in footer.
- Production releases use a version tag and the exact image that passed staging checks. GitHub publishes the notes after production smoke tests pass.
- Protect the container images used by deployed services and worker jobs from registry cleanup.
- Refresh the .NET SDK and runtime, backend packages, and frontend dependencies across the app, landing site, and guide

### Staging

- Authorised testers can open a shared two-hour worker session from **Profile → Staging tools**. Scheduling for Calendar sync, intake recovery, and lifecycle jobs stays idle outside a session. Production schedules are unchanged.

## [1.0.0] - 2026-12-27

Adopted production baseline at `c6ee3c4`. The tag records an existing
deployment and does not trigger a new release.

- Plan entitlements and invoice allowances, with separate licence administration.
- Capability-based administration.
- Watermarked draft invoice PDFs.
