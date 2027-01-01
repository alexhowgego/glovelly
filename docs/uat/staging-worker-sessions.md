# Testing on staging

Most staging features are ready when you sign in. Start a test session when you need Glovelly to do work in the background:

| If you're testing… | The background job checks… |
| --- | --- |
| Gig changes reaching Google Calendar | Every 5 minutes |
| Recovery of pending document or gig intake after you've left the page | Every 5 minutes |
| Scheduled invoice or gig status changes | Every 15 minutes |

1. Sign in to staging and open **Profile → Staging tools**.
2. If the session is idle, click **Start test session**. If it is already active, check the end time and use the same session.
3. Close the modal and carry on from your workspace. Allow time for the next scheduled check. A session is shared by staging testers and ends automatically after two hours, even if everyone has signed out.

If the window ends before you finish, open Staging tools and start a new one. If you can't see **Staging tools**, ask the person coordinating the test to grant you **Staging Tester** access or to open a window for you. You don't need a Cloud Console account.

Production doesn't use staging test sessions.
