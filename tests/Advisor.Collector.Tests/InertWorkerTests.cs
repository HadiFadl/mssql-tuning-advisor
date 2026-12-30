using System.Collections.Concurrent;
using System.Diagnostics.Tracing;
using System.Net;
using System.Net.Sockets;
using System.Xml.Linq;
using Advisor.Collector;
using Xunit;

namespace Advisor.Collector.Tests;

public sealed class InertWorkerTests
{
    [Fact]
    public async Task Worker_with_no_targets_starts_and_stops_without_network_attempts()
    {
        using var probe = new NetworkAttemptProbe();
        using var host = CollectorHost.Build([]);

        await host.StartAsync();
        await Task.Delay(100);
        await host.StopAsync();

        Assert.Empty(probe.Events);
    }

    [Fact]
    public async Task Network_probe_observes_a_local_connection_attempt()
    {
        using var probe = new NetworkAttemptProbe();
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();

        using var client = new TcpClient();
        try
        {
            await client.ConnectAsync(IPAddress.Loopback, port);
        }
        catch (SocketException)
        {
        }

        Assert.NotEmpty(probe.Events);
    }

    [Fact]
    public void Worker_has_only_the_hosting_dependency()
    {
        var projectPath = Path.Combine(FindRepositoryRoot(), "src", "Advisor.Collector", "Advisor.Collector.csproj");
        var packageIds = XDocument.Load(projectPath)
            .Descendants()
            .Where(element => element.Name.LocalName == "PackageReference")
            .Select(element => element.Attribute("Include")?.Value ?? string.Empty)
            .ToArray();

        Assert.Equal("Microsoft.Extensions.Hosting", Assert.Single(packageIds));

        var referencedAssemblies = typeof(InertCollectorWorker).Assembly
            .GetReferencedAssemblies()
            .Select(name => name.Name ?? string.Empty)
            .ToArray();

        Assert.DoesNotContain(
            referencedAssemblies,
            name => name.Contains("SqlClient", StringComparison.OrdinalIgnoreCase)
                || name.Contains("Npgsql", StringComparison.OrdinalIgnoreCase)
                || name.Contains("Advisor.Api", StringComparison.OrdinalIgnoreCase)
                || name.Contains("Advisor.Store", StringComparison.OrdinalIgnoreCase));
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Advisor.slnx")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("Could not locate the repository root from the test output directory.");
    }

    private sealed class NetworkAttemptProbe : EventListener
    {
        private static readonly HashSet<string> NetworkSources =
        [
            "System.Net.Http",
            "System.Net.NameResolution",
            "System.Net.NetworkInformation",
            "System.Net.Security",
            "System.Net.Sockets",
        ];

        private readonly ConcurrentQueue<string> _events = new();

        public IReadOnlyCollection<string> Events => _events.ToArray();

        protected override void OnEventSourceCreated(EventSource eventSource)
        {
            if (NetworkSources.Contains(eventSource.Name ?? string.Empty))
            {
                EnableEvents(eventSource, EventLevel.Verbose, EventKeywords.All);
            }
        }

        protected override void OnEventWritten(EventWrittenEventArgs eventData)
        {
            _events.Enqueue($"{eventData.EventSource.Name}:{eventData.EventName}");
        }
    }
}
