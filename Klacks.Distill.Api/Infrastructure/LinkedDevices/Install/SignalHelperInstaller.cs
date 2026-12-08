// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Infrastructure.LinkedDevices.Install;

/// <summary>
/// Installs the newest Signal helper Distill may run. Refused when an own path is configured (<c>Helpers:Signal:Path</c>, never
/// overwritten), when no build fits this machine and while another install runs. The target is the newest tag of the release list
/// (read again now), but never older than the tag of the built-in pin (the minimum), and only with a compiled-in key (without one the
/// target is the pinned tag); when the installed release is usable and not older than the target, nothing is downloaded. What vouches
/// for the files: for the pinned tag the release's <c>SHA256SUMS</c>, checked against the pin; for a newer tag the signed
/// <c>manifest.json</c>, verified with the compiled-in key and signed for exactly that tag (anti-rollback). Leftover staging folders of
/// an install that was cut off are removed first. The notices and the binary of this machine are downloaded into a private staging
/// folder below <c>&lt;helpers&gt;/bin</c> and checked against those hashes; only when all match is the staging folder moved into place
/// as <c>&lt;helpers&gt;/bin/&lt;tag&gt;</c> with one rename (after an older folder of the same tag was removed; on Linux the binary gets
/// mode 0555 first and the tag folder 0500 afterwards, so D8's write checks hold), and every other tag folder is removed, also a newer
/// one that was broken (a folder that cannot be removed stays and is logged). When a newer tag fails and no usable helper is installed,
/// the pinned tag is installed instead. On any refusal the staging folder is deleted. Logs the tag and codes only, never an address or
/// file content.
/// </summary>
/// <param name="locator">Tells whether Signal uses the installed binary and whether it is usable</param>
/// <param name="managed">The installed Signal helper, the built-in pin and the signature check</param>
/// <param name="folders">Creates the private binary root</param>
/// <param name="downloader">Downloads one release file</param>
/// <param name="discovery">Reads the newest published release</param>
/// <param name="logger">Logs the outcome</param>
public sealed class SignalHelperInstaller(
    HelperBinaryLocator locator,
    ManagedSignalHelper managed,
    HelperStoreFolders folders,
    SignalHelperDownloader downloader,
    SignalHelperReleaseDiscovery discovery,
    ILogger<SignalHelperInstaller> logger) : ISignalHelperInstaller
{
    private const UnixFileMode LockedFolderMode = UnixFileMode.UserRead | UnixFileMode.UserExecute;
    private const UnixFileMode OpenFolderMode = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute;
    private const UnixFileMode ExecutableMode = UnixFileMode.UserRead | UnixFileMode.UserExecute | UnixFileMode.GroupRead
        | UnixFileMode.GroupExecute | UnixFileMode.OtherRead | UnixFileMode.OtherExecute;

    private readonly SemaphoreSlim _gate = new(1, 1);

    public async Task<SignalHelperInstallOutcome> InstallAsync(CancellationToken cancellationToken)
    {
        if (!locator.IsManaged(HelperNetwork.Signal))
        {
            return SignalHelperInstallOutcome.CustomPath;
        }

        if (managed.Asset is not { } asset)
        {
            return SignalHelperInstallOutcome.Unsupported;
        }

        if (!await _gate.WaitAsync(TimeSpan.Zero, cancellationToken))
        {
            return SignalHelperInstallOutcome.Busy;
        }

        try
        {
            var target = TargetTag(await discovery.RefreshAsync(cancellationToken));
            var installed = SignalHelperVersion.FromTag(managed.InstalledTag);
            if (installed is not null && installed >= SignalHelperVersion.FromTag(target)! && locator.Verify(HelperNetwork.Signal).IsUsable)
            {
                RemoveReleasesExcept(managed.CurrentTag);
                return SignalHelperInstallOutcome.AlreadyInstalled;
            }

            var outcome = await InstallReleaseAsync(target, asset, cancellationToken);
            logger.LogInformation("Signal helper install of {Tag} ended with {Outcome}", target, outcome);
            if (outcome == SignalHelperInstallOutcome.Installed || target == managed.Pin.Tag || locator.Verify(HelperNetwork.Signal).IsUsable)
            {
                return outcome;
            }

            var pinned = await InstallReleaseAsync(managed.Pin.Tag, asset, cancellationToken);
            logger.LogInformation("Signal helper install of the pinned {Tag} ended with {Outcome}", managed.Pin.Tag, pinned);
            return pinned == SignalHelperInstallOutcome.Installed ? pinned : outcome;
        }
        finally
        {
            _gate.Release();
        }
    }

    private string TargetTag(string? newest) =>
        managed.CanVerifySignedReleases && SignalHelperVersion.FromTag(newest) is { } version && version > managed.Minimum
            ? newest!
            : managed.Pin.Tag;

    private async Task<SignalHelperInstallOutcome> InstallReleaseAsync(string tag, string asset, CancellationToken cancellationToken)
    {
        string staging;
        try
        {
            var root = folders.PrepareBinaryRoot();
            foreach (var leftover in Directory.EnumerateDirectories(root, $"{SignalHelperInstallDefaults.StagingFolderPrefix}*").ToList())
            {
                DeleteQuietly(leftover);
            }

            staging = Path.Combine(root, $"{SignalHelperInstallDefaults.StagingFolderPrefix}{Guid.NewGuid():N}");
            Directory.CreateDirectory(staging);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning("The Signal helper folder could not be prepared ({ExceptionType})", exception.GetType().Name);
            return SignalHelperInstallOutcome.WriteFailed;
        }

        try
        {
            var outcome = await DownloadAndCheckAsync(tag, staging, asset, cancellationToken);
            return outcome == SignalHelperInstallOutcome.Installed ? Activate(tag, staging, asset) : outcome;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning("The Signal helper could not be written ({ExceptionType})", exception.GetType().Name);
            return SignalHelperInstallOutcome.WriteFailed;
        }
        finally
        {
            DeleteQuietly(staging);
        }
    }

    private async Task<SignalHelperInstallOutcome> DownloadAndCheckAsync(
        string tag, string staging, string asset, CancellationToken cancellationToken)
    {
        var vouching = tag == managed.Pin.Tag
            ? new[] { SignalHelperInstallDefaults.ChecksumsFileName }
            : new[] { SignalHelperInstallDefaults.ManifestFileName, SignalHelperInstallDefaults.SignatureFileName };
        var read = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        foreach (var name in vouching)
        {
            var file = await downloader.ReadAsync(SignalHelperDownloader.ReleaseFileAddress(tag, name), LimitOf(name), cancellationToken);
            if (file.Kind == SignalHelperDownloadKind.NotFound)
            {
                return SignalHelperInstallOutcome.NotPublished;
            }

            if (OutcomeOf(file) is { } refused)
            {
                return refused;
            }

            read[name] = file.Bytes!;
        }

        if (managed.ExpectationFrom(
                tag, read.GetValueOrDefault(SignalHelperInstallDefaults.ManifestFileName),
                read.GetValueOrDefault(SignalHelperInstallDefaults.SignatureFileName),
                read.GetValueOrDefault(SignalHelperInstallDefaults.ChecksumsFileName)) is not { } expected)
        {
            return SignalHelperInstallOutcome.CheckFailed;
        }

        foreach (var (name, bytes) in read)
        {
            await File.WriteAllBytesAsync(Path.Combine(staging, name), bytes, cancellationToken);
        }

        var notices = await downloader.DownloadAsync(
            tag, SignalHelperInstallDefaults.NoticesFileName, Path.Combine(staging, SignalHelperInstallDefaults.NoticesFileName),
            SignalHelperInstallDefaults.MaxNoticesBytes, cancellationToken);
        if (OutcomeOf(notices) is { } noticesRefused)
        {
            return noticesRefused;
        }

        if (notices.Sha256 != expected.NoticesSha256)
        {
            return SignalHelperInstallOutcome.CheckFailed;
        }

        var binary = await downloader.DownloadAsync(
            tag, asset, Path.Combine(staging, asset), SignalHelperInstallDefaults.MaxBinaryBytes, cancellationToken);
        if (OutcomeOf(binary) is { } binaryRefused)
        {
            return binaryRefused;
        }

        return binary.Sha256 == expected.BinarySha256 ? SignalHelperInstallOutcome.Installed : SignalHelperInstallOutcome.CheckFailed;
    }

    private static long LimitOf(string name) =>
        name switch
        {
            SignalHelperInstallDefaults.ManifestFileName => SignalHelperInstallDefaults.MaxManifestBytes,
            SignalHelperInstallDefaults.SignatureFileName => SignalHelperInstallDefaults.MaxSignatureBytes,
            _ => SignalHelperInstallDefaults.MaxChecksumsBytes,
        };

    private static SignalHelperInstallOutcome? OutcomeOf(SignalHelperDownload download) =>
        download.Kind switch
        {
            SignalHelperDownloadKind.Done => null,
            SignalHelperDownloadKind.TooLarge => SignalHelperInstallOutcome.CheckFailed,
            _ => SignalHelperInstallOutcome.DownloadFailed,
        };

    private SignalHelperInstallOutcome Activate(string tag, string staging, string asset)
    {
        var target = managed.FolderOf(tag);
        try
        {
            if (!OperatingSystem.IsWindows())
            {
                File.SetUnixFileMode(Path.Combine(staging, asset), ExecutableMode);
            }

            if (Directory.Exists(target))
            {
                Unlock(target);
                Directory.Delete(target, recursive: true);
            }

            Directory.Move(staging, target);
            if (!OperatingSystem.IsWindows())
            {
                File.SetUnixFileMode(target, LockedFolderMode);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning("The Signal helper could not be put in place ({ExceptionType})", exception.GetType().Name);
            return SignalHelperInstallOutcome.WriteFailed;
        }

        RemoveReleasesExcept(tag);
        return SignalHelperInstallOutcome.Installed;
    }

    private void RemoveReleasesExcept(string tag)
    {
        foreach (var other in managed.ReleaseFoldersExcept(tag))
        {
            DeleteQuietly(other);
        }
    }

    private static void Unlock(string folder)
    {
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(folder, OpenFolderMode);
        }
    }

    private void DeleteQuietly(string folder)
    {
        try
        {
            if (Directory.Exists(folder))
            {
                Unlock(folder);
                Directory.Delete(folder, recursive: true);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning("A Signal helper folder could not be removed ({ExceptionType})", exception.GetType().Name);
        }
    }
}
