using System.Reflection;
using System.Runtime.InteropServices;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

// ----------------------------------------------------------------------------
// Microsoft.Extensions.DependencyInjection - behavior demo (.NET 10 console app)
// Every service class creates its Guid Id in its constructor and prints it there,
// so the output shows exactly when each instance is constructed.
// ----------------------------------------------------------------------------

var diVersion = typeof(ServiceCollection).Assembly
    .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0];

Console.WriteLine("Microsoft.Extensions.DependencyInjection demo");
Console.WriteLine($"  Runtime    : {RuntimeInformation.FrameworkDescription}");
Console.WriteLine($"  DI package : Microsoft.Extensions.DependencyInjection {diVersion}");

// Demo 1: separate registrations ------------------------------------------------
var demo1Services = new ServiceCollection();
demo1Services.AddScoped<MyService>();
demo1Services.AddScoped<IMyService, MyService>();

Guid demo1AId, demo1BId;
bool demo1SameInstance;

Header("Demo 1: separate registrations");
Console.WriteLine("  Registrations: services.AddScoped<MyService>();");
Console.WriteLine("                 services.AddScoped<IMyService, MyService>();");

using (var root = demo1Services.BuildServiceProvider())
using (var scope = root.CreateScope())
{
    Step("a = scope.ServiceProvider.GetRequiredService<MyService>()");
    var a = scope.ServiceProvider.GetRequiredService<MyService>();

    Step("b = scope.ServiceProvider.GetRequiredService<IMyService>()");
    var b = scope.ServiceProvider.GetRequiredService<IMyService>();

    demo1AId = a.Id;
    demo1BId = b.Id;
    demo1SameInstance = ReferenceEquals(a, b);

    Result("a.Id", demo1AId);
    Result("b.Id", demo1BId);
    Result("ReferenceEquals(a, b)", demo1SameInstance);
}

// Demo 2: forwarding to get the same reference -----------------------------------
var demo2Services = new ServiceCollection();
demo2Services.AddScoped<MyService>();
demo2Services.AddScoped<IMyService>(sp => sp.GetRequiredService<MyService>());

Guid demo2AId, demo2BId;
bool demo2SameInstance;

Header("Demo 2: forwarding to get the same reference");
Console.WriteLine("  Registrations: services.AddScoped<MyService>();");
Console.WriteLine("                 services.AddScoped<IMyService>(sp => sp.GetRequiredService<MyService>());");

using (var root = demo2Services.BuildServiceProvider())
using (var scope = root.CreateScope())
{
    Step("a = scope.ServiceProvider.GetRequiredService<MyService>()");
    var a = scope.ServiceProvider.GetRequiredService<MyService>();

    Step("b = scope.ServiceProvider.GetRequiredService<IMyService>()");
    var b = scope.ServiceProvider.GetRequiredService<IMyService>();

    demo2AId = a.Id;
    demo2BId = b.Id;
    demo2SameInstance = ReferenceEquals(a, b);

    Result("a.Id", demo2AId);
    Result("b.Id", demo2BId);
    Result("ReferenceEquals(a, b)", demo2SameInstance);
}

// Demo 3: multiple registrations -------------------------------------------------
var collection1 = new ServiceCollection();
collection1.AddScoped<IMyService, MyService1>();
collection1.AddScoped<IMyService, MyService2>();

// A brand-new ServiceCollection: it knows nothing about collection1.
var collection2 = new ServiceCollection();
collection2.AddScoped<IMyService, MyService3>();

// One collection that holds all three registrations.
var allInOne = new ServiceCollection();
allInOne.AddScoped<IMyService, MyService1>();
allInOne.AddScoped<IMyService, MyService2>();
allInOne.AddScoped<IMyService, MyService3>();

Header("Demo 3: multiple registrations");
Console.WriteLine("  collection1: AddScoped<IMyService, MyService1>(); AddScoped<IMyService, MyService2>()");
Console.WriteLine("  collection2: AddScoped<IMyService, MyService3>()   (new ServiceCollection())");
Console.WriteLine("  allInOne   : AddScoped<IMyService, MyService1>(); AddScoped<IMyService, MyService2>();");
Console.WriteLine("               AddScoped<IMyService, MyService3>()   (new ServiceCollection())");

Console.WriteLine();
Console.WriteLine("  Provider built from collection2 (sp = scope.ServiceProvider):");
var fromCollection2 = ResolveAllAndSingle(collection2);

Console.WriteLine();
Console.WriteLine("  Provider built from collection1 (sp = scope.ServiceProvider):");
var fromCollection1 = ResolveAllAndSingle(collection1);

Console.WriteLine();
Console.WriteLine("  Provider built from allInOne (sp = scope.ServiceProvider):");
var fromAllInOne = ResolveAllAndSingle(allInOne);

// Demo 4: TryAddScoped / TryAddEnumerable -----------------------------------------
var demo4Services = new ServiceCollection();
int demo4After1, demo4After2, demo4After3, demo4After4;

Header("Demo 4: TryAddScoped / TryAddEnumerable");

Step("services.AddScoped<IMyService, MyService1>()");
demo4Services.AddScoped<IMyService, MyService1>();
demo4After1 = ReportRegistrations(demo4Services, previousCount: 0);

Step("services.TryAddScoped<IMyService, MyService2>()");
demo4Services.TryAddScoped<IMyService, MyService2>();
demo4After2 = ReportRegistrations(demo4Services, previousCount: demo4After1);

Step("services.TryAddEnumerable(ServiceDescriptor.Scoped<IMyService, MyService2>())");
demo4Services.TryAddEnumerable(ServiceDescriptor.Scoped<IMyService, MyService2>());
demo4After3 = ReportRegistrations(demo4Services, previousCount: demo4After2);

Step("services.TryAddEnumerable(ServiceDescriptor.Scoped<IMyService, MyService2>())  <- same call repeated");
demo4Services.TryAddEnumerable(ServiceDescriptor.Scoped<IMyService, MyService2>());
demo4After4 = ReportRegistrations(demo4Services, previousCount: demo4After3);

// Demo 5: scope behavior ---------------------------------------------------------
var demo5Services = new ServiceCollection();
demo5Services.AddScoped<IMyService, MyService>();

ScopeResult scope1, scope2;

Header("Demo 5: scope behavior");
Console.WriteLine("  Registrations: services.AddScoped<IMyService, MyService>()");

using (var root = demo5Services.BuildServiceProvider())
{
    using (var scope = root.CreateScope())
    {
        scope1 = ResolveTwice(scope, "Scope 1");
    }

    using (var scope = root.CreateScope())
    {
        scope2 = ResolveTwice(scope, "Scope 2");
    }
}

Step("Ids captured from the two scopes, compared");
Result("Scope 1: first.Id == second.Id", scope1.FirstId == scope1.SecondId);
Result("Scope 2: first.Id == second.Id", scope2.FirstId == scope2.SecondId);
Result("Scope 1 first.Id == Scope 2 first.Id (across scopes)", scope1.FirstId == scope2.FirstId);

// Summary ------------------------------------------------------------------------
Header("Summary");
Console.WriteLine($"  {"Demo",4}  {"What",-30}  Result");
Console.WriteLine($"  {"----",4}  {new string('-', 30)}  -----");
Row("1", "Separate registrations", $"a.Id == b.Id = {demo1AId == demo1BId}, ReferenceEquals(a, b) = {demo1SameInstance}");
Row("2", "Forwarding factory", $"a.Id == b.Id = {demo2AId == demo2BId}, ReferenceEquals(a, b) = {demo2SameInstance}");
Row("3.1", "Provider from collection2", $"GetServices = {fromCollection2.AllTypes}, single = {fromCollection2.SingleType}");
Row("3.2", "Provider from collection1", $"GetServices = {fromCollection1.AllTypes}, single = {fromCollection1.SingleType}");
Row("3.3", "Provider from allInOne", $"GetServices = {fromAllInOne.AllTypes}, single = {fromAllInOne.SingleType}");
Row("4", "TryAdd registration counts", $"{demo4After1} -> {demo4After2} -> {demo4After3} -> {demo4After4}  (AddScoped, TryAddScoped, TryAddEnumerable, repeat)");
Row("5", "Same instance within a scope", $"scope 1 = {scope1.SameInstance}, scope 2 = {scope2.SameInstance}; across the two scopes = {scope1.FirstId == scope2.FirstId}");

Header("Why the output looks like this");
Console.WriteLine("  Demo 1: Two descriptors are two cache keys (the service type is the key), so one");
Console.WriteLine("          scope holds two unrelated MyService instances.");
Console.WriteLine("  Demo 2: Only MyService has a real registration. The IMyService factory asks the same");
Console.WriteLine("          scope for MyService and receives the instance already cached in that scope.");
Console.WriteLine("  Demo 3: Each provider is built from exactly one collection, so registrations never");
Console.WriteLine("          leak between collections. GetServices returns every registration in order;");
Console.WriteLine("          GetRequiredService resolves only the last one (the same instance GetServices");
Console.WriteLine("          returns last).");
Console.WriteLine("  Demo 4: TryAddScoped skips because IMyService is already registered. TryAddEnumerable");
Console.WriteLine("          only skips when the same service type + implementation type pair already");
Console.WriteLine("          exists, so MyService2 is added once and the repeat is skipped.");
Console.WriteLine("  Demo 5: A scoped instance is cached per scope: shared inside a scope, created anew for");
Console.WriteLine("          every new scope.");

// ----------------------------------------------------------------------------
// Output helpers
// ----------------------------------------------------------------------------
void Header(string title)
{
    Console.WriteLine();
    Console.WriteLine($"=== {title} ===");
}

void Step(string text) => Console.WriteLine($"  -- {text}");

void Result(string label, object value) => Console.WriteLine($"     {label} = {value}");

void Row(string demo, string what, string result) => Console.WriteLine($"  {demo,4}  {what,-30}  {result}");

// ----------------------------------------------------------------------------
// Demo helpers
// ----------------------------------------------------------------------------
MultiResult ResolveAllAndSingle(IServiceCollection services)
{
    using var root = services.BuildServiceProvider();
    using var scope = root.CreateScope();
    var sp = scope.ServiceProvider;

    Step("sp.GetServices<IMyService>()");
    IMyService[] all = sp.GetServices<IMyService>().ToArray();

    Step("sp.GetRequiredService<IMyService>()");
    IMyService single = sp.GetRequiredService<IMyService>();

    string allTypes = $"[{string.Join(", ", all.Select(s => s.GetType().Name))}] ({all.Length})";
    string singleType = single.GetType().Name;

    Result("sp.GetServices<IMyService>()", allTypes);
    Result("sp.GetRequiredService<IMyService>()", singleType);
    Result("ReferenceEquals(last of GetServices, single resolve)", ReferenceEquals(all[^1], single));

    return new MultiResult(allTypes, singleType);
}

int ReportRegistrations(IServiceCollection services, int previousCount)
{
    string[] implementationTypes = services
        .Where(d => d.ServiceType == typeof(IMyService))
        .Select(d => d.ImplementationType!.Name)
        .ToArray();

    int count = implementationTypes.Length;
    string change = count == previousCount ? "unchanged" : $"+{count - previousCount}";
    Console.WriteLine($"     IMyService registrations = {count} ({change}) -> implementation types: [{string.Join(", ", implementationTypes)}]");

    return count;
}

ScopeResult ResolveTwice(IServiceScope scope, string scopeName)
{
    var sp = scope.ServiceProvider;

    Step($"{scopeName}: first  = sp.GetRequiredService<IMyService>()");
    var first = sp.GetRequiredService<IMyService>();

    Step($"{scopeName}: second = sp.GetRequiredService<IMyService>()");
    var second = sp.GetRequiredService<IMyService>();

    bool sameInstance = ReferenceEquals(first, second);

    Result($"{scopeName}: first.Id", first.Id);
    Result($"{scopeName}: second.Id", second.Id);
    Result($"{scopeName}: ReferenceEquals(first, second)", sameInstance);

    return new ScopeResult(first.Id, second.Id, sameInstance);
}

// ----------------------------------------------------------------------------
// Results kept for the summary table
// ----------------------------------------------------------------------------
sealed record MultiResult(string AllTypes, string SingleType);

sealed record ScopeResult(Guid FirstId, Guid SecondId, bool SameInstance);

// ----------------------------------------------------------------------------
// Services
// ----------------------------------------------------------------------------
public interface IMyService
{
    Guid Id { get; }
}

public class MyService : IMyService
{
    public Guid Id { get; }

    public MyService()
    {
        Id = Guid.NewGuid();
        ServiceLog.Created(this, Id);
    }
}

public class MyService1 : IMyService
{
    public Guid Id { get; }

    public MyService1()
    {
        Id = Guid.NewGuid();
        ServiceLog.Created(this, Id);
    }
}

public class MyService2 : IMyService
{
    public Guid Id { get; }

    public MyService2()
    {
        Id = Guid.NewGuid();
        ServiceLog.Created(this, Id);
    }
}

public class MyService3 : IMyService
{
    public Guid Id { get; }

    public MyService3()
    {
        Id = Guid.NewGuid();
        ServiceLog.Created(this, Id);
    }
}

static class ServiceLog
{
    public static void Created(object instance, Guid id) =>
        Console.WriteLine($"       [ctor] {instance.GetType().Name} constructed -> Id = {id}");
}
