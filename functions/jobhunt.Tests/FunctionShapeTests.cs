using System.Reflection;
using System.Runtime.InteropServices;
using JobHunt.Domain.Features.Watch;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Extensions.Abstractions;
using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// The Function's shape, held where a new .NET or a new Functions SDK could change it with the build still green
/// (ADR: Moving to .NET 11 in four ships, G7 and G2). The host finds a function through the metadata the build
/// generates from each [Function] method and its one trigger; a method with no trigger, or two, is a function the host
/// will not run. deploy-function.yml then holds the published metadata to the list Azure has before the zip is sent,
/// and the health route says which runtime answers, so a zip built for one .NET on an app set to another shows itself.
/// </summary>
public sealed class FunctionShapeTests
{
    [Fact]
    public void Every_function_has_exactly_one_trigger()
    {
        var functions = typeof(MergerWatch).Assembly.GetTypes()
            .SelectMany(type => type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly))
            .Where(method => method.GetCustomAttribute<FunctionAttribute>() is not null)
            .ToList();

        Assert.NotEmpty(functions);
        var wrong = functions
            .Where(method => method.GetParameters().Count(parameter => parameter.GetCustomAttributes().OfType<TriggerBindingAttribute>().Any()) != 1)
            .Select(method => method.GetCustomAttribute<FunctionAttribute>()!.Name)
            .ToList();
        Assert.Empty(wrong);
        // Names are what Azure lists and what the deploy compares; two methods under one name is one function lost.
        var names = functions.Select(method => method.GetCustomAttribute<FunctionAttribute>()!.Name).ToList();
        Assert.Equal(names.Count, names.Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public void The_deploy_holds_the_build_to_azures_list_before_the_zip()
    {
        string workflow = File.ReadAllText(Path.Combine(CampaignSqlTests.Root(), ".github", "workflows", "deploy-function.yml"));
        int shape = workflow.IndexOf("#region the-function-shape", StringComparison.Ordinal);
        int zip = workflow.IndexOf("az functionapp deployment source config-zip", StringComparison.Ordinal);

        Assert.True(shape > 0, "deploy-function.yml has no function-shape check");
        Assert.True(shape < zip, "the function-shape check must run before the zip deploy");
        string region = workflow[shape..workflow.IndexOf("#endregion the-function-shape", StringComparison.Ordinal)];
        Assert.Contains("functions.metadata", region, StringComparison.Ordinal);
        Assert.Contains("before.txt", region, StringComparison.Ordinal);
        Assert.Contains("exit 1", region, StringComparison.Ordinal);
    }

    [Fact]
    public void The_health_route_names_the_runtime_answering()
    {
        var answer = MergerWatch.Answer(new MergerHealth(12, 0, 0, 0, null), (null, null));

        Assert.Equal(RuntimeInformation.FrameworkDescription, answer["framework"]!.GetValue<string>());
        Assert.True(answer.ContainsKey("commit"));
    }
}
