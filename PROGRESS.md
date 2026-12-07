# Revision milestones

Run one milestone at a time. Days indicate sequence. Scheduling awaits owner activation.

| Day | State | Acceptance evidence required |
| --- | --- | --- |
| 1 · Foundation | In progress | Build the API and routed UI, run HTTP and component tests, apply the initial migration to SQL Server, and verify the UI through the API with a ready database. |
| 2 · Catalog | Planned | Create, edit, list and delete categories and products through the UI. Assert database relationships, duplicate names, rejected prices and unknown IDs. |
| 3 · Identity | Planned | Register and sign in a customer. Verify hashed credentials, token expiry, role-restricted API operations and navigation for both roles. |
| 4 · Browse and cart | Planned | Search, filter, sort and page a catalog fixture. Add, change and remove cart lines. Test totals, repeated additions and stock limits. |
| 5 · Orders | Planned | Submit a validated checkout, simulate payment success and decline, and inspect order history. Test rollback, cancellation and persisted totals. |
| 6 · Administration | Planned | Adjust stock as an administrator. Check dashboard aggregates against seeded records and reject inconsistent adjustments. |
| 7 · Regression | Planned | Run customer and admin journeys against SQL Server. Exercise API failures and loading states, review query plans, accessibility and coverage. |
| 8 · Release review | Planned | Fix recorded regressions, rerun all gates and reproduce setup and both demo journeys from the release notes on a fresh checkout. |

### Foundation run evidence

Both release builds passed. The API HTTP suite passed 2/2 tests and the Angular
route suite passed 2/2. A clean npm install and a headless Chromium visit to
the running storefront rendered the online response from the real API through
the development proxy. The readiness endpoint returned 503 without a database.
EF generated idempotent SQL containing the category table and unique name index.
Applying that migration and observing a 200 readiness response remain open:
the development environment's SQL Server image pull returned Forbidden.
