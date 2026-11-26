// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Infrastructure.Background;
using Klacks.Distill.Api.Presentation.Constants;
using Klacks.Distill.Tests.Infrastructure;
using Klacks.Distill.Tests.Integration;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// Starts the real application against the test database with polling switched off and a temporary key ring.
/// </summary>
/// <param name="overrides">Optional service replacements applied after the application's own registrations</param>
/// <param name="keyRingPath">Optional key ring folder shared with another factory; the caller then deletes it</param>
internal sealed class DistillApiFactory(Action<IServiceCollection>? overrides = null, string? keyRingPath = null)
    : WebApplicationFactory<Program>
{
    private readonly string _keyRingPath = keyRingPath ?? Path.Combine(Path.GetTempPath(), $"distill-api-tests-{Guid.NewGuid():N}");
    private readonly bool _ownsKeyRing = keyRingPath is null;

    internal LogCapture Logs { get; } = new();

    internal HttpClient CreateGuardedClient()
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Add(RequestGuardHeaders.RequiredHeaderName, RequestGuardHeaders.RequiredHeaderValue);
        return client;
    }

    internal HttpClient CreateGuardedClient(bool allowAutoRedirect)
    {
        var client = CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = allowAutoRedirect });
        client.DefaultRequestHeaders.Add(RequestGuardHeaders.RequiredHeaderName, RequestGuardHeaders.RequiredHeaderValue);
        return client;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:Default", TestDatabase.ConnectionString);
        builder.UseSetting("Distill:PollingEnabled", "false");
        builder.UseSetting("Security:KeyRingPath", _keyRingPath);
        builder.ConfigureLogging(logging => logging.AddProvider(new CapturingLoggerProvider(Logs)));
        builder.ConfigureTestServices(services =>
        {
            var polling = services.Where(descriptor => descriptor.ImplementationType == typeof(DistillPollingService)).ToList();
            foreach (var descriptor in polling)
            {
                services.Remove(descriptor);
            }

            overrides?.Invoke(services);
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing && _ownsKeyRing && Directory.Exists(_keyRingPath))
        {
            Directory.Delete(_keyRingPath, recursive: true);
        }
    }
}
