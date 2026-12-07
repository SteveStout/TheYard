using System.Diagnostics;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace TheYard.Tests;

// #region shed-application-tests
/// <summary>
/// The Shed's application on the server it was built with (ADR: One web app for every .NET process). The test host's
/// factory finds the host it waits for through a process-wide hook on host building, scoped to its entry point by an
/// async local, and puts its own server in the builder it hears. TheYard builds The Shed inside that entry point, so
/// when the factory had not yet let go of its hook The Shed got the test server, its own server never started, and
/// ShedMountTests' upload case answered "The Shed's application has not started" (about one run in four beside two
/// other factory classes). These hold The Shed out of the caller's scope, and a Shed on any other server refused at
/// its start, without a race: the hook here is the factory's, held open on purpose.
/// </summary>
public sealed class ShedApplicationTests : IDisposable
{
    private readonly string _home = Directory.CreateTempSubdirectory("shed-app-home-").FullName;

    private static string Root => Path.Combine(Repo.Root(), "samples", "theshed");

    public void Dispose() => Directory.Delete(_home, recursive: true);

    private Action<WebApplicationBuilder> Hosted(Action<WebApplicationBuilder>? more = null) => shed =>
    {
        shed.Configuration.AddInMemoryCollection(new Dictionary<string, string?> { ["Files:Home"] = _home });
        more?.Invoke(shed);
    };

    [Fact]
    public async Task A_hook_scoped_to_the_callers_host_never_hears_the_sheds_and_the_shed_answers_on_its_own_server()
    {
        var hook = new HearsItsOwnHost();
        using var listening = hook.Listen();

        // The control: an ordinary host built in the hook's scope is heard, and handed the other server.
        await using (WebApplication.CreateBuilder().Build())
        {
            Assert.Equal(1, hook.Heard);
        }

        await using var shed = await ShedApplication.StartAsync(Root, "Production", Hosted(), CancellationToken.None);
        Assert.Equal(1, hook.Heard);
        var context = new DefaultHttpContext();
        context.Request.Method = "GET";
        context.Request.Path = "/healthz";
        context.Request.Host = new HostString("theshed.example");
        await shed.HandleAsync(context, CancellationToken.None);
        Assert.Equal(StatusCodes.Status200OK, context.Response.StatusCode);
    }

    [Fact]
    public async Task A_shed_handed_another_server_refuses_to_start_and_names_it()
    {
        var refused = await Assert.ThrowsAsync<InvalidOperationException>(() => ShedApplication.StartAsync(
            Root, "Production", Hosted(shed => shed.Services.AddSingleton<IServer, OtherServer>()), CancellationToken.None));
        Assert.Contains(typeof(OtherServer).FullName!, refused.Message, StringComparison.Ordinal);
        Assert.Contains("not on the in-process server it was built with", refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_in_process_server_says_it_has_started_once_it_holds_a_handler()
    {
        var server = new InProcessServer();
        Assert.False(server.Started);
        await server.StartAsync(new NoApplication(), CancellationToken.None);
        Assert.True(server.Started);
    }

    /// <summary>
    /// What WebApplicationFactory's hook does, kept open: it hears every host built in its own async-local scope and
    /// puts another server in that host's builder, as the factory puts its test server.
    /// </summary>
    private sealed class HearsItsOwnHost : IObserver<DiagnosticListener>, IObserver<KeyValuePair<string, object?>>
    {
        private static readonly AsyncLocal<HearsItsOwnHost?> Scope = new();

        public int Heard { get; private set; }

        public IDisposable Listen()
        {
            Scope.Value = this;
            return DiagnosticListener.AllListeners.Subscribe(this);
        }

        public void OnNext(DiagnosticListener value)
        {
            if (Scope.Value == this && value.Name == "Microsoft.Extensions.Hosting")
            {
                value.Subscribe(this);
            }
        }

        public void OnNext(KeyValuePair<string, object?> value)
        {
            if (Scope.Value == this && value.Key == "HostBuilding" && value.Value is IHostBuilder builder)
            {
                Heard++;
                builder.ConfigureServices(services => services.AddSingleton<IServer, OtherServer>());
            }
        }

        public void OnCompleted()
        {
        }

        public void OnError(Exception error)
        {
        }
    }

    /// <summary>A server that is not The Shed's: it starts and never hands a request on, as the test server would not.</summary>
    private sealed class OtherServer : IServer
    {
        public IFeatureCollection Features { get; } = new FeatureCollection();

        public Task StartAsync<TContext>(IHttpApplication<TContext> application, CancellationToken cancellationToken)
            where TContext : notnull => Task.CompletedTask;

        public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public void Dispose()
        {
        }
    }

    /// <summary>An application with nothing to run, for the server's own start.</summary>
    private sealed class NoApplication : IHttpApplication<object>
    {
        public object CreateContext(IFeatureCollection contextFeatures) => new();

        public Task ProcessRequestAsync(object context) => Task.CompletedTask;

        public void DisposeContext(object context, Exception? exception)
        {
        }
    }
}
// #endregion shed-application-tests
