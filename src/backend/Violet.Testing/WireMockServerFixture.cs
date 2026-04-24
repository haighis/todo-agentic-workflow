using WireMock.Server;
using Xunit;

namespace Violet.Testing;

/// <summary>
/// xUnit <see cref="IAsyncLifetime"/> that boots a WireMock.Net server on an
/// ephemeral port for the lifetime of the fixture and tears it down in
/// <see cref="DisposeAsync"/>. Designed for <c>IClassFixture</c> or
/// <c>ICollectionFixture</c> use — integration tests that stub outbound HTTP
/// dependencies (LLM provider, Slack, etc.) point the system-under-test at
/// <see cref="Url"/> and set up mappings via <see cref="Server"/>.
/// </summary>
public sealed class WireMockServerFixture : IAsyncLifetime
{
    private WireMockServer? _server;

    /// <summary>The running WireMock server. Valid after <see cref="InitializeAsync"/>.</summary>
    public WireMockServer Server =>
        _server ?? throw new InvalidOperationException(
            "WireMockServerFixture.Server accessed before InitializeAsync.");

    /// <summary>Root URL (including port) the server is listening on. Valid after <see cref="InitializeAsync"/>.</summary>
    public string Url =>
        _server?.Url ?? throw new InvalidOperationException(
            "WireMockServerFixture.Url accessed before InitializeAsync.");

    /// <summary>Starts the WireMock server on an ephemeral port.</summary>
    public Task InitializeAsync()
    {
        _server = WireMockServer.Start();
        return Task.CompletedTask;
    }

    /// <summary>Clears all configured mappings and the recorded request log.</summary>
    public void Reset()
    {
        if (_server is null)
        {
            return;
        }
        _server.ResetMappings();
        _server.ResetLogEntries();
    }

    /// <summary>Stops and disposes the WireMock server.</summary>
    public Task DisposeAsync()
    {
        _server?.Stop();
        _server?.Dispose();
        _server = null;
        return Task.CompletedTask;
    }
}
