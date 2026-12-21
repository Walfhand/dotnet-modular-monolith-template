# Working on the .NET backend

Read the parent guide and any more specific guide for the files you touch. When creating a project, keep these rules, the engine and its tests. Replace Sales with the first real use case and its tests. Adjust namespaces, project references, embedded test sources, Docker, CI and commands together. Check the architecture tests against the renamed code. Keep applied migrations intact.

## Start with the domain

1. Identify the owning module, invariant, failure cases and observable acceptance criteria. Write a failing domain test first. If a new public type does not compile yet, add its smallest skeleton and observe the expected functional failure. Implement, refactor and repeat for each rule.
2. Once domain cases pass, write a failing integration test through the public entry point before implementing the slice. Check the resulting state in a fresh scope, including the absence of partial writes on failure. Use real PostgreSQL for queries, constraints and transactions.
3. Derive tests from `BaseUnitTest` or `BaseIntegrationTest` as applicable. Use xUnit, FluentAssertions and the seeded `Fake` for incidental values. Specify exact boundary values. Name tests `Method_ShouldExpectedBehavior_WhenCondition`.

## Keep each module independent

- Run one API host. Put aggregates, entities, domain events, invariants, value objects and errors in `src/Api/Modules/<Module>/Domain/`. Keep the domain independent of HTTP, EF, Wolverine, features and other modules. Keep reusable technical mechanisms in Engine.
- Use DomainEssentials `AggregateRoot<TId>`, `Entity<TId>`, `IdBase` and `IDomainEvent`. Model meaningful concepts, quantities, units, normalized text and external identifiers as immutable value objects. Group them in focused `*ValueObjects.cs` files. Validate at creation and restrict trusted materialization to persistence. Group related inputs in immutable records with named arguments.
- Express business states with closed C# unions of immutable cases. Store case-specific data on the case and match exhaustively. Convert wire and database representations at the edges.
- Group the QuickApi v3 endpoint, validation, request, command or query and Wolverine handler under `Features/<Feature>/<UseCase>/`. A slice may reference its own module's shared code, never another slice. Register services at the module root via `Add<Module>()`. Services injected into generated Wolverine handlers must be public.
- Expose cross-module reads via public query interfaces and data-only DTOs in `Contracts/`. Use read verbs such as `Get`, `Find`, `List` and `Exists`. Keep implementations inside the owner. Never expose tracked entities, write methods or internal types. Keep dependencies acyclic.
- Communicate writes across modules using public data-only `IIntegrationEvent` records in the publisher's `Contracts/IntegrationEvents/` namespace and folder. Only the publisher maps its domain events. Deduplicate deliveries by business key, enforce uniqueness in PostgreSQL and test concurrent deliveries with different envelope IDs.
- Own a dedicated PostgreSQL schema per module, including child tables. Put EF configurations in `Infrastructure/Persistence/Etcs/` inside the module. Use LINQ and EF operations. No raw SQL in modules. Persist another module's identifier as a scalar with no navigation or database foreign key. Keep shared context and migrations under `src/Api/Infrastructure/Persistence/`.

## Handle requests and transactions

- Use QuickApi verb endpoints with paths relative to `api/v1`. Set access policies on the endpoint. Dispatch through `IMessage`. Keep HTTP decisions in the endpoint. Use typed `Outcome<TSuccess>` or `Outcome<TSuccess, TError>` with domain errors and exhaustive switches. Map failures via `ApiProblemDetails` with stable codes, document each response in OpenAPI and test the wire format.
- Validate the complete change before mutating tracked entities. A rejected outcome can still complete the transaction. Let unexpected failures reach the global middleware. No try/catch inside feature slices.
- Inject `AppDbContext` into write handlers. Let Wolverine own the EF transaction and outbox. Each message invocation has its own pipeline. For atomic work use the same context in a shared method or a public concrete `ITransactionalDomainEventHandler`. Each raised event needs a transactional reaction or exactly one integration mapping. Follow `TransactionalDomainEventsTests` for the scoped outbox outside a handler.

## Editing resources

- Read a single resource with `AsNoTracking()` and return `Versioned<T>` via `ApiETag.Ok`. Lists omit ETags. Keep technical versions out of JSON. Preserve the committed ETag on writes, including child-only changes.
- Use a section-level PATCH for independent edits. Document replacement vs merge and empty values. Clients send the last ETag as `If-Match`. Engine owns the checks. Test stale writes (412), malformed versions (400), conflicts without a version (409) and unchanged data after rejection. A missing header offers no stale-client protection.
- Use drafts for progressive entry only. Validate each supplied field, require completeness before activation, and reject invalid edits to active records. Keep irreversible actions explicit.

## Verify locally

- Run `dotnet test tests/Api.Tests.Unit` then `dotnet test BackendTemplate.slnx` with Docker. Keep architecture checks active when changing module boundaries.
- Run `dotnet tool restore`. For model changes use `make -C src/Api add-migration name=ChangeName`, inspect both directions and test upgrades with populated tables. Verify with `dotnet ef migrations has-pending-model-changes --project src/Api`.
- Use `make mutation-test` for domain work. Narrow it with `MUTATE="Modules/<Module>/Domain/<File>.cs"` or `SINCE=main`. Review survivors and skipped mutants in `StrykerOutput/`.
- Report actual checks, any unverified behavior and migration risks. Never commit credentials or local environment files.
