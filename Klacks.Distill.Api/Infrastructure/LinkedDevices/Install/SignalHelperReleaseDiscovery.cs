// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Klacks.Distill.Api.Application.Constants;

namespace Klacks.Distill.Api.Infrastructure.LinkedDevices.Install;

/// <summary>
/// Finds the newest published Signal helper release without a Distill update: reads the public release list of the GitHub API (no
/// credentials) and keeps the highest tag <c>distill-sm-vYYYY.MM.N</c> of a release that is neither a draft nor a pre-release and carries
/// <c>manifest.json</c> and <c>manifest.json.sig</c>. The list is only a hint: what is installed is decided by the signed manifest.
/// Read at most every <see cref="SignalHelperInstallDefaults.ReleaseCheckHours"/> hours (after a failure, such as a rate limit or no
/// network, again after <see cref="SignalHelperInstallDefaults.ReleaseCheckRetryMinutes"/> minutes; the last known tag is kept), and
/// whenever the owner starts an install. Only one read runs at a time; a second caller does not wait for it.
/// </summary>
/// <param name="downloader">Reads the release list</param>
/// <param name="timeProvider">"Now"</param>
/// <param name="logger">Logs codes</param>
public sealed class SignalHelperReleaseDiscovery(
    SignalHelperDownloader downloader, TimeProvider timeProvider, ILogger<SignalHelperReleaseDiscovery> logger)
{
    private const string TagNameProperty = "tag_name";
    private const string DraftProperty = "draft";
    private const string PrereleaseProperty = "prerelease";
    private const string AssetsProperty = "assets";
    private const string NameProperty = "name";

    private readonly SemaphoreSlim _gate = new(1, 1);
    private DateTimeOffset _nextCheck = DateTimeOffset.MinValue;

    public string? NewestTag { get; private set; }

    public async Task RefreshIfDueAsync(CancellationToken cancellationToken)
    {
        if (timeProvider.GetUtcNow() >= _nextCheck)
        {
            await RefreshAsync(cancellationToken);
        }
    }

    public async Task<string?> RefreshAsync(CancellationToken cancellationToken)
    {
        if (!await _gate.WaitAsync(TimeSpan.Zero, cancellationToken))
        {
            return NewestTag;
        }

        try
        {
            _nextCheck = timeProvider.GetUtcNow().AddMinutes(SignalHelperInstallDefaults.ReleaseCheckRetryMinutes);
            var list = await downloader.ReadAsync(
                new Uri(SignalHelperInstallDefaults.ReleaseListUrl), SignalHelperInstallDefaults.MaxReleaseListBytes, cancellationToken);
            var found = list.Kind == SignalHelperDownloadKind.Done ? NewestSignedTag(list.Bytes!) : null;
            var ok = list.Kind == SignalHelperDownloadKind.Done && found is not null;
            if (ok)
            {
                NewestTag = found;
            }
            else
            {
                if (list.Kind == SignalHelperDownloadKind.Done)
                {
                    logger.LogInformation("The Signal helper release list names no signed release");
                }
                else
                {
                    logger.LogInformation("The Signal helper release list could not be read ({Kind})", list.Kind);
                }
            }

            _nextCheck = timeProvider.GetUtcNow().Add(ok
                ? TimeSpan.FromHours(SignalHelperInstallDefaults.ReleaseCheckHours)
                : TimeSpan.FromMinutes(SignalHelperInstallDefaults.ReleaseCheckRetryMinutes));
            return NewestTag;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <param name="releaseList">The answer of the GitHub release list</param>
    /// <returns>The highest signed, published Signal helper tag; null when the list holds none or cannot be read</returns>
    public static string? NewestSignedTag(byte[] releaseList)
    {
        try
        {
            using var document = JsonDocument.Parse(
                releaseList, new JsonDocumentOptions { MaxDepth = SignalHelperInstallDefaults.ReleaseListMaxJsonDepth });
            if (document.RootElement.ValueKind != JsonValueKind.Array)
            {
                return null;
            }

            return document.RootElement.EnumerateArray()
                .Where(IsSignedPublished)
                .Select(release => (Tag: release.GetProperty(TagNameProperty).GetString()!,
                    Version: SignalHelperVersion.FromTag(release.GetProperty(TagNameProperty).GetString())!))
                .OrderByDescending(entry => entry.Version)
                .Select(entry => entry.Tag)
                .FirstOrDefault();
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static bool IsSignedPublished(JsonElement release)
    {
        if (release.ValueKind != JsonValueKind.Object
            || !release.TryGetProperty(TagNameProperty, out var tag) || tag.ValueKind != JsonValueKind.String
            || SignalHelperVersion.FromTag(tag.GetString()) is null
            || !release.TryGetProperty(DraftProperty, out var draft) || draft.ValueKind != JsonValueKind.False
            || !release.TryGetProperty(PrereleaseProperty, out var prerelease) || prerelease.ValueKind != JsonValueKind.False
            || !release.TryGetProperty(AssetsProperty, out var assets) || assets.ValueKind != JsonValueKind.Array)
        {
            return false;
        }

        var names = assets.EnumerateArray()
            .Where(asset => asset.ValueKind == JsonValueKind.Object && asset.TryGetProperty(NameProperty, out var name)
                && name.ValueKind == JsonValueKind.String)
            .Select(asset => asset.GetProperty(NameProperty).GetString())
            .ToHashSet(StringComparer.Ordinal);
        return names.Contains(SignalHelperInstallDefaults.ManifestFileName) && names.Contains(SignalHelperInstallDefaults.SignatureFileName);
    }
}
