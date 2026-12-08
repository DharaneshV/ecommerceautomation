# E-Commerce Order Management System

A .NET 10 API and Angular standalone client for an incremental order-management project.
The overview reports API liveness. The Categories and Products pages support creating,
listing, editing and deleting catalog records. Configure the database before using either page.
Category names are unique. Product names are unique within each category. Move or delete
a category’s products before deleting it. Prices must be positive with at most two decimal places.

## Run locally

Install the .NET 10 SDK and Node 24 with npm. From the repository root:

```sh
dotnet run --project api --no-launch-profile --urls http://127.0.0.1:5070
```

In a second terminal run `cd storefront && npm ci && npm start` and open
http://localhost:4200. The development server proxies requests under /api to the API.

To use SQL Server, set `ConnectionStrings__Commerce` privately for the migration
and API processes. Use an empty project database and a login authorized to apply
schema changes. Run `dotnet tool restore` and `dotnet ef database update --project api`.
The first migration creates Categories with an integer key and a unique name.
GET /api/health returns online while GET /api/ready returns HTTP 200 when the database
is reachable and HTTP 503 when unavailable.

## Independent checks

| Gate | Command from the repository root |
| --- | --- |
| API build | `dotnet build api -c Release` |
| API tests | `dotnet test tests -c Release` |
| Client build | `cd storefront && npm ci && npm run build` |
| Client tests | `cd storefront && npm ci && npm test -- --watch=false` |

See [the milestone tracker](PROGRESS.md) and [coding-agent instructions](AGENTS.md).
