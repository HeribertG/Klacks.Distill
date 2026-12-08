// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Concurrent;
using System.ComponentModel;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.LinkedDevices.Install;

namespace Klacks.Distill.Api.Infrastructure.LinkedDevices;

/// <summary>
/// The helper list: verifies each configured binary and probes a usable one until a probe read its <c>hello</c>, which is kept per
/// network and checksum (the pinned file is started in a temp folder, only its <c>hello</c> is read within
/// <see cref="LinkedDeviceDefaults.HelperProbeSeconds"/>, bounded by that limit only, never by the request; then it gets
/// <c>shutdown</c>; never <c>start</c>, so a probe gets no key; a probe without a <c>hello</c> is not kept).
/// </summary>
/// <param name="locator">Checks and pins the binary of each network</param>
/// <param name="launcher">Starts the probe process</param>
/// <param name="environment">The complete environment of a helper</param>
/// <param name="timeProvider">"Now" and every limit</param>
/// <param name="logger">Logs codes</param>
public sealed class HelperProbe(
    HelperBinaryLocator locator,
    IHelperProcessLauncher launcher,
    Func<IReadOnlyDictionary<string, string>> environment,
    TimeProvider timeProvider,
    ILogger<HelperProbe> logger)
{
    private const string ProbeFolderPrefix = "distill-probe-";

    private readonly ConcurrentDictionary<string, HelperHello> _probes = new(StringComparer.OrdinalIgnoreCase);

    private DateTime Now => timeProvider.GetUtcNow().UtcDateTime;

    public async Task<IReadOnlyList<LinkedDeviceHelperInfo>> ListHelpersAsync(CancellationToken cancellationToken)
    {
        await locator.RefreshReleaseListIfDueAsync(cancellationToken);
        var helpers = new List<LinkedDeviceHelperInfo>();
        foreach (var network in Enum.GetValues<HelperNetwork>())
        {
            var probeKey = $"{network}:{locator.Sha256Of(network)}";
            HelperHello? hello;
            IHelperProcess? probe = null;
            string? probeFolder = null;
            using (var pin = locator.Pin(network))
            {
                if (!pin.Check.IsUsable)
                {
                    var install = locator.InstallStateOf(network, binaryUsable: false);
                    helpers.Add(new LinkedDeviceHelperInfo(
                        network, false, pin.Check.Reason, null, null, null, false, install.Installable, install.UpdateAvailable));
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
            var state = locator.InstallStateOf(network, binaryUsable: true);
            helpers.Add(new LinkedDeviceHelperInfo(
                network, reason is null, reason, hello?.HelperVersion, hello?.BuiltUtc, ageDays, ageDays >= warningDays, state.Installable,
                state.UpdateAvailable));
        }

        return helpers;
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
}
