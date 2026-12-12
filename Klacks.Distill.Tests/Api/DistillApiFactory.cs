// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Infrastructure.Background;
using Klacks.Distill.Api.Infrastructure.Discourse;
using Klacks.Distill.Api.Infrastructure.DiscourseAuthorisation;
using Klacks.Distill.Api.Infrastructure.Graph;
using Klacks.Distill.Api.Infrastructure.LinkedDevices;
using Klacks.Distill.Api.Infrastructure.Llm;
using Klacks.Distill.Api.Infrastructure.HackerNews;
using Klacks.Distill.Api.Infrastructure.Identity;
using Klacks.Distill.Api.Infrastructure.Mastodon;
using Klacks.Distill.Api.Infrastructure.Misskey;
using Klacks.Distill.Api.Infrastructure.OwnerNotifications;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Klacks.Distill.Api.Infrastructure.Slack;
using Klacks.Distill.Api.Infrastructure.Speech;
using Klacks.Distill.Api.Presentation.Constants;
using Klacks.Distill.Tests.Application;
using Klacks.Distill.Tests.Infrastructure;
using Klacks.Distill.Tests.Integration;
using Klacks.Distill.Tests.LinkedDevices;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// Starts the real application against the test database with polling, owner notifications and the automatic installation of the
/// speech models switched off, a temporary key ring (the helpers' data folder
/// is <see cref="HelperDataPath"/> inside it), the in-process fake helper launcher and the fake mail exchanger lookup
/// <see cref="MailExchangers"/> (no test asks a real DNS server).
/// </summary>
/// <param name="overrides">Optional service replacements applied after the application's own registrations</param>
/// <param name="keyRingPath">Optional key ring folder shared with another factory; the caller then deletes it</param>
/// <param name="uiRootPath">Optional folder with a built UI; without it the UI root is a folder that does not exist</param>
/// <param name="helperSupervisorRuns">Leaves the helper supervisor's timer at its default (on); otherwise it is switched off. Either
/// way no helper process can be started: the launcher is the in-process fake <see cref="HelperLauncher"/></param>
/// <param name="realWebSearchClient">Keeps the application's own web search HTTP client instead of the throwing stand-in, so a test can
/// inspect its handler; such a test must never send a request</param>
/// <param name="speechServiceUrl">The configured address of the local speech service; by default <see cref="TestSpeechServiceUrl"/>,
/// never the address of the owner's running Klacks.Stt. Its client is the throwing stand-in unless a test replaces it</param>
/// <param name="settings">Further configuration values (for example the section <c>Distill:Deployment</c>), applied after the defaults</param>
internal sealed class DistillApiFactory(
    Action<IServiceCollection>? overrides = null,
    string? keyRingPath = null,
    string? uiRootPath = null,
    bool helperSupervisorRuns = false,
    bool realWebSearchClient = false,
    string speechServiceUrl = DistillApiFactory.TestSpeechServiceUrl,
    IReadOnlyDictionary<string, string?>? settings = null)
    : WebApplicationFactory<Program>
{
    internal const string TestOwnerPassword = "integration-owner-password-7e3d";
    internal const string TestSpeechServiceUrl = "http://127.0.0.1:9/";
    internal const string SpeechServiceUrlKey = "Distill:Speech:LocalSttUrl";

    internal const string SpeechCleanupUrlKey = "Distill:Speech:CleanupUrl";

    private const string LoopbackAnyPortUrl = "http://127.0.0.1:0";
    private const string SessionPath = "/api/session";
    private const string SetupPath = "/api/session/setup";
    private const string LoginPath = "/api/session/login";
    private const string SignedInState = "SignedIn";
    private const string SetupRequiredState = "SetupRequired";
    private const string SlackUnreachableInTests = "Slack is never reached from a test.";
    private const string MastodonUnreachableInTests = "A Mastodon instance is never reached from a test.";
    private const string HackerNewsUnreachableInTests = "Hacker News is never reached from a test.";
    private const string DiscourseUnreachableInTests = "A Discourse forum is never reached from a test.";
    private const string MisskeyUnreachableInTests = "A Misskey server is never reached from a test.";
    private const string GraphUnreachableInTests = "Microsoft Graph is never reached from a test.";
    private const string LlmUnreachableInTests = "No LLM provider is ever reached from a test.";
    private const string SpeechUnreachableInTests = "The local speech service is never reached from a test.";
    private const string BotUnreachableInTests = "The notification bot service is never reached from a test.";
    private const string SignalHelperUnreachableInTests = "The Signal helper release is not reachable in tests.";
    private const string HelpersFolderName = "helpers";
    private const string HelperDataPathKey = "Helpers:DataPath";
    private const string HelperSupervisorEnabledKey = "Helpers:SupervisorEnabled";
    private const string MicrosoftClientIdKey = "MicrosoftSignIn:ClientId";
    private const string MicrosoftUnreachableInTests = "The Microsoft sign-in is not reachable in tests.";

    private readonly string _keyRingPath = keyRingPath ?? Path.Combine(Path.GetTempPath(), $"distill-api-tests-{Guid.NewGuid():N}");
    private readonly bool _ownsKeyRing = keyRingPath is null;

    internal LogCapture Logs { get; } = new();

    internal FakeHelperLauncher HelperLauncher { get; } = new();

    /// <summary>
    /// The state of the automatic installation of the speech models the application sees: ready unless a test sets another, because
    /// the installer itself never runs in these tests.
    /// </summary>
    internal SpeechModelInstallStatus SpeechModels { get; } = ReadyModels.Create();

    internal FakeMailExchangerLookup MailExchangers { get; } = new();

    internal string HelperDataPath => Path.Combine(_keyRingPath, HelpersFolderName);

    /// <summary>
    /// The application's own database option registrations (from <c>Program</c>), removed from the container in favour of the test
    /// database and kept here, so a test can inspect what the application configures without ever connecting with it.
    /// </summary>
    internal IReadOnlyList<ServiceDescriptor> ApplicationDatabaseConfigurations { get; private set; } = [];

    internal static DistillApiFactory StartOnKestrel(
        Action<IServiceCollection>? overrides = null,
        string? uiRootPath = null,
        string speechServiceUrl = TestSpeechServiceUrl,
        IReadOnlyDictionary<string, string?>? settings = null)
    {
        var factory = new DistillApiFactory(overrides, uiRootPath: uiRootPath, speechServiceUrl: speechServiceUrl, settings: settings);
        factory.UseKestrel(0);
        factory.StartServer();
        return factory;
    }

    /// <summary>
    /// Starts the application on real Kestrel with the configuration of a proxy on the unix domain socket (the binding URL is the socket,
    /// so the start check and the forwarded headers see a socket-only installation). Kestrel listens on the socket and, as a test seam
    /// only, also on a loopback port (listed first, the factory needs an address it can read): a caller there shows what a local
    /// process that is not the proxy achieves.
    /// </summary>
    /// <param name="socketPath">The socket file; Kestrel creates it</param>
    /// <param name="settings">Further configuration values; the binding URL is set to the socket</param>
    /// <param name="overrides">Optional service replacements</param>
    internal static DistillApiFactory StartOnUnixSocket(
        string socketPath, IReadOnlyDictionary<string, string?> settings, Action<IServiceCollection>? overrides = null)
    {
        var withSocket = new Dictionary<string, string?>(settings) { [WebHostDefaults.ServerUrlsKey] = UnixSocketHttp.UrlOf(socketPath) };
        var factory = new DistillApiFactory(overrides, settings: withSocket);
        factory.UseKestrel(kestrel =>
        {
            kestrel.Listen(IPAddress.Loopback, 0);
            kestrel.ListenUnixSocket(socketPath);
        });
        factory.StartServer();
        return factory;
    }

    internal IReadOnlyCollection<string> KestrelAddresses =>
        Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()?.Addresses.ToList() ?? [];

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

    internal async Task<HttpClient> CreateSignedInClientAsync(bool guarded = true)
    {
        var client = guarded ? CreateGuardedClient() : CreateClient();
        await SignInAsync(client);
        return client;
    }

    internal static async Task SignInAsync(HttpClient client)
    {
        var state = JsonDocument.Parse(await client.GetStringAsync(SessionPath)).RootElement.GetProperty("state").GetString();
        if (state == SignedInState)
        {
            return;
        }

        var path = state == SetupRequiredState ? SetupPath : LoginPath;
        using var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = JsonContent.Create(new { password = TestOwnerPassword }) };
        if (!client.DefaultRequestHeaders.Contains(RequestGuardHeaders.RequiredHeaderName))
        {
            request.Headers.Add(RequestGuardHeaders.RequiredHeaderName, RequestGuardHeaders.RequiredHeaderValue);
        }

        var response = await client.SendAsync(request);
        if (response.StatusCode != HttpStatusCode.NoContent)
        {
            throw new InvalidOperationException(
                $"Test sign-in answered {(int)response.StatusCode}. A test left an owner with another password; it must call TestDatabase.RemoveOwnerAsync in its TearDown.");
        }
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:Default", TestDatabase.ConnectionString);
        builder.UseSetting("Distill:PollingEnabled", "false");
        builder.UseSetting(WebHostDefaults.ServerUrlsKey, LoopbackAnyPortUrl);
        builder.UseSetting("Security:KeyRingPath", _keyRingPath);
        builder.UseSetting(MicrosoftClientIdKey, string.Empty);
        builder.UseSetting(UiHosting.RootPathKey, uiRootPath ?? Path.Combine(Path.GetTempPath(), $"distill-no-ui-{Guid.NewGuid():N}"));
        builder.UseSetting(HelperDataPathKey, HelperDataPath);
        builder.UseSetting(SpeechServiceUrlKey, speechServiceUrl);
        builder.UseSetting(SpeechCleanupUrlKey, string.Empty);
        if (!helperSupervisorRuns)
        {
            builder.UseSetting(HelperSupervisorEnabledKey, bool.FalseString);
        }

        foreach (var (key, value) in settings ?? new Dictionary<string, string?>())
        {
            builder.UseSetting(key, value);
        }

        builder.ConfigureLogging(logging => logging.AddProvider(new CapturingLoggerProvider(Logs)));
        builder.ConfigureTestServices(services =>
        {
            var polling = services
                .Where(descriptor => descriptor.ImplementationType == typeof(DistillPollingService)
                    || descriptor.ImplementationType == typeof(OwnerNotificationService)
                    || descriptor.ImplementationType == typeof(SpeechModelInstallService))
                .ToList();
            foreach (var descriptor in polling)
            {
                services.Remove(descriptor);
            }

            services.RemoveAll<DbContextOptions<DistillDbContext>>();
            ApplicationDatabaseConfigurations = services
                .Where(descriptor => descriptor.ServiceType == typeof(IDbContextOptionsConfiguration<DistillDbContext>))
                .ToList();
            services.RemoveAll<IDbContextOptionsConfiguration<DistillDbContext>>();
            services.AddDbContext<DistillDbContext>(options => TestDatabase.Configure(options));

            services.AddHttpClient(SlackApiConstants.HttpClientName)
                .ConfigurePrimaryHttpMessageHandler(() => new ThrowingHttpMessageHandler(new HttpRequestException(SlackUnreachableInTests)));
            services.AddHttpClient(MastodonApiConstants.HttpClientName)
                .ConfigurePrimaryHttpMessageHandler(() => new ThrowingHttpMessageHandler(new HttpRequestException(MastodonUnreachableInTests)));
            services.AddHttpClient(HackerNewsApiConstants.HttpClientName)
                .ConfigurePrimaryHttpMessageHandler(() => new ThrowingHttpMessageHandler(new HttpRequestException(HackerNewsUnreachableInTests)));
            services.AddHttpClient(DiscourseApiConstants.HttpClientName)
                .ConfigurePrimaryHttpMessageHandler(() => new ThrowingHttpMessageHandler(new HttpRequestException(DiscourseUnreachableInTests)));
            services.AddHttpClient(DiscourseAuthorisationConstants.HttpClientName)
                .ConfigurePrimaryHttpMessageHandler(() => new ThrowingHttpMessageHandler(new HttpRequestException(DiscourseUnreachableInTests)));
            services.AddHttpClient(MisskeyApiConstants.HttpClientName)
                .ConfigurePrimaryHttpMessageHandler(() => new ThrowingHttpMessageHandler(new HttpRequestException(MisskeyUnreachableInTests)));
            services.AddHttpClient(GraphApiConstants.HttpClientName)
                .ConfigurePrimaryHttpMessageHandler(() => new ThrowingHttpMessageHandler(new HttpRequestException(GraphUnreachableInTests)));
            services.AddHttpClient(MicrosoftIdentityConstants.HttpClientName)
                .ConfigurePrimaryHttpMessageHandler(() => new ThrowingHttpMessageHandler(new HttpRequestException(MicrosoftUnreachableInTests)));
            services.AddHttpClient(SignalHelperInstallDefaults.HttpClientName)
                .ConfigurePrimaryHttpMessageHandler(() => new ThrowingHttpMessageHandler(new HttpRequestException(SignalHelperUnreachableInTests)));
            services.AddHttpClient(LlmModelEndpointClient.HttpClientName)
                .ConfigurePrimaryHttpMessageHandler(() => new ThrowingHttpMessageHandler(new HttpRequestException(LlmUnreachableInTests)));
            if (!realWebSearchClient)
            {
                services.AddHttpClient(ProviderWebSearchClient.HttpClientName)
                    .ConfigurePrimaryHttpMessageHandler(() => new ThrowingHttpMessageHandler(new HttpRequestException(LlmUnreachableInTests)));
            }

            services.AddHttpClient(ProviderConnectivityProbe.HttpClientName)
                .ConfigurePrimaryHttpMessageHandler(() => new ThrowingHttpMessageHandler(new HttpRequestException(LlmUnreachableInTests)));
            services.AddHttpClient(LocalSttContract.HttpClientName)
                .ConfigurePrimaryHttpMessageHandler(() => new ThrowingHttpMessageHandler(new HttpRequestException(SpeechUnreachableInTests)));
            services.AddHttpClient(TelegramBotApiContract.HttpClientName)
                .ConfigurePrimaryHttpMessageHandler(() => new ThrowingHttpMessageHandler(new HttpRequestException(BotUnreachableInTests)));
            services.RemoveAll<ITelegramConnectionFactory>();
            services.AddSingleton<ITelegramConnectionFactory, UnreachableTelegramConnectionFactory>();
            services.RemoveAll<IHelperProcessLauncher>();
            services.AddSingleton<IHelperProcessLauncher>(HelperLauncher);
            services.RemoveAll<SpeechModelInstallStatus>();
            services.AddSingleton(SpeechModels);
            services.RemoveAll<IMailExchangerLookup>();
            services.AddSingleton<IMailExchangerLookup>(MailExchangers);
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
