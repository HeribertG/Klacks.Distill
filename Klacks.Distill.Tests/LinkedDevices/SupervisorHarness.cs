// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Concurrency;
using Klacks.Distill.Api.Infrastructure.LinkedDevices;
using Klacks.Distill.Api.Infrastructure.LinkedDevices.Install;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Klacks.Distill.Api.Infrastructure.Security;
using Klacks.Distill.Tests.Infrastructure;
using Klacks.Distill.Tests.Integration;
using Klacks.Distill.Tests.LinkedDevices.Install;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Klacks.Distill.Tests.LinkedDevices;

/// <summary>
/// A real <see cref="HelperSupervisor"/> over the real intake, repositories and id key store on the test database, with a fake clock,
/// an ephemeral key ring, a temp data folder, a switchable database outage and either the in-process fake launcher or the real one.
/// Seeds linked-device accounts with a real protected secret and their store folder. The test drives the supervisor with
/// <see cref="TickAsync"/>. Disposing stops the supervisor (moving the fake clock on only when a stop waits on it, bounded in real
/// time, so no helper outlives its test) and deletes the data folder.
/// </summary>
internal sealed class SupervisorHarness : IAsyncDisposable
{
    internal static readonly DateTime Now = new(2026, 11, 28, 9, 0, 0, DateTimeKind.Utc);

    private static readonly TimeSpan StopStep = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan StopPoll = TimeSpan.FromMilliseconds(20);
    private static readonly TimeSpan StopLimit = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan HeartbeatWait = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan HeartbeatPoll = TimeSpan.FromMilliseconds(10);

    private readonly ServiceProvider _services;
    private LinkedDeviceLock? _lock;

    internal SupervisorHarness(IHelperProcessLauncher? launcher = null, IFileWriteAccessInspector? inspector = null, string? binaryPath = null)
    {
        DataPath = Path.Combine(Path.GetTempPath(), $"distill-supervisor-{Guid.NewGuid():N}");
        Directory.CreateDirectory(DataPath);
        if (binaryPath is null)
        {
            binaryPath = Path.Combine(DataPath, "distill-helper-binary");
            File.WriteAllBytes(binaryPath, [7, 7, 7]);
        }

        var sha256 = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(binaryPath)));
        Options = new LinkedDeviceHelperOptions
        {
            DataPath = Path.Combine(DataPath, "stores"),
            WhatsApp = new HelperBinaryOptions { Path = binaryPath, Sha256 = sha256 },
            Signal = new HelperBinaryOptions { Path = binaryPath, Sha256 = sha256 },
            SupervisorEnabled = false,
        };
        Launcher = launcher ?? Fakes;
        Folders = new HelperStoreFolders(Options.DataPath);
        var services = new ServiceCollection();
        services.AddLogging(logging => logging.AddProvider(new CapturingLoggerProvider(Logs)).SetMinimumLevel(LogLevel.Trace));
        services.AddDbContext<DistillDbContext>(options => TestDatabase.Configure(options).AddInterceptors(Outage));
        services.AddSingleton<TimeProvider>(Clock);
        services.AddSingleton<IDistillClock>(new FixedClock(Now));
        services.AddSingleton<IDistillSettingsProvider>(new FixedDistillSettingsProvider(new EffectiveDistillSettings("de", 0, StartGreetingMode.Model)));
        services.AddSingleton<ISecretProtector>(Protector);
        services.AddSingleton<IMessageDistiller>(Distiller);
        services.AddSingleton<IBulkRelevanceChecker>(new FakeBulkChecker());
        services.AddSingleton(new UsageRecordingBreaker());
        services.AddSingleton<ILinkedDeviceLock>(Lock);
        services.AddScoped<ISourceAccountRepository, SourceAccountRepository>();
        services.AddScoped<IMessageRepository, MessageRepository>();
        services.AddScoped<ILlmUsageRepository, LlmUsageRepository>();
        services.AddScoped<ILinkedDeviceKeyRepository, LinkedDeviceKeyRepository>();
        services.AddScoped<ILinkedDeviceIdKeyStore, LinkedDeviceIdKeyStore>();
        services.AddScoped<LinkedDeviceIntake>();
        services.AddSingleton<IMailboxCreationLock, MailboxCreationLock>();
        _services = services.BuildServiceProvider();
        var verifier = new HelperBinaryVerifier(inspector ?? Inspector);
        var helperOptions = Microsoft.Extensions.Options.Options.Create(Options);
        var locator = new HelperBinaryLocator(
            verifier, helperOptions, new ManagedSignalHelper(Folders, SignalHelperPin.Embedded(), new SignalHelperManifestReader(null), null),
            new SignalHelperReleaseDiscovery(
                new SignalHelperDownloader(new FakeReleaseHttpHandler().Factory()), Clock,
                _services.GetRequiredService<ILogger<SignalHelperReleaseDiscovery>>()));
        Supervisor = new HelperSupervisor(
            _services.GetRequiredService<IServiceScopeFactory>(), Launcher, locator,
            Folders, Protector, helperOptions, () => Environment(), Clock,
            _services.GetRequiredService<ILogger<HelperSupervisor>>(),
            new HelperProbe(locator, Launcher, () => Environment(), Clock, _services.GetRequiredService<ILogger<HelperProbe>>()),
            new UnlinkOnlyHelper(
                _services.GetRequiredService<IServiceScopeFactory>(), Launcher, locator, Folders, Protector, () => Environment(),
                Clock, _services.GetRequiredService<ILogger<UnlinkOnlyHelper>>()));
    }

    internal string DataPath { get; }

    internal LinkedDeviceHelperOptions Options { get; }

    internal ManualTimeProvider Clock { get; } = new(new DateTimeOffset(Now));

    internal LogCapture Logs { get; } = new();

    internal SwitchableSecretProtector Protector { get; } = new(new DataProtectionSecretProtector(new EphemeralDataProtectionProvider()));

    internal FakeDistiller Distiller { get; } = new();

    internal DatabaseOutageInterceptor Outage { get; } = new();

    internal LinkedDeviceLock Lock => _lock ??= new LinkedDeviceLock(Clock);

    internal FakeHelperLauncher Fakes { get; } = new();

    internal PermissiveFileWriteAccessInspector Inspector { get; } = new();

    internal IHelperProcessLauncher Launcher { get; }

    internal HelperStoreFolders Folders { get; }

    internal HelperSupervisor Supervisor { get; }

    internal IServiceScopeFactory ScopeFactory => _services.GetRequiredService<IServiceScopeFactory>();

    internal Func<IReadOnlyDictionary<string, string>> Environment { get; set; } = () => HelperProcessLauncher.AllowedEnvironment(null);

    internal bool SendHeartbeats { get; set; } = true;

    internal async Task<(Guid AccountId, Guid LinkId, byte[] StoreKey)> SeedAsync(
        SourceKind kind = SourceKind.WhatsApp, bool createFolder = true, bool enabled = true, bool previewEnabled = true)
    {
        var accountId = Guid.NewGuid();
        var linkId = Guid.NewGuid();
        var storeKey = RandomNumberGenerator.GetBytes(LinkedDeviceStoredSecret.StoreKeyBytes);
        var account = new SourceAccount
        {
            Id = accountId, Kind = kind, AuthKind = SourceAuthKind.LinkedDevice, DisplayName = kind.ToString(), UserName = "Owner (…42)",
            ProtectedSecret = Protector.Protect(LinkedDeviceStoredSecret.Create(storeKey, linkId).Serialize()), IsEnabled = enabled,
            ProcessingMode = SourceProcessingMode.NotifyOnly, NotifyPreviewEnabled = previewEnabled,
            ExternalUserId = LinkedDeviceTestData.SelfKey, CreatedUtc = Now.AddDays(-1),
        };
        await using var context = TestDatabase.CreateContext();
        await new SourceAccountRepository(context).AddLinkedDeviceAsync(account, CancellationToken.None);
        if (createFolder)
        {
            Folders.PrepareLinkFolder(accountId, linkId);
        }

        return (accountId, linkId, storeKey);
    }

    internal async Task TickAsync()
    {
        await Supervisor.WhenBackgroundDoneAsync();
        if (SendHeartbeats)
        {
            foreach (var (_, helper) in Fakes.Started.Where(started => !started.Helper.Process.HasExited))
            {
                await helper.SendAsync("{\"t\":\"heartbeat\",\"connected\":false}");
            }

            var stamp = Clock.GetUtcNow().UtcDateTime;
            var deadline = DateTime.UtcNow + HeartbeatWait;
            while (Supervisor.SessionsForTests().Any(session => session.LastHeartbeatUtc != stamp) && DateTime.UtcNow < deadline)
            {
                await Task.Delay(HeartbeatPoll);
            }
        }

        await Supervisor.TickAsync(CancellationToken.None);
        await Supervisor.WhenBackgroundDoneAsync();
    }

    internal async Task<SourceAccount> AccountAsync(Guid accountId)
    {
        await using var context = TestDatabase.CreateContext();
        return await context.SourceAccounts.AsNoTracking().SingleAsync(account => account.Id == accountId);
    }

    public async ValueTask DisposeAsync()
    {
        Outage.Down = false;
        var stopping = Supervisor.StopAsync(CancellationToken.None);
        var limit = DateTime.UtcNow + StopLimit;
        while (!stopping.IsCompleted && DateTime.UtcNow < limit)
        {
            if (await Task.WhenAny(stopping, Task.Delay(StopPoll)) != stopping)
            {
                Clock.Advance(StopStep);
            }
        }

        await _services.DisposeAsync();
        await stopping.WaitAsync(TimeSpan.Zero);
        Directory.Delete(DataPath, recursive: true);
    }
}
