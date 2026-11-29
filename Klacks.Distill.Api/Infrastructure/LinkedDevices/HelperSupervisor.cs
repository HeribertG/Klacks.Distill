// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Concurrent;
using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Microsoft.Extensions.Options;

namespace Klacks.Distill.Api.Infrastructure.LinkedDevices;

/// <summary>
/// Supervises one helper process per enabled linked-device account (design D6, D7, D1 policy), every
/// <see cref="LinkedDeviceDefaults.SupervisorTickSeconds"/> seconds while <see cref="LinkedDeviceHelperOptions.SupervisorEnabled"/>.
/// A tick reads the linked-device accounts only (no other account's secret is loaded); stops the helpers of accounts that are gone or
/// disabled; for each enabled account that needs no new link, starts a helper when none runs and none is due later (verified binary,
/// D8: a missing one writes <c>HelperMissing</c>, a refused one <c>HelperRejected</c>, both checked again every
/// <see cref="LinkedDeviceDefaults.MissingHelperRecheckSeconds"/>; a binary whose helper was rejected by its <c>hello</c> is not hashed
/// again while its configured hash stays the same; the stored secret and the store folder of its link id must exist, otherwise the
/// account needs a new link, X34); and watches a running one: no heartbeat for <see cref="LinkedDeviceDefaults.HeartbeatMissingSeconds"/>
/// kills it (a crash); a changed preview switch is sent as <c>configure</c>; Signal stays connected (a stale connection is
/// reconnected once and then restarted); WhatsApp drains every configured interval after a stay of
/// <see cref="LinkedDeviceDefaults.AfterLinkStayMinutes"/> after a link, and three incomplete drains in a row write
/// <c>NetworkUnreachable</c>. A crash restarts with the back-off of <see cref="HelperRestartPolicy"/> until the crash limit writes
/// <c>HelperCrashing</c>; a session that ended because Distill could not handle a line (<c>handlerFailed</c>, Distill's own fault)
/// restarts with the same back-off but never counts toward the limit. Terminal states (outdated, logged out, keys in use, banned until
/// its end) are not restarted, also when they come as the first state: the helper gets <c>shutdown</c> before the error is written,
/// and nothing is cleared or connected; logged out marks the account as needing a new link (conditional on the secret it used) and
/// deletes its store folder. Every tick writes again a crashing, rejected or terminal error (other than sign-in) that a failed write
/// lost. The sync time is written after each drain and, for Signal, when traffic was seen, at most once a minute. Each message line
/// runs in its own DI scope through <see cref="LinkedDeviceIntake"/>; a line of an account being removed is refused at once. Errors
/// are written only when they change. A failed step of one account is logged by its type and does not stop the tick for the others;
/// a background step that fails is logged by its exception type. At shutdown every helper gets <c>shutdown</c> (bounded by the
/// session). Without a linked-device account nothing is started, no id key is made and no folder is created; without a configured,
/// verified binary no process is started. A link runs its own helper on a fresh store folder (a slot it makes appears only once the
/// binary is usable and is dropped again when its helper cannot be opened), with a handler that refuses its messages
/// until it is adopted; while a link of an account is pending the tick neither starts the account's helper nor drops its slot.
/// Adopting a linked helper ends an older helper of the account that still runs and forgets every stop (terminal error, crash count,
/// rejected binary), so after a re-link the helper is restarted by the normal policy without a restart of Distill. The helper list
/// verifies each binary and probes a usable one until a probe read its <c>hello</c>, which is kept per checksum (the pinned file is
/// started in a temp folder, only its <c>hello</c> is read within <see cref="LinkedDeviceDefaults.HelperProbeSeconds"/>, bounded by
/// that limit only, never by the request; then it gets <c>shutdown</c>; never <c>start</c>, so a probe gets no key; a probe without a
/// <c>hello</c> is not kept). The connection test asks a running helper
/// for <c>status</c> (a WhatsApp helper that is not connected drains for at most <see cref="LinkedDeviceDefaults.TestDrainMaxSeconds"/>)
/// and otherwise answers from the stop the slot remembers. During a removal the tick skips the account, a linked helper is unlinked
/// instead of adopted (its answer is kept for the removal), and the removal's unlink runs under the slot's gate: that answer, else the
/// running helper, else a helper started only for the unlink from the pinned binary with the stored secret. Stop-and-forget ends the
/// helper, drops the slot and deletes the store folders; taking a removal back drops a slot the removal made, so the next tick makes
/// it again from the stored account. Log lines carry the account id and fixed codes only.
/// </summary>
/// <param name="scopes">One scope per tick step and per line</param>
/// <param name="launcher">Starts helper processes</param>
/// <param name="verifier">Checks the configured binary</param>
/// <param name="folders">The store folders</param>
/// <param name="protector">Decrypts the stored secret</param>
/// <param name="options">The <c>Helpers</c> section</param>
/// <param name="environment">The complete environment of a helper</param>
/// <param name="timeProvider">"Now" and every limit</param>
/// <param name="logger">Logs codes</param>
public sealed class HelperSupervisor(
    IServiceScopeFactory scopes,
    IHelperProcessLauncher launcher,
    HelperBinaryVerifier verifier,
    HelperStoreFolders folders,
    ISecretProtector protector,
    IOptions<LinkedDeviceHelperOptions> options,
    Func<IReadOnlyDictionary<string, string>> environment,
    TimeProvider timeProvider,
    ILogger<HelperSupervisor> logger) : BackgroundService, ILinkedDeviceHelpers, IHelperLineHandler
{
    private static readonly HashSet<string> ClearedOnHealthyStart = new(
    [
        SourceAccountErrors.HelperMissing, SourceAccountErrors.HelperRejected, SourceAccountErrors.HelperCrashing,
        SourceAccountErrors.HelperOutdated, SourceAccountErrors.NetworkTemporaryBan, SourceAccountErrors.DeviceKeysInUse,
        SourceAccountErrors.PrimaryDeviceIdle, SourceAccountErrors.NetworkUnreachable,
    ], StringComparer.Ordinal);

    private const string ProbeFolderPrefix = "distill-probe-";
    private const string ForeignLinkSessionMessage = "Only a link session this supervisor opened can be adopted.";

    private readonly ConcurrentDictionary<Guid, HelperSlot> _slots = new();
    private readonly ConcurrentDictionary<Task, bool> _background = new();
    private readonly ConcurrentDictionary<string, HelperHello> _probes = new(StringComparer.OrdinalIgnoreCase);
    private volatile bool _stopping;

    private DateTime Now => timeProvider.GetUtcNow().UtcDateTime;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.SupervisorEnabled)
        {
            return;
        }

        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(LinkedDeviceDefaults.SupervisorTickSeconds), timeProvider);
        try
        {
            do
            {
                try
                {
                    await TickAsync(stoppingToken);
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    logger.LogWarning("A helper supervisor tick failed ({ExceptionType})", exception.GetType().Name);
                }
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        _stopping = true;
        await base.StopAsync(cancellationToken);
        await Task.WhenAll(_slots.Values.Select(slot => slot.Session?.ShutdownAsync() ?? Task.CompletedTask));
        await WhenBackgroundDoneAsync();
    }

    internal async Task TickAsync(CancellationToken cancellationToken)
    {
        List<SourceAccount> accounts;
        await using (var scope = scopes.CreateAsyncScope())
        {
            accounts = (await scope.ServiceProvider.GetRequiredService<ISourceAccountRepository>().ListLinkedDevicesAsync(cancellationToken))
                .Where(SourceAccountKinds.IsLinkedDevice).ToList();
        }

        var enabled = accounts.Where(account => account.IsEnabled).ToDictionary(account => account.Id);
        foreach (var slot in _slots.Values.Where(slot => !enabled.ContainsKey(slot.AccountId) && !slot.Removing && !slot.Linking).ToList())
        {
            await StopAsync(slot);
        }

        foreach (var account in enabled.Values)
        {
            var slot = _slots.GetOrAdd(account.Id, _ => new HelperSlot(account.Id, SourceAccountKinds.NetworkOf(account)!.Value, account.LastError));
            if (slot.Removing)
            {
                continue;
            }

            await slot.Gate.WaitAsync(cancellationToken);
            try
            {
                await TickSlotAsync(slot, account, cancellationToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                logger.LogWarning("Helper of account {AccountId}: the tick failed ({ExceptionType})", slot.AccountId, exception.GetType().Name);
            }
            finally
            {
                slot.Gate.Release();
            }
        }
    }

    internal async Task WhenBackgroundDoneAsync()
    {
        while (!_background.IsEmpty)
        {
            await Task.WhenAll(_background.Keys.ToList());
        }
    }

    internal Task WhenSessionEndedAsync(Guid accountId) =>
        _slots.TryGetValue(accountId, out var slot) ? slot.SessionEnded.Task : Task.CompletedTask;

    internal IReadOnlyList<HelperSession> SessionsForTests() =>
        _slots.Values.Select(slot => slot.Session).OfType<HelperSession>().Where(session => !session.Completion.IsCompleted).ToList();

    public IReadOnlyList<LinkedDeviceSessionSnapshot> Snapshot() =>
        _slots.Values.Select(slot => new LinkedDeviceSessionSnapshot(
            slot.AccountId, slot.Network, slot.Session is not null, slot.Session?.Connected ?? false, slot.Session?.LastServerTrafficUtc,
            slot.NotifiedBefore + (slot.Session?.Notified ?? 0), slot.Session?.LastState?.State,
            slot.TerminalError == SourceAccountErrors.NetworkTemporaryBan ? slot.TerminalUntilUtc : null,
            slot.Crashing || slot.RejectedSha256 is not null, slot.Session?.Hello?.HelperVersion, slot.Session?.Hello?.BuiltUtc)).ToList();

    public void BeginRemoval(Guid accountId, HelperNetwork network)
    {
        var slot = _slots.GetOrAdd(accountId, _ => new HelperSlot(accountId, network, null) { MadeForRemoval = true });
        slot.RemovalUnlink = null;
        slot.Removing = true;
    }

    public void EndRemoval(Guid accountId)
    {
        if (!_slots.TryGetValue(accountId, out var slot))
        {
            return;
        }

        slot.RemovalUnlink = null;
        slot.Removing = false;
        if (slot.MadeForRemoval && slot.Session is null && !slot.Linking)
        {
            _slots.TryRemove(accountId, out _);
        }
    }

    public bool IsBeingRemoved(Guid accountId) => _slots.TryGetValue(accountId, out var slot) && slot.Removing;

    public async Task<IReadOnlyList<LinkedDeviceHelperInfo>> ListHelpersAsync(CancellationToken cancellationToken)
    {
        var helpers = new List<LinkedDeviceHelperInfo>();
        foreach (var network in Enum.GetValues<HelperNetwork>())
        {
            var binaryOptions = options.Value.BinaryFor(network);
            var probeKey = $"{network}:{binaryOptions?.Sha256?.Trim()}";
            HelperHello? hello;
            IHelperProcess? probe = null;
            string? probeFolder = null;
            using (var pin = verifier.Pin(binaryOptions))
            {
                if (!pin.Check.IsUsable)
                {
                    helpers.Add(new LinkedDeviceHelperInfo(network, false, pin.Check.Reason, null, null, null, false));
                    continue;
                }

                if (!_probes.TryGetValue(probeKey, out hello))
                {
                    probeFolder = Path.Combine(Path.GetTempPath(), $"{ProbeFolderPrefix}{Guid.NewGuid():N}");
                    probe = StartProbe(pin.Check.VerifiedPath!, probeFolder);
                }
            }

            if (probeFolder is not null)
            {
                hello = await ProbeAsync(probe, probeFolder);
                if (hello is not null)
                {
                    _probes[probeKey] = hello;
                }
            }

            HelperUnavailableReason? reason = hello is null ? HelperUnavailableReason.NoHello
                : hello.Major != HelperContract.Major ? HelperUnavailableReason.UnsupportedContract
                : hello.Network != network ? HelperUnavailableReason.WrongNetwork
                : null;
            var ageDays = hello is null ? (int?)null : (int)Math.Floor((Now - hello.BuiltUtc).TotalDays);
            var warningDays = network == HelperNetwork.Signal
                ? LinkedDeviceDefaults.HelperAgeWarningSignalDays
                : LinkedDeviceDefaults.HelperAgeWarningWhatsAppDays;
            helpers.Add(new LinkedDeviceHelperInfo(
                network, reason is null, reason, hello?.HelperVersion, hello?.BuiltUtc, ageDays, ageDays >= warningDays));
        }

        return helpers;
    }

    public async Task<SourceConnectionTestResult> TestAsync(Guid accountId, HelperNetwork network, CancellationToken cancellationToken)
    {
        if (!_slots.TryGetValue(accountId, out var slot) || slot.Session is not { } session || session.Completion.IsCompleted)
        {
            return SourceConnectionTestResult.Failure(StoppedKindOf(slot, network));
        }

        var report = await session.StatusAsync(cancellationToken);
        if (report is null)
        {
            return SourceConnectionTestResult.Failure(SourceConnectionTestKind.NetworkUnreachable);
        }

        switch (report.State)
        {
            case HelperNetworkState.Connected:
                return SourceConnectionTestResult.ConnectedWithoutCount();
            case HelperNetworkState.Outdated:
                return SourceConnectionTestResult.Failure(SourceConnectionTestKind.HelperOutdated);
            case HelperNetworkState.LoggedOut:
                return SourceConnectionTestResult.Failure(SourceConnectionTestKind.SignInRequired);
            case HelperNetworkState.TempBanned:
                return SourceConnectionTestResult.Failure(SourceConnectionTestKind.NetworkTemporaryBan);
            case HelperNetworkState.KeysInUse:
                return SourceConnectionTestResult.Failure(SourceConnectionTestKind.DeviceKeysInUse);
        }

        if (slot.Network == HelperNetwork.Signal)
        {
            return SourceConnectionTestResult.Failure(SourceConnectionTestKind.NetworkUnreachable);
        }

        var drained = await session.DrainAsync(LinkedDeviceDefaults.TestDrainMaxSeconds, cancellationToken);
        return drained is { Completed: true }
            ? SourceConnectionTestResult.ConnectedWithoutCount()
            : SourceConnectionTestResult.Failure(SourceConnectionTestKind.NetworkUnreachable);
    }

    public async Task<RemoteLogoutResult> UnlinkAsync(Guid accountId, CancellationToken cancellationToken)
    {
        if (!_slots.TryGetValue(accountId, out var slot))
        {
            return await UnlinkWithOwnHelperAsync(accountId, cancellationToken);
        }

        await slot.Gate.WaitAsync(cancellationToken);
        try
        {
            if (slot.RemovalUnlink is { } recorded)
            {
                return recorded;
            }

            if (slot.Session is { } running && !running.Completion.IsCompleted)
            {
                return await running.UnlinkAsync(cancellationToken) == true ? RemoteLogoutResult.Done : RemoteLogoutResult.Failed;
            }

            return await UnlinkWithOwnHelperAsync(accountId, cancellationToken);
        }
        finally
        {
            slot.Gate.Release();
        }
    }

    public async Task StopAndForgetAsync(Guid accountId)
    {
        if (_slots.TryGetValue(accountId, out var slot))
        {
            await slot.Gate.WaitAsync();
            try
            {
                if (slot.Session is { } session)
                {
                    slot.Session = null;
                    await session.DisposeAsync();
                }

                _slots.TryRemove(accountId, out _);
            }
            finally
            {
                slot.Gate.Release();
            }
        }

        try
        {
            folders.DeleteAccount(accountId);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning("Store folders of account {AccountId} could not be deleted ({ExceptionType})", accountId, exception.GetType().Name);
        }
    }

    public RestartHelperResult Restart(Guid accountId)
    {
        if (!_slots.TryGetValue(accountId, out var slot) || slot.Removing)
        {
            return RestartHelperResult.UnknownAccount;
        }

        if (!slot.Crashing && slot.RejectedSha256 is null
            && slot.TerminalError is not (SourceAccountErrors.HelperOutdated or SourceAccountErrors.DeviceKeysInUse))
        {
            return RestartHelperResult.NotStopped;
        }

        slot.Crashing = false;
        slot.RejectedSha256 = null;
        slot.TerminalError = null;
        slot.Restart.Reset();
        slot.NextStartUtc = null;
        return RestartHelperResult.Restarted;
    }

    public async Task<LinkSessionOpening> StartLinkSessionAsync(
        LinkSessionRequest request, ILinkSessionListener listener, CancellationToken cancellationToken)
    {
        try
        {
            var opening = await OpenLinkSessionAsync(request, listener, cancellationToken);
            if (opening.Session is null)
            {
                ReleaseLinkSlot(request.AccountId);
            }

            return opening;
        }
        catch
        {
            ReleaseLinkSlot(request.AccountId);
            folders.DeleteLink(request.AccountId, request.LinkId);
            throw;
        }
    }

    public async Task AdoptAsync(Guid accountId, HelperNetwork network, ILinkedDeviceLinkSession session, string protectedSecret)
    {
        if (session is not HelperLinkSession link)
        {
            throw new ArgumentException(ForeignLinkSessionMessage, nameof(session));
        }

        if (!_slots.TryGetValue(accountId, out var slot))
        {
            await RefuseAdoptionAsync(accountId, null, link);
            return;
        }

        await slot.Gate.WaitAsync();
        try
        {
            slot.Linking = false;
            slot.MadeForLink = false;
            if (slot.Removing)
            {
                await RefuseAdoptionAsync(accountId, slot, link);
                return;
            }

            if (_stopping)
            {
                await link.Session.DisposeAsync();
                return;
            }

            if (slot.Session is { } old && !ReferenceEquals(old, link.Session))
            {
                slot.NotifiedBefore += old.Notified;
                slot.Session = null;
                await old.ShutdownAsync();
            }

            ForgetStops(slot);
            slot.Restart.Started(Now);
            slot.Session = link.Session;
            slot.SessionEnded = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            slot.ProtectedSecretUsed = protectedSecret;
            slot.SentPreview = true;
            slot.StayUntilUtc = Now.AddMinutes(LinkedDeviceDefaults.AfterLinkStayMinutes);
            link.Handler.Adopt();
            link.Observer.Adopt(new SessionObserver(this, slot) { Session = link.Session });
            if (link.Session.Completion.IsCompleted)
            {
                slot.Session = null;
                slot.SessionEnded.TrySetResult();
                return;
            }

            await link.Session.ConnectStayAsync();
        }
        finally
        {
            slot.Gate.Release();
        }
    }

    public void EndLink(Guid accountId, Guid linkId)
    {
        if (_slots.TryGetValue(accountId, out var slot))
        {
            slot.Linking = false;
        }

        folders.DeleteLink(accountId, linkId);
    }

    public void DeleteOtherLinkStores(Guid accountId, Guid keptLinkId) => folders.DeleteOtherLinks(accountId, keptLinkId);

    public async Task<LinkedDeviceIntakeOutcome> HandleMessageAsync(
        Guid accountId, HelperNetwork network, LinkedDeviceMessage message, CancellationToken cancellationToken)
    {
        if (_slots.TryGetValue(accountId, out var slot) && slot.Removing)
        {
            return LinkedDeviceIntakeOutcome.AccountGone;
        }

        await using var scope = scopes.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<LinkedDeviceIntake>().HandleAsync(accountId, network, message, cancellationToken);
    }

    public async Task HandleRevokedAsync(Guid accountId, HelperNetwork network, string externalId, CancellationToken cancellationToken)
    {
        if (_slots.TryGetValue(accountId, out var slot) && slot.Removing)
        {
            return;
        }

        await using var scope = scopes.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<LinkedDeviceIntake>().RevokeAsync(accountId, network, externalId, cancellationToken);
    }

    private async Task TickSlotAsync(HelperSlot slot, SourceAccount account, CancellationToken cancellationToken)
    {
        if (slot.Removing || _stopping)
        {
            return;
        }

        if (WantedError(slot) is { } wanted && slot.LastErrorWritten != wanted)
        {
            await WriteErrorAsync(slot, wanted);
        }

        if (account.NeedsSignIn)
        {
            if (slot.Session is { } unlinked)
            {
                await unlinked.ShutdownAsync();
            }

            return;
        }

        if (slot.Session is null)
        {
            if (slot.Linking || !CanStart(slot))
            {
                return;
            }

            await StartAsync(slot, account, cancellationToken);
        }

        if (slot.Session is not { } session || session.Completion.IsCompleted || slot.TerminalError is not null)
        {
            return;
        }

        if (HelperWatchdog.HeartbeatMissing(Now, session.StartedUtc, session.LastHeartbeatUtc))
        {
            logger.LogWarning("Helper of account {AccountId}: {Code}", slot.AccountId, HelperFaultCodes.HeartbeatMissing);
            slot.StopCountsAsCrash = true;
            await session.DisposeAsync();
            return;
        }

        if (slot.SentPreview != account.NotifyPreviewEnabled)
        {
            await session.ConfigureAsync(account.NotifyPreviewEnabled);
            slot.SentPreview = account.NotifyPreviewEnabled;
        }

        if (slot.Network == HelperNetwork.Signal)
        {
            await WatchSignalAsync(slot, session);
            return;
        }

        if (HelperConnectionPolicy.StaysConnected(slot.Network, Now, slot.StayUntilUtc))
        {
            return;
        }

        if (slot.StayUntilUtc is not null)
        {
            slot.StayUntilUtc = null;
            await session.DisconnectAsync();
        }

        if (!slot.Draining && Now >= HelperConnectionPolicy.NextDrainUtc(slot.LastDrainStartUtc, Now, options.Value.EffectiveWhatsAppDrainMinutes))
        {
            StartDrain(slot, session);
        }
    }

    private static string? WantedError(HelperSlot slot) =>
        slot.TerminalError is { } terminal && terminal != SourceAccountErrors.SignInRequired ? terminal
        : slot.RejectedSha256 is not null ? SourceAccountErrors.HelperRejected
        : slot.Crashing ? SourceAccountErrors.HelperCrashing
        : null;

    private bool CanStart(HelperSlot slot)
    {
        if (slot.Crashing)
        {
            return false;
        }

        if (slot.TerminalError is not null)
        {
            if (slot.TerminalUntilUtc is { } until && Now >= until)
            {
                slot.TerminalError = null;
                slot.TerminalUntilUtc = null;
            }
            else
            {
                return false;
            }
        }

        return slot.NextStartUtc is not { } next || Now >= next;
    }

    private async Task StartAsync(HelperSlot slot, SourceAccount account, CancellationToken cancellationToken)
    {
        var binaryOptions = options.Value.BinaryFor(slot.Network);
        if (slot.RejectedSha256 is { } rejected)
        {
            if (string.Equals(rejected, binaryOptions.Sha256, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            slot.RejectedSha256 = null;
        }

        LinkedDeviceStoredSecret? secret;
        byte[] idKey;
        string storePath;
        IHelperProcess process;
        using (var pin = verifier.Pin(binaryOptions))
        {
            var binary = pin.Check;
            if (!binary.IsUsable)
            {
                slot.NextStartUtc = Now.AddSeconds(LinkedDeviceDefaults.MissingHelperRecheckSeconds);
                await WriteErrorAsync(slot, binary.Reason is HelperUnavailableReason.NotConfigured or HelperUnavailableReason.PathNotAbsolute
                    or HelperUnavailableReason.FileMissing ? SourceAccountErrors.HelperMissing : SourceAccountErrors.HelperRejected);
                return;
            }

            if (!TryReadSecret(account.ProtectedSecret, out secret) || !folders.Exists(account.Id, secret.LinkId))
            {
                await MarkUnlinkedAsync(slot, account.ProtectedSecret);
                return;
            }

            await using (var scope = scopes.CreateAsyncScope())
            {
                idKey = await scope.ServiceProvider.GetRequiredService<ILinkedDeviceIdKeyStore>().GetAsync(cancellationToken);
            }

            storePath = folders.StorePathOf(account.Id, secret.LinkId);
            try
            {
                process = launcher.Start(new HelperLaunchRequest(binary.VerifiedPath!, Path.GetDirectoryName(storePath)!, environment()));
            }
            catch (Exception exception) when (exception is Win32Exception or InvalidOperationException or IOException)
            {
                CryptographicOperations.ZeroMemory(idKey);
                logger.LogWarning("Helper of account {AccountId} could not be started ({ExceptionType})", slot.AccountId, exception.GetType().Name);
                await CrashedAsync(slot);
                return;
            }
        }

        var storeKey = secret.StoreKey;
        var observer = new SessionObserver(this, slot);
        var session = new HelperSession(
            process, new HelperSessionStart(account.Id, slot.Network, storePath, storeKey, idKey, account.NotifyPreviewEnabled),
            this, observer, timeProvider, logger);
        observer.Session = session;
        slot.Session = session;
        slot.SessionEnded = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        slot.ProtectedSecretUsed = account.ProtectedSecret;
        slot.SentPreview = account.NotifyPreviewEnabled;
        HelperSessionEnd? opened;
        try
        {
            opened = await session.OpenAsync(cancellationToken);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(idKey);
            CryptographicOperations.ZeroMemory(storeKey);
        }

        if (opened is not null)
        {
            return;
        }

        slot.Restart.Started(Now);
        if (slot.TerminalError is not null || session.Completion.IsCompleted)
        {
            return;
        }

        if (slot.LastErrorWritten is { } error && ClearedOnHealthyStart.Contains(error))
        {
            await WriteErrorAsync(slot, null);
        }

        if (HelperConnectionPolicy.StaysConnected(slot.Network, Now, slot.StayUntilUtc))
        {
            await session.ConnectStayAsync();
        }
    }

    private async Task<LinkSessionOpening> OpenLinkSessionAsync(
        LinkSessionRequest request, ILinkSessionListener listener, CancellationToken cancellationToken)
    {
        string storePath;
        byte[] idKey;
        IHelperProcess process;
        using (var pin = verifier.Pin(options.Value.BinaryFor(request.Network)))
        {
            var binary = pin.Check;
            if (!binary.IsUsable)
            {
                return new LinkSessionOpening(null, binary.Reason);
            }

            _slots.GetOrAdd(request.AccountId, _ => new HelperSlot(request.AccountId, request.Network, null) { MadeForLink = true }).Linking = true;
            storePath = folders.PrepareLinkFolder(request.AccountId, request.LinkId);
            await using (var scope = scopes.CreateAsyncScope())
            {
                idKey = await scope.ServiceProvider.GetRequiredService<ILinkedDeviceIdKeyStore>().GetAsync(cancellationToken);
            }

            try
            {
                process = launcher.Start(new HelperLaunchRequest(binary.VerifiedPath!, Path.GetDirectoryName(storePath)!, environment()));
            }
            catch (Exception exception) when (exception is Win32Exception or InvalidOperationException or IOException)
            {
                CryptographicOperations.ZeroMemory(idKey);
                logger.LogWarning("A linking helper could not be started ({ExceptionType})", exception.GetType().Name);
                folders.DeleteLink(request.AccountId, request.LinkId);
                return new LinkSessionOpening(null, HelperUnavailableReason.NoHello);
            }
        }

        var handler = new LinkingLineHandler(this);
        var observer = new LinkObserver(listener);
        var session = new HelperSession(
            process, new HelperSessionStart(request.AccountId, request.Network, storePath, request.StoreKey, idKey, true),
            handler, observer, timeProvider, logger);
        HelperSessionEnd? end;
        try
        {
            end = await session.OpenAsync(cancellationToken);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(idKey);
        }

        if (end is not null)
        {
            folders.DeleteLink(request.AccountId, request.LinkId);
            return new LinkSessionOpening(null, end.Code switch
            {
                HelperFaultCodes.WrongNetwork => HelperUnavailableReason.WrongNetwork,
                HelperFaultCodes.UnsupportedContract => HelperUnavailableReason.UnsupportedContract,
                _ => HelperUnavailableReason.NoHello,
            });
        }

        await session.LinkAsync(request.Method == LinkMethod.Code ? HelperContract.MethodCode : HelperContract.MethodQr, request.Phone);
        return new LinkSessionOpening(new HelperLinkSession(session, observer, handler), null);
    }

    private void ReleaseLinkSlot(Guid accountId)
    {
        if (!_slots.TryGetValue(accountId, out var slot))
        {
            return;
        }

        slot.Linking = false;
        if (slot.MadeForLink && slot.Session is null && !slot.Removing)
        {
            _slots.TryRemove(accountId, out _);
        }
    }

    private async Task RefuseAdoptionAsync(Guid accountId, HelperSlot? slot, HelperLinkSession link)
    {
        var confirmed = await link.Session.UnlinkAsync(CancellationToken.None);
        await link.Session.DisposeAsync();
        logger.LogInformation("Linked helper of account {AccountId} not adopted: the account is being removed", accountId);
        if (slot is not null)
        {
            slot.RemovalUnlink = confirmed == true ? RemoteLogoutResult.Done : RemoteLogoutResult.Failed;
        }
    }

    private async Task<RemoteLogoutResult> UnlinkWithOwnHelperAsync(Guid accountId, CancellationToken cancellationToken)
    {
        SourceAccount? account;
        await using (var scope = scopes.CreateAsyncScope())
        {
            account = await scope.ServiceProvider.GetRequiredService<ISourceAccountRepository>().FindAsync(accountId, cancellationToken);
        }

        if (account is null || SourceAccountKinds.NetworkOf(account) is not { } network
            || !TryReadSecret(account.ProtectedSecret, out var secret) || !folders.Exists(account.Id, secret.LinkId))
        {
            return RemoteLogoutResult.Failed;
        }

        byte[] idKey;
        await using (var scope = scopes.CreateAsyncScope())
        {
            idKey = await scope.ServiceProvider.GetRequiredService<ILinkedDeviceIdKeyStore>().GetAsync(cancellationToken);
        }

        var storeKey = secret.StoreKey;
        try
        {
            var storePath = folders.StorePathOf(account.Id, secret.LinkId);
            IHelperProcess process;
            using (var pin = verifier.Pin(options.Value.BinaryFor(network)))
            {
                if (!pin.Check.IsUsable)
                {
                    return RemoteLogoutResult.Failed;
                }

                try
                {
                    process = launcher.Start(new HelperLaunchRequest(pin.Check.VerifiedPath!, Path.GetDirectoryName(storePath)!, environment()));
                }
                catch (Exception exception) when (exception is Win32Exception or InvalidOperationException or IOException)
                {
                    logger.LogWarning("Helper of account {AccountId} could not be started ({ExceptionType})", accountId, exception.GetType().Name);
                    return RemoteLogoutResult.Failed;
                }
            }

            await using var session = new HelperSession(
                process, new HelperSessionStart(account.Id, network, storePath, storeKey, idKey, account.NotifyPreviewEnabled),
                this, new UnlinkOnlyObserver(), timeProvider, logger);
            if (await session.OpenAsync(cancellationToken) is not null)
            {
                return RemoteLogoutResult.Failed;
            }

            return await session.UnlinkAsync(cancellationToken) == true ? RemoteLogoutResult.Done : RemoteLogoutResult.Failed;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(idKey);
            CryptographicOperations.ZeroMemory(storeKey);
        }
    }

    private SourceConnectionTestKind StoppedKindOf(HelperSlot? slot, HelperNetwork network)
    {
        if (slot is not null)
        {
            if (slot.Crashing)
            {
                return SourceConnectionTestKind.HelperCrashing;
            }

            if (slot.RejectedSha256 is not null)
            {
                return SourceConnectionTestKind.HelperRejected;
            }

            switch (slot.TerminalError ?? slot.LastErrorWritten)
            {
                case SourceAccountErrors.HelperRejected:
                    return SourceConnectionTestKind.HelperRejected;
                case SourceAccountErrors.HelperCrashing:
                    return SourceConnectionTestKind.HelperCrashing;
                case SourceAccountErrors.HelperOutdated:
                    return SourceConnectionTestKind.HelperOutdated;
                case SourceAccountErrors.NetworkTemporaryBan:
                    return SourceConnectionTestKind.NetworkTemporaryBan;
                case SourceAccountErrors.DeviceKeysInUse:
                    return SourceConnectionTestKind.DeviceKeysInUse;
                case SourceAccountErrors.SignInRequired:
                    return SourceConnectionTestKind.SignInRequired;
                case SourceAccountErrors.HelperMissing:
                    return SourceConnectionTestKind.HelperMissing;
            }
        }

        return verifier.Verify(options.Value.BinaryFor(network)).Reason switch
        {
            null => SourceConnectionTestKind.NetworkUnreachable,
            HelperUnavailableReason.NotConfigured or HelperUnavailableReason.PathNotAbsolute or HelperUnavailableReason.FileMissing
                => SourceConnectionTestKind.HelperMissing,
            _ => SourceConnectionTestKind.HelperRejected,
        };
    }

    private IHelperProcess? StartProbe(string path, string folder)
    {
        Directory.CreateDirectory(folder);
        try
        {
            return launcher.Start(new HelperLaunchRequest(path, folder, environment()));
        }
        catch (Exception exception) when (exception is Win32Exception or InvalidOperationException or IOException)
        {
            logger.LogWarning("A probe helper could not be started ({ExceptionType})", exception.GetType().Name);
            return null;
        }
    }

    private async Task<HelperHello?> ProbeAsync(IHelperProcess? process, string folder)
    {
        try
        {
            if (process is null)
            {
                return null;
            }

            await using (process)
            {
                if (await ReadHelloAsync(process) is not { } hello)
                {
                    return null;
                }

                await EndProbeAsync(process);
                return hello;
            }
        }
        finally
        {
            DeleteProbeFolder(folder);
        }
    }

    private async Task<HelperHello?> ReadHelloAsync(IHelperProcess process)
    {
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(LinkedDeviceDefaults.HelperProbeSeconds), timeProvider);
        try
        {
            var read = await new HelperLineReader(process.StandardOutput).ReadLineAsync(limit.Token);
            return read.Kind == HelperLineReadKind.Line && HelperLineParser.Parse(read.Text!, out var line) is null
                && line!.Type == HelperContract.Hello && HelperLineParser.TryReadHello(line, out var hello) is null
                    ? hello
                    : null;
        }
        catch (Exception exception) when (exception is OperationCanceledException or IOException or ObjectDisposedException)
        {
            return null;
        }
    }

    private async Task EndProbeAsync(IHelperProcess process)
    {
        try
        {
            using var writeLimit = new CancellationTokenSource(TimeSpan.FromSeconds(LinkedDeviceDefaults.StdinWriteTimeoutSeconds), timeProvider);
            await new HelperCommandWriter(process.StandardInput).ShutdownAsync(writeLimit.Token);
            using var exitLimit = new CancellationTokenSource(TimeSpan.FromSeconds(LinkedDeviceDefaults.ShutdownGraceSeconds), timeProvider);
            await process.WaitForExitAsync(exitLimit.Token);
        }
        catch (Exception exception) when (exception is OperationCanceledException or IOException or ObjectDisposedException)
        {
            logger.LogInformation("A probe helper did not end by itself ({ExceptionType})", exception.GetType().Name);
        }
    }

    private void DeleteProbeFolder(string folder)
    {
        try
        {
            Directory.Delete(folder, recursive: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning("A probe folder could not be deleted ({ExceptionType})", exception.GetType().Name);
        }
    }

    private static void ForgetStops(HelperSlot slot)
    {
        slot.TerminalError = null;
        slot.TerminalUntilUtc = null;
        slot.Crashing = false;
        slot.RejectedSha256 = null;
        slot.LastErrorWritten = null;
        slot.NextStartUtc = null;
        slot.StopCountsAsCrash = false;
        slot.RestartNow = false;
        slot.UnreachableSinceUtc = null;
        slot.DeleteLinkAfterEnd = null;
        slot.Restart.Reset();
    }

    private void StartDrain(HelperSlot slot, HelperSession session)
    {
        slot.Draining = true;
        slot.LastDrainStartUtc = Now;
        Track(Task.Run(async () =>
        {
            try
            {
                var result = await session.DrainAsync(LinkedDeviceDefaults.WhatsAppDrainMaxSeconds, CancellationToken.None);
                var completed = result?.Completed ?? false;
                if (slot.Connection.DrainEnded(completed))
                {
                    await WriteErrorAsync(slot, SourceAccountErrors.NetworkUnreachable);
                }
                else if (completed && slot.LastErrorWritten == SourceAccountErrors.NetworkUnreachable)
                {
                    await WriteErrorAsync(slot, null);
                }

                await WriteSyncAsync(slot);
            }
            finally
            {
                slot.Draining = false;
            }
        }));
    }

    private async Task WatchSignalAsync(HelperSlot slot, HelperSession session)
    {
        if (HelperWatchdog.TrafficStale(Now, session.Connected, session.LastServerTrafficUtc))
        {
            if (HelperWatchdog.RestartInsteadOfReconnect(Now, slot.LastReconnectUtc))
            {
                slot.RestartNow = true;
                await session.DisposeAsync();
                return;
            }

            slot.LastReconnectUtc = Now;
            await session.DisconnectAsync();
            await session.ConnectStayAsync();
        }

        if (session.LastServerTrafficUtc is { } traffic && (slot.LastSyncWriteUtc is not { } written
                || (traffic > written && Now - written >= TimeSpan.FromSeconds(LinkedDeviceDefaults.LastSyncWriteMinSeconds))))
        {
            await WriteSyncAsync(slot);
        }
    }

    private async Task OnStateAsync(HelperSlot slot, HelperSession session, HelperStateReport report)
    {
        switch (report.State)
        {
            case HelperNetworkState.Outdated:
                await TerminalAsync(slot, session, SourceAccountErrors.HelperOutdated, null);
                break;
            case HelperNetworkState.KeysInUse:
                await TerminalAsync(slot, session, SourceAccountErrors.DeviceKeysInUse, null);
                break;
            case HelperNetworkState.TempBanned:
                await TerminalAsync(slot, session, SourceAccountErrors.NetworkTemporaryBan, report.UntilUtc);
                break;
            case HelperNetworkState.LoggedOut:
                slot.TerminalError = SourceAccountErrors.SignInRequired;
                if (TryReadSecret(slot.ProtectedSecretUsed, out var secret))
                {
                    slot.DeleteLinkAfterEnd = secret.LinkId;
                }

                await MarkUnlinkedAsync(slot, slot.ProtectedSecretUsed);
                break;
            case HelperNetworkState.PrimaryIdle:
                await WriteErrorAsync(slot, SourceAccountErrors.PrimaryDeviceIdle);
                break;
            case HelperNetworkState.Unreachable:
                slot.UnreachableSinceUtc ??= Now;
                if (Now - slot.UnreachableSinceUtc >= TimeSpan.FromMinutes(LinkedDeviceDefaults.NetworkUnreachableMinutes))
                {
                    await WriteErrorAsync(slot, SourceAccountErrors.NetworkUnreachable);
                }

                break;
            case HelperNetworkState.Connected:
                slot.UnreachableSinceUtc = null;
                if (slot.LastErrorWritten is SourceAccountErrors.PrimaryDeviceIdle or SourceAccountErrors.NetworkUnreachable)
                {
                    await WriteErrorAsync(slot, null);
                }

                break;
        }
    }

    private async Task TerminalAsync(HelperSlot slot, HelperSession session, string error, DateTime? untilUtc)
    {
        slot.TerminalError = error;
        slot.TerminalUntilUtc = untilUtc;
        Track(session.ShutdownAsync());
        await WriteErrorAsync(slot, error);
    }

    private async Task OnEndedAsync(HelperSlot slot, HelperSession session, HelperSessionEnd end)
    {
        var current = false;
        await slot.Gate.WaitAsync();
        try
        {
            if (!ReferenceEquals(slot.Session, session))
            {
                return;
            }

            current = true;
            slot.Session = null;
            slot.NotifiedBefore += session.Notified;
            if (slot.DeleteLinkAfterEnd is { } link)
            {
                folders.DeleteLink(slot.AccountId, link);
                slot.DeleteLinkAfterEnd = null;
            }

            if (slot.Removing || _stopping)
            {
                return;
            }

            if (end.Kind == HelperSessionEndKind.Rejected)
            {
                slot.RejectedSha256 = options.Value.BinaryFor(slot.Network).Sha256;
                await WriteErrorAsync(slot, SourceAccountErrors.HelperRejected);
                return;
            }

            if (slot.TerminalError is not null)
            {
                return;
            }

            if (slot.RestartNow)
            {
                slot.RestartNow = false;
                slot.NextStartUtc = null;
                return;
            }

            if (end is { Kind: HelperSessionEndKind.Faulted, Code: HelperFaultCodes.HandlerFailed })
            {
                slot.StopCountsAsCrash = false;
                slot.NextStartUtc = Now + slot.Restart.DistillFailed(Now);
                return;
            }

            if (end.Kind == HelperSessionEndKind.Stopped && !slot.StopCountsAsCrash)
            {
                return;
            }

            slot.StopCountsAsCrash = false;
            await CrashedAsync(slot);
        }
        finally
        {
            slot.Gate.Release();
            if (current)
            {
                slot.SessionEnded.TrySetResult();
            }
        }
    }

    private async Task CrashedAsync(HelperSlot slot)
    {
        var decision = slot.Restart.Crashed(Now);
        if (decision.GiveUp)
        {
            slot.Crashing = true;
            await WriteErrorAsync(slot, SourceAccountErrors.HelperCrashing);
            return;
        }

        slot.NextStartUtc = Now + decision.Delay;
    }

    private async Task StopAsync(HelperSlot slot)
    {
        if (slot.Session is { } session)
        {
            await session.ShutdownAsync();
        }

        _slots.TryRemove(slot.AccountId, out _);
    }

    private async Task MarkUnlinkedAsync(HelperSlot slot, string usedProtectedSecret)
    {
        slot.TerminalError ??= SourceAccountErrors.SignInRequired;
        await using var scope = scopes.CreateAsyncScope();
        var accounts = scope.ServiceProvider.GetRequiredService<ISourceAccountRepository>();
        if (await accounts.MarkNeedsSignInAsync(slot.AccountId, usedProtectedSecret, CancellationToken.None))
        {
            await WriteErrorAsync(slot, SourceAccountErrors.SignInRequired);
        }
    }

    private async Task WriteErrorAsync(HelperSlot slot, string? error)
    {
        if (slot.LastErrorWritten == error)
        {
            return;
        }

        await using var scope = scopes.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ISourceAccountRepository>().SaveLinkedDeviceErrorAsync(slot.AccountId, error, CancellationToken.None);
        slot.LastErrorWritten = error;
        if (error is not null)
        {
            logger.LogWarning("Linked-device account {AccountId}: {Error}", slot.AccountId, error);
        }
    }

    private async Task WriteSyncAsync(HelperSlot slot)
    {
        await using var scope = scopes.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ISourceAccountRepository>().SaveLinkedDeviceSyncAsync(slot.AccountId, Now, CancellationToken.None);
        slot.LastSyncWriteUtc = Now;
    }

    private bool TryReadSecret(string protectedSecret, [NotNullWhen(true)] out LinkedDeviceStoredSecret? secret)
    {
        secret = null;
        try
        {
            return LinkedDeviceStoredSecret.TryParse(protector.Unprotect(protectedSecret), out secret);
        }
        catch (CryptographicException)
        {
            return false;
        }
    }

    private void Track(Task task)
    {
        var observed = task.ContinueWith(
            done =>
            {
                if (done.Exception?.GetBaseException() is { } exception)
                {
                    logger.LogWarning("A helper supervisor background step failed ({ExceptionType})", exception.GetType().Name);
                }
            },
            CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Default);
        _background[observed] = true;
        _ = observed.ContinueWith(done => _background.TryRemove(done, out _), TaskScheduler.Default);
    }

    private sealed class UnlinkOnlyObserver : IHelperSessionObserver
    {
        public Task OnStateAsync(HelperStateReport report) => Task.CompletedTask;

        public Task OnLinkStepAsync(HelperLinkStep step) => Task.CompletedTask;

        public Task OnLinkedAsync(LinkedDeviceSelf self) => Task.CompletedTask;

        public Task OnLinkFailedAsync(string reason) => Task.CompletedTask;

        public Task OnEndedAsync(HelperSessionEnd end) => Task.CompletedTask;
    }

    private sealed class SessionObserver(HelperSupervisor owner, HelperSlot slot) : IHelperSessionObserver
    {
        internal HelperSession? Session { get; set; }

        public Task OnStateAsync(HelperStateReport report) => owner.OnStateAsync(slot, Session!, report);

        public Task OnLinkStepAsync(HelperLinkStep step) => Task.CompletedTask;

        public Task OnLinkedAsync(LinkedDeviceSelf self) => Task.CompletedTask;

        public Task OnLinkFailedAsync(string reason) => Task.CompletedTask;

        public Task OnEndedAsync(HelperSessionEnd end)
        {
            owner.Track(Task.Run(() => owner.OnEndedAsync(slot, Session!, end)));
            return Task.CompletedTask;
        }
    }
}
