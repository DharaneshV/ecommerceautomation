# Revision milestones

Run one milestone at a time. Days indicate sequence. The owner-approved sprint schedule is active.

| Day | State | Acceptance evidence required |
| --- | --- | --- |
| 1 · Foundation | Verified | Build the API and routed UI, run HTTP and component tests, apply the initial migration to SQL Server, and verify the UI through the API with a ready database. |
| 2 · Catalog | Verified | Create, edit, list and delete categories and products through the UI. Assert database relationships, duplicate names, rejected prices and unknown IDs. |
| 3 · Identity | Verified | Register and sign in a customer. Verify hashed credentials, token expiry, role-restricted API operations and navigation for both roles. |
| 4 · Browse and cart | Verified | Search, filter, sort and page a catalog fixture. Add, change and remove cart lines. Test totals, repeated additions and stock limits. |
| 5 · Orders | Verified | Submit a validated checkout, simulate payment success and decline, and inspect order history. Test rollback, cancellation and persisted totals. |
| 6 · Administration | Verified | Adjust stock as an administrator. Check dashboard aggregates against seeded records and reject inconsistent adjustments. |
| 7 · Regression | Planned | Run customer and admin journeys against SQL Server. Exercise API failures and loading states, review query plans, accessibility and coverage. |
| 8 · Release review | Planned | Fix recorded regressions, rerun all gates and reproduce setup and both demo journeys from the release notes on a fresh checkout. |

### Foundation run evidence

Both release builds passed. The API HTTP suite passed 2/2 tests and the Angular
route suite passed 2/2. A clean npm install and a headless Chromium visit to
the running storefront rendered the online response from the real API through
the development proxy. The readiness endpoint returned 503 without a database.
EF generated idempotent SQL containing the category table and unique name index.
The disposable SQL Server job applied the initial migration, checked the unique
index and observed HTTP 200 from the running API. [Day 1 database evidence](https://github.com/DharaneshV/ecommerceautomation/actions/runs/47812717672/job/146606997353).

### Catalog run evidence

Both release builds passed. The HTTP suite passed 11 tests using a relational
fixture for catalog behavior. Four Angular tests passed, covering the home and
catalog routes. The pull request SQL Server job applied both migrations and
verified both catalog pages in Chromium against the running API, including persisted edits, duplicate names, invalid prices and restricted category deletion. [Day 2 verification](https://github.com/DharaneshV/ecommerceautomation/actions/runs/47987881900).

### Identity run evidence

The API release build and all 16 API tests passed. Tests verified the stored
hash with the password hasher, duplicate-email handling, valid sign-in, expired
token rejection and authorization on all six catalog mutations. The Angular
release build and seven tests passed. Chromium registered and signed in a
customer, followed the customer route guard, signed out, then signed in as an
administrator and completed catalog CRUD against disposable SQL Server 2022.
[Identity verification](https://github.com/DharaneshV/ecommerceautomation/actions/runs/48230381107).

### Browse and cart evidence

Both release builds passed, alongside 21 API tests and eight Angular tests.
The API suite checked stable ID tie-breaks, combined filters, ownership isolation,
positive quantities, stock limits and database-priced totals. Chromium verified
two equal-price pages, filtered product details and the customer cart against
disposable SQL Server. Adding a 3.25 item twice produced one line totaling 6.50
after reload. A rejected over-stock change preserved that total, changing the
quantity to three produced 9.75, and removal persisted after reload.
[Verification run](https://github.com/DharaneshV/ecommerceautomation/actions/runs/48474236174).

Stock defaults to zero for existing and newly created products. The database
fixture supplies available stock for the browser check. Cart edits do not reserve
or deduct inventory.

### Checkout and orders evidence

Both release builds, 22 API tests and nine Angular tests passed. On disposable
SQL Server, Chromium submitted an invalid address, a simulated decline and an
approval from the cart. The decline preserved stock and cart contents. Approval
cleared the cart and deducted stock. History retained the 3.25 purchase price
after a catalog edit to 8.00. Cancellation of a placed order with an approved
payment reversed the simulation and restored stock once. A second cancellation
returned 409. Two authenticated customers raced for the last unit: one received
201, the other 409 and retained their cart. The API suite also injected a payment
insert failure in SQLite and checked rollback of the order, stock and cart.
[SQL Server and browser verification](https://github.com/DharaneshV/ecommerceautomation/actions/runs/48714414593/job/149745292069).

### Administration evidence

The SQL Server upgrade preserved a prior-schema stock value of three, created an
inventory row for every fixture product, and removed the old stock column.
Both release builds, 24 API tests and 11 Angular tests passed. Chromium adjusted
three units to one at reorder level one, saw the Low alert, and confirmed a
rejected reduction preserved the balance after reload. The dashboard reported
1.00 in sales, two orders, 16 products and four customers. Checkout and
cancellation regressions passed. In a synchronized last-unit race, the admin
reduction returned 204 and checkout returned 409. Stock finished at zero, with
the customer's cart preserved and no order created.
[SQL Server and Chromium evidence](https://github.com/DharaneshV/ecommerceautomation/actions/runs/48931590403/job/150494917763).
