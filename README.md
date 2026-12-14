# E-Commerce Order Management System

Customers browse a catalog, maintain a persistent cart, simulate checkout and review or cancel their orders. Administrators manage the catalog, inventory, sales reports and eligible order cancellations. Start with the [two-role demo and screenshots](docs/demo/README.md).

The API uses ASP.NET Core 10, EF Core 10, SQL Server 2022, password hashing and signed JWTs. The Angular 21 standalone storefront uses reactive forms, Signals and RxJS. xUnit exercises HTTP endpoints, Vitest exercises Angular, and Playwright drives Chromium against disposable SQL Server.

## Run from a clean checkout

Use Bash, Git, Docker with Linux containers capable of running SQL Server 2022, the .NET 10 SDK, Node 24, npm, OpenSSL and curl. Use fresh database storage and available ports 1433, 5070 and 4200. For the exact review snapshot, use the head SHA shown on [draft PR #3](https://github.com/DharaneshV/ecommerceautomation/pull/3).

```bash
git clone --branch automation/sprint https://github.com/DharaneshV/ecommerceautomation.git
cd ecommerceautomation
git rev-parse HEAD
# Optional: git switch --detach <reviewed-head-sha>

export MSSQL_SA_PASSWORD="Aa1!$(openssl rand -hex 24)"
export Auth__SigningKey="$(openssl rand -base64 32)"
docker run -d --rm --name commerce-demo -p 127.0.0.1:1433:1433 \
  -e ACCEPT_EULA=Y -e MSSQL_PID=Developer -e MSSQL_SA_PASSWORD \
  mcr.microsoft.com/mssql/server:2022-latest
export SQLCMDPASSWORD="$MSSQL_SA_PASSWORD"
sql() { docker exec -e SQLCMDPASSWORD commerce-demo /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -C -b "$@"; }
for attempt in {1..60}; do sql -Q 'SELECT 1' >/dev/null 2>&1 && break; sleep 2; done
sql -Q 'SELECT @@VERSION'

export ConnectionStrings__Commerce="Server=127.0.0.1;Database=CommerceDemo;User ID=sa;Password=$MSSQL_SA_PASSWORD;TrustServerCertificate=True"
dotnet restore api
dotnet tool restore
dotnet ef database update --project api
dotnet run --project api --no-launch-profile --urls http://127.0.0.1:5070
```

In a second terminal, from the same checkout:

```bash
curl -fsS http://127.0.0.1:5070/api/ready
cd storefront
npm ci
npm start
```

Open **http://localhost:4200**. The Angular development server proxies `/api/**` to port 5070. Readiness returns HTTP 200 with `{"status":"ready"}` when the configured database is reachable. A fresh database has no accounts or catalog data. Follow the walkthrough to populate it. To discard this local demo after evaluation, stop both development processes and run `docker stop commerce-demo`; the disposable container has no persistent volume.

| Environment variable | Purpose |
| --- | --- |
| `ConnectionStrings__Commerce` | SQL Server connection used by the API and migration process. For another server, supply its server, database, login and private password. The loopback demo uses a self-signed certificate. |
| `Auth__SigningKey` | Base64-encoded key of at least 32 random bytes. Keep it private and stable across processes that validate the same tokens. Without it, an API restart invalidates sessions. |
| `MSSQL_SA_PASSWORD`, `SQLCMDPASSWORD` | Disposable SQL Server container and local administration only. The commands generate a fresh password per demo. |

## API guide

Paths below are relative to `/api`. For authenticated requests use the login response's access token in the `Authorization: Bearer <token>` header. Tokens expire after 30 minutes. Registration always creates a Customer. Error bodies use ProblemDetails with a request reference.

| Access | Operations |
| --- | --- |
| Public | `GET /health`, `GET /ready`; `POST /auth/register` and `POST /auth/login` with email and password; authenticated users can call `GET /auth/me`. |
| Catalog reads | `GET /categories`, `/categories/{id}`, `/products`, `/products/{id}`; `GET /browse` accepts keyword, categoryId, minPrice, maxPrice, sort, page and pageSize. Sort values are name, name-desc, price and price-desc. |
| Admin catalog | POST a category or product to its collection; PUT or DELETE by ID. Products require a name, positive price with at most two decimals, and an existing categoryId. |
| Customer cart | `GET /cart`; POST or PUT `/cart/items/{productId}` with a positive quantity to add or replace a line quantity; DELETE removes it. Prices and ownership come from the server. |
| Customer orders | `POST /orders` with deliveryAddress (8–300 trimmed characters) and simulation (approve or decline); `GET /orders`, `GET /orders/{id}`, `POST /orders/{id}/cancel`. History and details are scoped to the signed-in customer. |
| Admin inventory | `GET /admin/inventory`; `POST /admin/inventory/{id}/adjust` with signed delta; `PUT /admin/inventory/{id}/threshold` with nonnegative reorderLevel. |
| Admin dashboard | `GET /admin/dashboard` returns totals, order counts by status, product sales and inventory alerts. |
| Admin orders | `GET /admin/orders`, `GET /admin/orders/{id}`, `POST /admin/orders/{id}/cancel`. Only Placed orders with Approved payments can move to Cancelled/Reversed. A stale or repeated cancellation returns 409. Shipping, arbitrary status edits and real payment processing are unsupported. |

Sales sums approved payments on non-cancelled orders. Product sales use purchased quantities and purchase-time prices. Order counts include cancelled orders. Customer counts exclude administrators. Stock alerts distinguish zero stock from positive stock at or below the reorder level.

## Verification

From the repository root run the checks below. Each SQL Server job starts from a fresh checkout of the PR head. One migrates an empty database directly to the latest schema. The other seeds a nonempty prior schema and verifies inventory backfill before running the same browser journeys and integrity checks.

```bash
dotnet build api -c Release
dotnet test tests -c Release
(cd storefront && npm ci && npm run build && npm test -- --watch=false)
```

See the [CI workflow](.github/workflows/checks.yml), [milestone evidence](PROGRESS.md) and [agent instructions](AGENTS.md).
