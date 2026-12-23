# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Overview

ASP.NET Core minimal API on .NET 11 (`net11.0`), still close to the `dotnet new webapi` template. The solution file is `AnotherTest.slnx` (the XML solution format) and holds the API project, `src/AnotherTest.Api`, and the xUnit test project, `tests/AnotherTest.Api.Tests`.

## Commands

Run from the repo root:

```sh
dotnet build AnotherTest.slnx
dotnet run --project src/AnotherTest.Api                         # "http" profile: http://localhost:5278
dotnet run --project src/AnotherTest.Api --launch-profile https  # https://localhost:7062 + http://localhost:5278
dotnet test AnotherTest.slnx
dotnet format AnotherTest.slnx                                   # formatting / lint
cd frontend && npm install && npm run dev                         # Next.js frontend: http://localhost:3000
cd frontend && npm test                                          # frontend unit tests (Node test runner)
```

`frontend/` is a Next.js (App Router) + Tailwind CSS app. It searches for places through the API (`/places`) and gets the week forecast for the chosen place (Harestua by default) from the API's SignalR hub at `/hubs/week-forecast`. Set its API base URL with `NEXT_PUBLIC_API_URL` (see `frontend/.env.example`). The API allows the frontend's origin through CORS (`Frontend:AllowedOrigins`, set in `appsettings.Development.json`).

Both launch profiles set `ASPNETCORE_ENVIRONMENT=Development`.

## Architecture

- `Program.cs` holds everything: service registration, the middleware pipeline, endpoints (`app.MapGet(...)`) and the models, as top-level statements with records at the bottom of the file. There are no controllers.
- OpenAPI comes from `Microsoft.AspNetCore.OpenApi` (`AddOpenApi`/`MapOpenApi`). The document is served at `/openapi/v1.json`, **only in the Development environment**. There is no Swagger UI.
- `AnotherTest.Api.http` has sample requests for the endpoints. Update it when you add endpoints.
- Nullable reference types and implicit usings are enabled.

The weather-forecast endpoint in `Program.cs` is template code. Build new code by the rules below, and move existing code to them when you touch it.

## Rules: Vertical Slice Architecture

- Organize code by feature, not by technical layer. Do not create `Controllers/`, `Services/`, `Repositories/` or `Models/` folders.
- Put each use case (one endpoint or one operation) in its own file: `src/AnotherTest.Api/Features/<Feature>/<UseCase>.cs`, for example `Features/Orders/CreateOrder.cs`. The namespace follows the folder.
- A slice file holds everything for its use case: the request and response records, the result union, the handler logic, validation and the endpoint mapping. Wrap them in a `static class` named after the use case:

  ```csharp
  namespace AnotherTest.Api.Features.Orders;

  public static class CreateOrder
  {
      public record Request(string Sku, int Quantity);
      public record Response(Guid Id);

      public record Created(Response Order);
      public record Invalid(string Reason);
      public record OutOfStock(string Sku);
      public union Result(Created, Invalid, OutOfStock);

      public static void Map(IEndpointRouteBuilder app) =>
          app.MapPost("/orders", Handle).WithName(nameof(CreateOrder));

      static IResult Handle(Request request /* , injected dependencies */) =>
          Execute(request) switch
          {
              Created c    => Results.Created($"/orders/{c.Order.Id}", c.Order),
              Invalid i    => Results.BadRequest(i.Reason),
              OutOfStock o => Results.Conflict(o.Sku),
          };

      static Result Execute(Request request) => /* business logic */;
  }
  ```

- `Program.cs` only does composition: it registers services and calls each slice's `Map`. Group a feature's mappings in `Features/<Feature>/<Feature>Endpoints.cs` once the feature has several slices.
- Slices do not call each other and do not share request, response or result types. Copy types between slices instead of sharing them. Move code into `src/AnotherTest.Api/Common/` only when it is truly cross-cutting infrastructure (e.g. database context, clock, auth), not shared business logic.
- Keep the logic in the slice. Add no abstraction (interfaces, generic handlers, mediator libraries such as MediatR) until at least two slices need it.

## Rules: Discriminated Unions

The project's C# version (from the .NET 11 SDK) has native `union` types, so no LangVersion setting or library is needed.

- Model operation outcomes as a `union` of records instead of throwing exceptions, returning `null`, or returning `bool` + `out` parameters. Exceptions are only for truly unexpected failures.
- Every case is its own `record` with the data that case needs. Name cases after what happened in the domain (`Created`, `NotFound`, `OutOfStock`), not generically (`Success`, `Error`).
- Consume unions with an exhaustive `switch` expression. **Never add a discard (`_ =>`) arm.** That way, adding a case raises warning CS8509 everywhere the union is handled, and every one of those warnings must be fixed.
- Translate a union to HTTP (`IResult`) only in the endpoint handler. The business logic (`Execute`) returns the union and knows nothing about HTTP.
- Also use unions for domain state that has distinct forms (for example `union Payment(Pending, Paid, Refunded)`), instead of a class with an enum plus nullable fields.
- Do not use third-party union libraries (OneOf, etc.).

## Coding Standards

**Language and types**
- Use file-scoped namespaces (`namespace X;`). Put one top-level type in each file. Types nested inside a slice class are fine.
- Use `record` for data such as requests, responses, union cases and value objects. Use `sealed class` for types with behavior, and do not use inheritance unless something requires it.
- Use primary constructors for dependency injection in classes. Do not write manual field assignments in constructors.
- Use `var` when the type is obvious from the right-hand side. Use collection expressions (`[]`, `[..xs]`).
- Use expression bodies (`=>`) for members that are a single expression.
- Expose collections as `IReadOnlyList<T>` or arrays, never `List<T>`.

**Naming**
- Use PascalCase for types, methods, properties and constants, and camelCase for locals and parameters. Private fields use `_camelCase`, but prefer primary-constructor parameters over fields.
- Give async methods the `Async` suffix. Endpoint handlers (`Handle`) are the exception.
- Do not use abbreviations or type prefixes in names (`IOrderService` is fine, `strName` is not).

**Nullability**
- Do not use the null-forgiving operator `!`. Restructure the code or make the type nullable instead. If `!` is truly unavoidable, add a comment that explains why.
- Do not use `null` to mean "not found" or "failed". Use a union case for that (see above).

**Async and I/O**
- Make all I/O async. Never block with `.Result`, `.Wait()` or `GetAwaiter().GetResult()`.
- Take a `CancellationToken` in the endpoint handler and pass it all the way down to every async call.

**Time, logging and configuration**
- Do not call `DateTime.Now` or `DateTime.UtcNow`. Inject `TimeProvider` so that time can be controlled in tests. Use `DateTimeOffset` or `DateOnly` for values that cross API boundaries.
- Use structured logging with message templates (`logger.LogInformation("Order {OrderId} created", id)`), never string interpolation in log calls.
- Bind configuration to typed options (`IOptions<T>`), registered close to the feature that uses them. Do not read `IConfiguration["..."]` directly in slices.

**Quality**
- `TreatWarningsAsErrors` and `EnforceCodeStyleInBuild` are on, so every compiler warning and every `.editorconfig` rule at `warning`/`error` level breaks the build. Fix the code. Do not lower severities or add `#pragma warning disable` without a clear reason.
- Run `dotnet format AnotherTest.slnx` before you commit. `dotnet format AnotherTest.slnx --verify-no-changes` checks without changing anything.
- Write comments that explain *why*, not *what*. Delete commented-out code.

