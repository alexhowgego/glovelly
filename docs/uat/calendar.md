# Google Calendar

## Purpose

Use this checklist when changes touch gigs, user settings, Google OAuth, or Calendar sync behavior.

## Preconditions

- You can sign in to the environment being tested.
- Google Calendar OAuth is configured for the environment.
- In staging, [start or join a test session](staging-worker-sessions.md) before checking for Calendar updates.

## Connect Calendar

> **Automation:** Environment/manual UAT: OAuth consent and real Google Calendar connection need an environment check; backend integration rules have API coverage.

### Steps

1. Open user settings.
2. Click `Connect Calendar` and complete the Google OAuth consent flow.
3. Return to user settings.

### Expected Results

The Google Calendar card shows as connected. Glovelly creates or reuses a dedicated `Glovelly Gigs` calendar. Calendar updates are asynchronous and may take a few minutes to appear.

## Gig Eligibility

> **Automation:** Backend automated; manual UAT: `Glovelly.Api.Tests.GoogleCalendarIntegrationModelTests` covers eligibility and sync planning; real Calendar event visibility remains manual.

### Steps

1. Create or identify one `Confirmed` gig, one `Completed` gig, one `Draft` gig, and one `Cancelled` gig.
2. Wait for the scheduled Calendar sync to run. In staging it checks every five minutes during a test session.
3. Open the `Glovelly Gigs` calendar in Google Calendar.

### Expected Results

Confirmed and completed gigs appear as all-day events. Draft and cancelled gigs do not appear. If a previously synced gig is moved to cancelled, its Calendar event is removed during sync.

## Delayed Updates

> **Automation:** Environment/manual UAT: asynchronous worker timing and real Calendar updates need an environment check; queue and processor rules have backend coverage.

### Steps

1. Edit the title, date, venue, or status of a synced gig.
2. Open user settings and review the Google Calendar card.
3. Wait for the scheduled Calendar sync to run.

### Expected Results

The user settings card may show pending Calendar work before the worker runs. The Calendar event updates after the scheduled sync completes; users are not expected to trigger the worker manually from the app.
