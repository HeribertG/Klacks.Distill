// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Domain.Enums;
using Microsoft.Extensions.Options;

namespace Klacks.Distill.Api.Infrastructure.LinkedDevices.Install;

/// <summary>
/// Which binary the helper of a network is: the configured one (<c>Helpers:&lt;network&gt;:Path</c> and <c>Sha256</c>, full D8 check),
/// or, for Signal without a configured path, the one Distill installed itself (<see cref="ManagedSignalHelper"/>, checked against the
/// built-in pin). Read on every call, so an install is used from the next check on without a restart.
/// </summary>
/// <param name="verifier">Checks and pins a binary</param>
/// <param name="options">The <c>Helpers</c> section</param>
/// <param name="managed">The Signal helper Distill installs itself</param>
/// <param name="discovery">The newest published Signal helper release, as last read</param>
public sealed class HelperBinaryLocator(
    HelperBinaryVerifier verifier, IOptions<LinkedDeviceHelperOptions> options, ManagedSignalHelper managed, SignalHelperReleaseDiscovery discovery)
{
    public bool IsManaged(HelperNetwork network) =>
        network == HelperNetwork.Signal && string.IsNullOrWhiteSpace(options.Value.Signal.Path);

    /// <summary>
    /// Reads the release list when it is due (see <see cref="SignalHelperReleaseDiscovery"/>), at most
    /// <see cref="SignalHelperInstallDefaults.ReleaseCheckWaitSeconds"/> seconds; a list that cannot be read changes nothing.
    /// </summary>
    public async Task RefreshReleaseListIfDueAsync(CancellationToken cancellationToken)
    {
        if (!IsManaged(HelperNetwork.Signal) || managed.Asset is null)
        {
            return;
        }

        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(TimeSpan.FromSeconds(SignalHelperInstallDefaults.ReleaseCheckWaitSeconds));
        try
        {
            await discovery.RefreshIfDueAsync(limit.Token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
        }
    }

    public HelperBinaryPin Pin(HelperNetwork network) =>
        !IsManaged(network) ? verifier.Pin(options.Value.BinaryFor(network))
        : managed.CurrentBinary() is { } binary ? verifier.PinManaged(binary.Path, binary.Sha256)
        : new HelperBinaryPin(HelperBinaryCheck.Refused(HelperUnavailableReason.NotConfigured), null);

    public HelperBinaryCheck Verify(HelperNetwork network)
    {
        using var pin = Pin(network);
        return pin.Check;
    }

    public string? Sha256Of(HelperNetwork network) =>
        IsManaged(network) ? managed.ExpectedSha256() : options.Value.BinaryFor(network).Sha256?.Trim();

    /// <summary>
    /// For the Signal helper Distill manages: installable when its binary fails the check (missing, wrong hash; an install would replace
    /// it), never for a binary that passed the check but not the probe (an install would find it already installed); an update when a
    /// binary that fails the check has an older install next to it, or the release list names a newer tag than the installed one and
    /// Distill holds a key to verify it (without a key no newer release can be installed, so none is offered).
    /// </summary>
    /// <param name="network">The network</param>
    /// <param name="binaryUsable">Whether the binary passed the check (before any probe)</param>
    public HelperInstallState InstallStateOf(HelperNetwork network, bool binaryUsable)
    {
        if (!IsManaged(network) || managed.Asset is null)
        {
            return HelperInstallState.None;
        }

        var installed = SignalHelperVersion.FromTag(managed.InstalledTag);
        var newer = managed.CanVerifySignedReleases && installed is not null
            && SignalHelperVersion.FromTag(discovery.NewestTag) is { } newest && newest > installed;
        return binaryUsable ? new HelperInstallState(false, newer) : new HelperInstallState(true, newer || managed.HasOtherRelease());
    }
}
