// function_triggers.cs <the published JobHunt.Functions.dll>
//
// Does:      Prints, one per line and sorted, the name of every function the published Functions assembly exposes: a
//            method carrying [Function("name")] with exactly one parameter whose attribute is a trigger. Since the
//            project builds on Azure.Functions.Sdk the publish writes no functions.metadata; the host asks the worker
//            for its functions at start (worker indexing), so the assembly is the only list there is before the zip
//            (ADR: Moving to .NET 11 in four ships, G7). Attributes are read as data, by name, and never constructed.
// Does not:  Run a function, start the worker, or reach the network or the share. A method with no trigger or two is
//            left out, so the deploy's comparison reports it as missing.
// Used by:   .github/workflows/deploy-function.yml (the function-shape step), run as `dotnet run scripts/function_triggers.cs -- <dll>`.
// The Web SDK, because the trigger parameters' types are ASP.NET Core's; not ahead-of-time, because it loads an assembly.
#:sdk Microsoft.NET.Sdk.Web
#:property PublishAot=false
using System.Reflection;
using System.Runtime.Loader;

string path = Path.GetFullPath(args.Length == 1 ? args[0] : throw new ArgumentException("usage: function_triggers.cs <path to JobHunt.Functions.dll>"));
string folder = Path.GetDirectoryName(path)!;

// The publish folder holds every assembly the Functions assembly needs beyond the shared frameworks.
var context = new AssemblyLoadContext("published-functions");
context.Resolving += (loader, name) =>
    File.Exists(Path.Combine(folder, name.Name + ".dll")) ? loader.LoadFromAssemblyPath(Path.Combine(folder, name.Name + ".dll")) : null;
Assembly functions = context.LoadFromAssemblyPath(path);

var names = new List<string>();
foreach (Type type in functions.GetTypes())
{
    foreach (MethodInfo method in type.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly))
    {
        CustomAttributeData? function = method.CustomAttributes.FirstOrDefault(attribute => attribute.AttributeType.FullName == "Microsoft.Azure.Functions.Worker.FunctionAttribute");
        int triggers = method.GetParameters().Count(parameter => parameter.CustomAttributes.Any(attribute => attribute.AttributeType.Name.EndsWith("TriggerAttribute", StringComparison.Ordinal)));
        if (function is not null && triggers == 1)
        {
            names.Add((string)function.ConstructorArguments[0].Value!);
        }
    }
}
foreach (string name in names.Order(StringComparer.Ordinal))
{
    Console.WriteLine(name);
}
return names.Count > 0 ? 0 : 1;
