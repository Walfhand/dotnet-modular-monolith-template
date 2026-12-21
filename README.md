# .NET Modular Monolith Template

Build a .NET 11 API with a domain per module, QuickApi v3 endpoints, Wolverine handlers, EF Core and PostgreSQL. The Sales module demonstrates one complete workflow. [AGENTS.md](AGENTS.md) describes the rules for extending it and the checks to run when renaming the project.

## Run locally

Create a repository from this template and clone it. With Docker Compose installed, run

```sh
cp .env.example .env
docker compose up --build
```

Open [Scalar](http://127.0.0.1:8080/scalar) or the [OpenAPI document](http://127.0.0.1:8080/openapi/v1.json). For React, Compose and Playwright together, use the [full-stack template](https://github.com/Walfhand/dotnet-react-fullstack-template).

## Try a concurrent edit

Create an order and inspect its `Location` and `ETag` headers.

```sh
curl -i http://127.0.0.1:8080/api/v1/orders \
  -H 'Content-Type: application/json' \
  -d '{"orderLines":[{"productId":7,"quantity":2}]}'
```

Use the returned order ID in place of `<id>`. Send the quoted ETag from the GET in the next request.

```sh
url='http://127.0.0.1:8080/api/v1/orders/<id>'
curl -i "$url"
curl -i -X PATCH "$url/lines" \
  -H 'Content-Type: application/json' -H 'If-Match: "1"' \
  -d '{"orderLines":[{"productId":7,"quantity":3}]}'
```

PATCH replaces all lines. An empty array clears them. A successful edit returns 204 with the current ETag. Reuse an outdated version and the API returns 412 without changing the order. The server accepts requests without `If-Match`, so clients should supply it for each edit. Validation and concurrency failures use `application/problem+json` with stable error codes.

## Follow the code

| Location | Responsibility |
| --- | --- |
| [Sales domain](src/Api/Modules/Sales/Domain) | Typed IDs and quantities, aggregate invariants and C# union outcomes |
| [Order features](src/Api/Modules/Sales/Features/Orders) | QuickApi routes, Wolverine commands and queries, HTTP response mappings |
| [Contracts](src/Api/Modules/Sales/Contracts) | Public read API for other modules |
| [Sales infrastructure](src/Api/Modules/Sales/Infrastructure) | Query implementation and mappings in the `sales` schema |
| [Engine](src/Engine) | Transactions, domain reactions, outbox, version checks and exception handling |
| [Architecture tests](tests/Api.Tests.Unit/ArchitectureTests.cs) | Module boundaries, contracts, schemas and slice dependencies |

The host applies migrations on startup. The Sales migration moves the original order tables and preserves line IDs. When adapting the example, use a new migration for any database already in use.

## Check changes

Install the .NET 11 SDK. The unit suite runs without Docker. The full suite uses PostgreSQL through Testcontainers.

```sh
dotnet tool restore
dotnet test tests/Api.Tests.Unit
dotnet test BackendTemplate.slnx
dotnet ef migrations has-pending-model-changes --project src/Api
make mutation-test
```

Set `ClientOrigin` to the browser application's origin when running the API separately. The sample order routes are public. Configure JWT validation and endpoint policies before exposing protected data.
