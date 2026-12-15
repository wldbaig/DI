# .NET 10 Dependency Injection Demo

A single-file .NET 10 console app that shows how [`Microsoft.Extensions.DependencyInjection`](https://www.nuget.org/packages/Microsoft.Extensions.DependencyInjection) — the dependency injection container used by ASP.NET Core and .NET generic hosts — actually behaves in five everyday registration scenarios.

Every demo registers a few services, resolves them, and prints labelled, self-explanatory results: the `Guid` each instance was created with, whether two resolves returned the same object, and exactly when the container constructed each instance.

Use it as a runnable reference for questions such as:

- *Are these two resolves the same instance?*
- *Which registration wins when a service type is registered more than once?*
- *What do `TryAddScoped` and `TryAddEnumerable` actually skip?*
- *What does "scoped" guarantee?*

## Contents

- [What it demonstrates](#what-it-demonstrates)
- [The service types](#the-service-types)
- [Prerequisites](#prerequisites)
- [Running it](#running-it)
- [Reading the output](#reading-the-output)
- [Demo 1 — Separate registrations](#demo-1--separate-registrations)
- [Demo 2 — Forwarding to the same reference](#demo-2--forwarding-to-the-same-reference)
- [Demo 3 — Multiple registrations](#demo-3--multiple-registrations)
- [Demo 4 — TryAddScoped and TryAddEnumerable](#demo-4--tryaddscoped-and-tryaddenumerable)
- [Demo 5 — Scope behavior](#demo-5--scope-behavior)
- [Results at a glance](#results-at-a-glance)
- [Key takeaways](#key-takeaways)
- [Sample output](#sample-output)
- [Project layout](#project-layout)
- [References](#references)

## What it demonstrates

| # | Scenario | Question it answers |
|---|----------|---------------------|
| 1 | Separate registrations | If a class and its interface are registered separately, are they the same object? |
| 2 | Forwarding | How do you expose one instance under two service types? |
| 3 | Multiple registrations | What do `GetServices` and `GetRequiredService` return when several implementations are registered, and do registrations leak between collections? |
| 4 | `TryAddScoped` / `TryAddEnumerable` | When do the "Try" methods skip, and when do they add? |
| 5 | Scope behavior | What does "scoped" mean for instance sharing? |

## The service types

```csharp
public interface IMyService
{
    Guid Id { get; }
}

// MyService, MyService1, MyService2 and MyService3 all follow this shape
public class MyService : IMyService
{
    public Guid Id { get; }

    public MyService()
    {
        Id = Guid.NewGuid();
        ServiceLog.Created(this, Id);   // prints "[ctor] MyService constructed -> Id = ..."
    }
}
```

Every class creates a fresh `Guid` in its constructor and prints it. A `[ctor]` line in the output therefore means "the container constructed an instance right here".

## Prerequisites

- .NET 10 SDK — the project targets `net10.0`.
- NuGet access — there is a single dependency, `Microsoft.Extensions.DependencyInjection` (version 10.0.13), restored automatically.

The sample output in this README was produced by building with SDK 11.0.101 and running on the .NET 10.0.16 runtime. Results can differ in detail on other versions of the container; the behavior described here was verified against 10.0.13.

## Running it

```bash
dotnet run
```

The app prints its results and exits with code 0. The `Guid` values change on every run; the booleans, type names and counts do not.

## Reading the output

| Line | Meaning |
|------|---------|
| `=== Demo N: ... ===` | Start of a demo |
| `  -- <call>` | The call that is about to be made |
| `       [ctor] ...` | While serving that call, the container constructed an instance |
| `     <label> = <value>` | A measured result |
| `=== Summary ===` | Every result in one table |

The code snippets below are lightly simplified; `Program.cs` is the exact code.

## Demo 1 — Separate registrations

```csharp
var services = new ServiceCollection();
services.AddScoped<MyService>();                 // cached under the key MyService
services.AddScoped<IMyService, MyService>();     // cached under the key IMyService

using var scope = services.BuildServiceProvider().CreateScope();
var a = scope.ServiceProvider.GetRequiredService<MyService>();
var b = scope.ServiceProvider.GetRequiredService<IMyService>();
```

**Result:** `a` and `b` have different `Id`s and `ReferenceEquals(a, b)` is `False`. Two `[ctor]` lines are printed.

**Why:** Each `AddScoped` call adds a separate registration, and the container caches scoped instances per scope *by service type*. `MyService` and `IMyService` are two different keys, so one scope holds two unrelated instances of the same class.

## Demo 2 — Forwarding to the same reference

```csharp
var services = new ServiceCollection();
services.AddScoped<MyService>();
services.AddScoped<IMyService>(sp => sp.GetRequiredService<MyService>());   // forwards to the registration above

using var scope = services.BuildServiceProvider().CreateScope();
var a = scope.ServiceProvider.GetRequiredService<MyService>();
var b = scope.ServiceProvider.GetRequiredService<IMyService>();
```

**Result:** `a.Id == b.Id` and `ReferenceEquals(a, b)` is `True`. Only one `[ctor]` line is printed.

**Why:** Only `MyService` has a real registration. The `IMyService` registration is a factory that asks the *same* scope for `MyService`, and the scope hands back the instance it already created. This is the standard way to expose one implementation under several service types without ending up with two copies.

## Demo 3 — Multiple registrations

```csharp
// Collection 1: two implementations
var collection1 = new ServiceCollection();
collection1.AddScoped<IMyService, MyService1>();
collection1.AddScoped<IMyService, MyService2>();

// Collection 2: a brand-new collection
var collection2 = new ServiceCollection();
collection2.AddScoped<IMyService, MyService3>();

// One collection holding all three registrations
var allInOne = new ServiceCollection();
allInOne.AddScoped<IMyService, MyService1>();
allInOne.AddScoped<IMyService, MyService2>();
allInOne.AddScoped<IMyService, MyService3>();

// Each collection gets its own provider and scope, and is resolved both ways
using var scope = collection1.BuildServiceProvider().CreateScope();
var all    = scope.ServiceProvider.GetServices<IMyService>();
var single = scope.ServiceProvider.GetRequiredService<IMyService>();
```

**Result:**

| Provider built from | `GetServices<IMyService>()` | `GetRequiredService<IMyService>()` |
|---------------------|-----------------------------|-------------------------------------|
| `collection2` | `[MyService3]` | `MyService3` |
| `collection1` | `[MyService1, MyService2]` | `MyService2` |
| `allInOne` | `[MyService1, MyService2, MyService3]` | `MyService3` |

**Why:** A provider is built from exactly one `ServiceCollection`, so registrations never leak between collections — `collection2` knows nothing about `collection1`. Within one provider, `GetServices` returns every registration in the order it was added, while a single `GetRequiredService` resolves only the last registration ("last one wins").

Worth noticing: the single resolve prints no extra `[ctor]` line. Within a scope, the last element returned by `GetServices` and the instance returned by `GetRequiredService` are the same object. (Checked on 10.0.13; the app calls `GetServices` first, and reversing the two calls gives the same sharing.)

## Demo 4 — TryAddScoped and TryAddEnumerable

```csharp
var services = new ServiceCollection();

services.AddScoped<IMyService, MyService1>();
services.TryAddScoped<IMyService, MyService2>();
services.TryAddEnumerable(ServiceDescriptor.Scoped<IMyService, MyService2>());
services.TryAddEnumerable(ServiceDescriptor.Scoped<IMyService, MyService2>());   // repeated on purpose

// Registrations are counted with:
//   services.Count(d => d.ServiceType == typeof(IMyService))
```

**Result** — number of `IMyService` registrations after each call:

| Call | Registrations | Implementation types |
|------|---------------|----------------------|
| `AddScoped<IMyService, MyService1>()` | 1 | `MyService1` |
| `TryAddScoped<IMyService, MyService2>()` | 1 | `MyService1` |
| `TryAddEnumerable(ServiceDescriptor.Scoped<IMyService, MyService2>())` | 2 | `MyService1`, `MyService2` |
| The same `TryAddEnumerable(...)` again | 2 | `MyService1`, `MyService2` |

**Why:** The two methods check for different things.

- `TryAddScoped` adds the registration only if the **service type** is not registered yet. `IMyService` already is, so the call is skipped.
- `TryAddEnumerable` adds the descriptor unless the same **service type + implementation type** pair is already registered. `IMyService → MyService2` is new, so it is added once; the repeat is skipped.

That second rule is what makes `TryAddEnumerable` safe to call from several `Add...()` extension methods that may run more than once: you can keep adding implementations of the same service type without creating duplicates.

## Demo 5 — Scope behavior

```csharp
var services = new ServiceCollection();
services.AddScoped<IMyService, MyService>();
using var provider = services.BuildServiceProvider();

using (var scope1 = provider.CreateScope())
{
    var first  = scope1.ServiceProvider.GetRequiredService<IMyService>();
    var second = scope1.ServiceProvider.GetRequiredService<IMyService>();   // same instance as first
}

using (var scope2 = provider.CreateScope())
{
    var first  = scope2.ServiceProvider.GetRequiredService<IMyService>();    // a new instance
    var second = scope2.ServiceProvider.GetRequiredService<IMyService>();   // same instance as first
}
```

**Result:** Inside each scope, both resolves return the same `Id` (`ReferenceEquals(first, second)` is `True`). The `Id` from scope 1 differs from the `Id` from scope 2.

**Why:** A scoped instance is cached per scope. Every resolve inside a scope shares it, and every new scope gets its own.

## Results at a glance

| Demo | Result | Why |
|------|--------|----|
| 1 | Different `Id`s, `ReferenceEquals = False` | Two registrations are two cache keys (`MyService` and `IMyService`), so the scope creates two separate instances. |
| 2 | Same `Id`, `ReferenceEquals = True` | There is one real registration; the `IMyService` factory asks the same scope for `MyService` and gets the instance already cached. |
| 3 | `collection2` gives `[MyService3]`; `collection1` gives `[MyService1, MyService2]` with single = `MyService2`; all three give `[MyService1, MyService2, MyService3]` with single = `MyService3` | A provider is built from exactly one collection, so registrations never leak between collections. `GetServices` returns every registration in order; `GetRequiredService` uses only the last one. |
| 4 | Registration counts `1 → 1 → 2 → 2` | `TryAddScoped` skips because `IMyService` is already registered. `TryAddEnumerable` only skips an identical service + implementation pair, so `MyService2` is added once and the repeat is skipped. |
| 5 | Same `Id` within a scope, different `Id`s across scopes | A scoped instance is cached per scope: shared on every resolve inside the scope, created again for each new scope. |

## Key takeaways

- Registering a class and its interface separately gives you **two instances**. Register the class once and forward the interface to it when both must match.
- `GetServices<T>()` returns **all** registrations in order; `GetRequiredService<T>()` returns the **last** one.
- `TryAddScoped` and `TryAddEnumerable` are not interchangeable: the first keys on the *service type*, the second on *service type + implementation type*.
- "Scoped" means **one instance per scope**, not one per resolve.

## Sample output

Complete output of one run. Only the `Guid` values change from run to run.

<details>
<summary>Show the full console output</summary>

```text
Microsoft.Extensions.DependencyInjection demo
  Runtime    : .NET 10.0.16
  DI package : Microsoft.Extensions.DependencyInjection 10.0.13

=== Demo 1: separate registrations ===
  Registrations: services.AddScoped<MyService>();
                 services.AddScoped<IMyService, MyService>();
  -- a = scope.ServiceProvider.GetRequiredService<MyService>()
       [ctor] MyService constructed -> Id = e434b93c-daa3-4225-b003-3aefca8c8afd
  -- b = scope.ServiceProvider.GetRequiredService<IMyService>()
       [ctor] MyService constructed -> Id = c3d14857-f3d6-4d4d-bfd2-b2e13db8f3df
     a.Id = e434b93c-daa3-4225-b003-3aefca8c8afd
     b.Id = c3d14857-f3d6-4d4d-bfd2-b2e13db8f3df
     ReferenceEquals(a, b) = False

=== Demo 2: forwarding to get the same reference ===
  Registrations: services.AddScoped<MyService>();
                 services.AddScoped<IMyService>(sp => sp.GetRequiredService<MyService>());
  -- a = scope.ServiceProvider.GetRequiredService<MyService>()
       [ctor] MyService constructed -> Id = 2975a07a-da0e-4b05-b06b-d31385c91c4a
  -- b = scope.ServiceProvider.GetRequiredService<IMyService>()
     a.Id = 2975a07a-da0e-4b05-b06b-d31385c91c4a
     b.Id = 2975a07a-da0e-4b05-b06b-d31385c91c4a
     ReferenceEquals(a, b) = True

=== Demo 3: multiple registrations ===
  collection1: AddScoped<IMyService, MyService1>(); AddScoped<IMyService, MyService2>()
  collection2: AddScoped<IMyService, MyService3>()   (new ServiceCollection())
  allInOne   : AddScoped<IMyService, MyService1>(); AddScoped<IMyService, MyService2>();
               AddScoped<IMyService, MyService3>()   (new ServiceCollection())

  Provider built from collection2 (sp = scope.ServiceProvider):
  -- sp.GetServices<IMyService>()
       [ctor] MyService3 constructed -> Id = 39347e92-1794-40ae-b943-a91a0ce820bb
  -- sp.GetRequiredService<IMyService>()
     sp.GetServices<IMyService>() = [MyService3] (1)
     sp.GetRequiredService<IMyService>() = MyService3
     ReferenceEquals(last of GetServices, single resolve) = True

  Provider built from collection1 (sp = scope.ServiceProvider):
  -- sp.GetServices<IMyService>()
       [ctor] MyService1 constructed -> Id = 585f22ef-1e7c-49c1-9857-2514f5ca4d75
       [ctor] MyService2 constructed -> Id = f3364a53-b435-4742-bf9b-dc24d2ed8cda
  -- sp.GetRequiredService<IMyService>()
     sp.GetServices<IMyService>() = [MyService1, MyService2] (2)
     sp.GetRequiredService<IMyService>() = MyService2
     ReferenceEquals(last of GetServices, single resolve) = True

  Provider built from allInOne (sp = scope.ServiceProvider):
  -- sp.GetServices<IMyService>()
       [ctor] MyService1 constructed -> Id = 4a3ef4b5-c49b-4ee7-af04-e1bbb11c2f1d
       [ctor] MyService2 constructed -> Id = 2188cc9d-1077-44ef-be1e-d9161e9438e7
       [ctor] MyService3 constructed -> Id = cbc2d7f5-7a50-48fb-a18f-cc4325ab30e0
  -- sp.GetRequiredService<IMyService>()
     sp.GetServices<IMyService>() = [MyService1, MyService2, MyService3] (3)
     sp.GetRequiredService<IMyService>() = MyService3
     ReferenceEquals(last of GetServices, single resolve) = True

=== Demo 4: TryAddScoped / TryAddEnumerable ===
  -- services.AddScoped<IMyService, MyService1>()
     IMyService registrations = 1 (+1) -> implementation types: [MyService1]
  -- services.TryAddScoped<IMyService, MyService2>()
     IMyService registrations = 1 (unchanged) -> implementation types: [MyService1]
  -- services.TryAddEnumerable(ServiceDescriptor.Scoped<IMyService, MyService2>())
     IMyService registrations = 2 (+1) -> implementation types: [MyService1, MyService2]
  -- services.TryAddEnumerable(ServiceDescriptor.Scoped<IMyService, MyService2>())  <- same call repeated
     IMyService registrations = 2 (unchanged) -> implementation types: [MyService1, MyService2]

=== Demo 5: scope behavior ===
  Registrations: services.AddScoped<IMyService, MyService>()
  -- Scope 1: first  = sp.GetRequiredService<IMyService>()
       [ctor] MyService constructed -> Id = 8a3dccf7-ceb8-4272-8d64-71a5466fd2d7
  -- Scope 1: second = sp.GetRequiredService<IMyService>()
     Scope 1: first.Id = 8a3dccf7-ceb8-4272-8d64-71a5466fd2d7
     Scope 1: second.Id = 8a3dccf7-ceb8-4272-8d64-71a5466fd2d7
     Scope 1: ReferenceEquals(first, second) = True
  -- Scope 2: first  = sp.GetRequiredService<IMyService>()
       [ctor] MyService constructed -> Id = c2f5f323-bcc1-4509-8ab8-486af4cb585a
  -- Scope 2: second = sp.GetRequiredService<IMyService>()
     Scope 2: first.Id = c2f5f323-bcc1-4509-8ab8-486af4cb585a
     Scope 2: second.Id = c2f5f323-bcc1-4509-8ab8-486af4cb585a
     Scope 2: ReferenceEquals(first, second) = True
  -- Ids captured from the two scopes, compared
     Scope 1: first.Id == second.Id = True
     Scope 2: first.Id == second.Id = True
     Scope 1 first.Id == Scope 2 first.Id (across scopes) = False

=== Summary ===
  Demo  What                            Result
  ----  ------------------------------  -----
     1  Separate registrations          a.Id == b.Id = False, ReferenceEquals(a, b) = False
     2  Forwarding factory              a.Id == b.Id = True, ReferenceEquals(a, b) = True
   3.1  Provider from collection2       GetServices = [MyService3] (1), single = MyService3
   3.2  Provider from collection1       GetServices = [MyService1, MyService2] (2), single = MyService2
   3.3  Provider from allInOne          GetServices = [MyService1, MyService2, MyService3] (3), single = MyService3
     4  TryAdd registration counts      1 -> 1 -> 2 -> 2  (AddScoped, TryAddScoped, TryAddEnumerable, repeat)
     5  Same instance within a scope    scope 1 = True, scope 2 = True; across the two scopes = False

=== Why the output looks like this ===
  Demo 1: Two descriptors are two cache keys (the service type is the key), so one
          scope holds two unrelated MyService instances.
  Demo 2: Only MyService has a real registration. The IMyService factory asks the same
          scope for MyService and receives the instance already cached in that scope.
  Demo 3: Each provider is built from exactly one collection, so registrations never
          leak between collections. GetServices returns every registration in order;
          GetRequiredService resolves only the last one (the same instance GetServices
          returns last).
  Demo 4: TryAddScoped skips because IMyService is already registered. TryAddEnumerable
          only skips when the same service type + implementation type pair already
          exists, so MyService2 is added once and the repeat is skipped.
  Demo 5: A scoped instance is cached per scope: shared inside a scope, created anew for
          every new scope.
```

</details>

## Project layout

```text
.
├── DiDemo.csproj    # net10.0 console app with a single PackageReference
├── Program.cs       # the five demos, output helpers and the service types
├── .gitignore
└── README.md
```

Everything lives in `Program.cs` on purpose, so the registrations, the resolves and the printed results can be read top to bottom in a single file.

## References

- [Dependency injection in .NET](https://learn.microsoft.com/dotnet/core/extensions/dependency-injection)
- [Dependency injection guidelines](https://learn.microsoft.com/dotnet/core/extensions/dependency-injection-guidelines)
- [`ServiceCollectionDescriptorExtensions.TryAddEnumerable` — API docs](https://learn.microsoft.com/dotnet/api/microsoft.extensions.dependencyinjection.extensions.servicecollectiondescriptorextensions.tryaddenumerable)
- [`ServiceCollectionDescriptorExtensions` source (dotnet/runtime)](https://github.com/dotnet/runtime/blob/main/src/libraries/Microsoft.Extensions.DependencyInjection.Abstractions/src/Extensions/ServiceCollectionDescriptorExtensions.cs)
