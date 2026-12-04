# Krampus.cqrs

A small CQRS library for .NET: commands, queries, handlers, a dispatcher and pipeline behaviors.

> **This is a simple library.** I built it to understand how a mediator works and to reuse it across my own projects as a lightweight alternative to MediatR. It covers the basics and nothing more. If you need notifications, streaming or a large ecosystem, use MediatR or a similar library.

## Features

- Commands and queries as separate types: `ICommand<TResult>` and `IQuery<TResult>`.
- One handler per request, registered automatically by scanning an assembly. Registering two handlers for the same request fails at startup.
- `IDispatcher` with `Send` for commands and `Query` for queries.
- Pipeline behaviors (`IPipelineBehavior<TRequest, TResult>`) for cross-cutting concerns such as validation, logging or transactions.
- `Unit` for commands that return nothing.
- Only depends on `Microsoft.Extensions.DependencyInjection.Abstractions`.

## What it does not do

- No notifications or publish/subscribe.
- No streaming requests.
- No pre/post processors.
- No built-in behaviors: validation, logging and transactions are yours to write.

## Getting started

Reference the project from your application layer:

```powershell
dotnet add MyApp.Application.csproj reference path\to\Krampus.cqrs.csproj
```

### 1. Define a command and its handler

```csharp
using Krampus.cqrs;

public sealed record CreateUserCommand(string Email, string DisplayName) : ICommand<Guid>;

public sealed class CreateUserHandler : ICommandHandler<CreateUserCommand, Guid>
{
    public Task<Guid> Handle(CreateUserCommand request, CancellationToken ct)
    {
        // your logic here
        return Task.FromResult(Guid.NewGuid());
    }
}
```

### 2. Register the handlers

```csharp
services.AddCqrs(typeof(CreateUserCommand).Assembly);
```

You can pass several assemblies. Use a type that lives in the assembly with your handlers.

### 3. Send it

```csharp
var id = await dispatcher.Send(new CreateUserCommand("aria@mail.com", "Aria"), ct);
```

Queries work the same way, with `IQuery<TResult>`, `IQueryHandler<TQuery, TResult>` and `dispatcher.Query(...)`.

## Pipeline behaviors

A behavior wraps every handler. It can run code before and after `next()`, or stop the request without calling it.

```csharp
public sealed class LoggingBehavior<TRequest, TResult>(ILogger<LoggingBehavior<TRequest, TResult>> logger)
    : IPipelineBehavior<TRequest, TResult>
    where TRequest : IRequest<TResult>
{
    public async Task<TResult> Handle(TRequest request, RequestHandlerDelegate<TResult> next, CancellationToken ct)
    {
        logger.LogInformation("Handling {Request}", typeof(TRequest).Name);
        var result = await next();
        logger.LogInformation("Handled {Request}", typeof(TRequest).Name);
        return result;
    }
}

services.AddScoped(typeof(IPipelineBehavior<,>), typeof(LoggingBehavior<,>));
```

Behaviors run in the order they are registered: the first one is the outermost layer.

## How it works

1. `Send` or `Query` receives a request and finds its real type.
2. The first time a request type is seen, the library creates a typed invoker with reflection and caches it. Later calls reuse it.
3. The invoker asks the DI container for the handler, wraps it with the registered behaviors, and runs the chain.

## Requirements

- .NET 8 or .NET 10