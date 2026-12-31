# Staging Worker Test Sessions Specification

## Purpose
Allow authorised testers and CI to enable scheduled staging jobs for a shared, time-limited testing window.

## Requirements

### Requirement: Staging testers can open a test session inside the app
In staging, Glovelly SHALL expose **Profile → Staging tools** only to an active user with `StartStagingTestSession`. The modal SHALL show idle or active state, expiry when active, and the three job cadences. Opening and closing it SHALL preserve the current workspace and URL. Session state SHALL NOT add a banner, badge or layout change to any workspace, and the staging control and session API SHALL be unavailable in production. Any local simulation SHALL be development-only and SHALL NOT write hosted session state or launch jobs.

#### Scenario: Tester starts a session without leaving their workspace
- **WHEN** an authorised tester opens Staging tools, starts a session, closes the modal and later reopens it
- **THEN** the current workspace and URL stay the same and the modal shows the authoritative shared expiry

#### Scenario: Status is unavailable
- **WHEN** the modal cannot obtain or update authoritative state
- **THEN** it explains the error inline and does not report an unconfirmed active session

#### Scenario: Production is accessed by a privileged user
- **WHEN** a user with the tester permission signs in to production or requests the session API there
- **THEN** the menu entry is absent and the API cannot read or start a session

### Requirement: Test sessions are shared and bounded
The staging system SHALL maintain no more than one active session across browser and CI callers. It SHALL authorise each request, protect browser mutations against cross-site requests, and determine a two-hour expiry using server time. A start during an active window SHALL return the existing expiry without extending it. Requests SHALL NOT select jobs, arguments, environments or session duration. A new session SHALL have an audit record identifying its starter, source and timestamps.

#### Scenario: Two testers race with a CI run
- **WHEN** authorised users and CI request a start concurrently while staging is idle
- **THEN** one session is created and all successful calls report the same expiry, with only one logical start recorded

#### Scenario: A signed-in user without permission attempts a direct start
- **WHEN** an authenticated but unauthorised user calls the session API
- **THEN** the request is denied without exposing session state or changing it

#### Scenario: A browser sends a cross-site start request
- **WHEN** a website tries to start a window using a tester's browser session
- **THEN** the request is rejected and no window opens

#### Scenario: A session expires while all callers are offline
- **WHEN** server time reaches the expiry with no browser or CI run connected
- **THEN** the window becomes idle without a cleanup action and the next authorised start can open a new two-hour window

### Requirement: Staging dispatch is gated before Cloud Run Jobs start
Staging scheduled dispatch SHALL launch jobs only for a verified, unexpired window. It SHALL target only the existing staging Calendar sync and intake recovery jobs every five minutes and business lifecycle job every fifteen minutes. The application and testers SHALL NOT have job launch or configuration authority for this feature. Dispatch SHALL suppress duplicate launches for the same job and slot, SHALL NOT backfill missed slots, and SHALL NOT require Postgres for idle ticks. Existing production scheduling SHALL remain unchanged.

#### Scenario: Idle, expired or unreadable window
- **WHEN** a schedule tick occurs without a valid active window
- **THEN** no Cloud Run Job is launched and the idle check does not open Postgres

#### Scenario: Scheduler redelivers an active slot
- **WHEN** an active scheduled slot is processed more than once
- **THEN** the dispatcher makes at most one launch attempt per due job for that slot

#### Scenario: Window expires after work begins
- **WHEN** a staging job has already been submitted and the window expires
- **THEN** the job can finish and no subsequent slot launches a job until a new window opens

#### Scenario: Staging deploys again after cutover
- **WHEN** a staging deployment updates the worker jobs
- **THEN** it does not recreate a direct schedule that bypasses the window

### Requirement: Testers are told when a session is needed
Glovelly SHALL provide a clear tester-facing explanation, accessible from the modal and staging preview handoff, of scheduled Calendar propagation, intake recovery and business lifecycle advancement. It SHALL explain how to start a window, its shared two-hour expiry, and how to resume testing after expiry without using Cloud Console.

#### Scenario: A tester follows an affected staging journey
- **WHEN** a tester reads the staging testing instructions for Calendar, intake recovery or lifecycle testing
- **THEN** they can identify whether the journey needs a session and how to start one before expecting background work
