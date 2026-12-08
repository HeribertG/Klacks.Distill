// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Security.Cryptography;
using Klacks.Distill.Api.Application.Constants;

namespace Klacks.Distill.Api.Infrastructure.LinkedDevices.Install;

/// <summary>
/// Downloads one file of a Signal helper release from the fixed GitHub address (into a file or into memory) and hashes it while it is
/// read; also reads the release list of the GitHub API. The client follows no redirect by itself: each one is followed here, at most
/// <see cref="SignalHelperInstallDefaults.MaxRedirects"/>, and only to HTTPS on the default port of one of
/// <see cref="SignalHelperInstallDefaults.AllowedHosts"/>, without user info. The size limit is checked against the announced length and
/// again while reading. No address is logged (a redirect target carries a signed query).
/// </summary>
/// <param name="clients">Creates the named client <see cref="SignalHelperInstallDefaults.HttpClientName"/></param>
public sealed class SignalHelperDownloader(IHttpClientFactory clients)
{
    private const int CopyBufferBytes = 81920;

    public static Uri ReleaseFileAddress(string tag, string fileName) =>
        new(string.Format(SignalHelperInstallDefaults.ReleaseUrlFormat, tag, fileName));

    /// <param name="tag">The release tag</param>
    /// <param name="fileName">One of the release's file names</param>
    /// <param name="targetPath">The file to write (must not exist)</param>
    /// <param name="maxBytes">The most the file may hold</param>
    /// <param name="cancellationToken">Ends the download</param>
    public Task<SignalHelperDownload> DownloadAsync(
        string tag, string fileName, string targetPath, long maxBytes, CancellationToken cancellationToken) =>
        FetchAsync(ReleaseFileAddress(tag, fileName), maxBytes, () => new FileStream(targetPath, FileMode.CreateNew, FileAccess.Write, FileShare.None),
            keepBytes: false, cancellationToken);

    /// <param name="address">A release file address or the release list</param>
    /// <param name="maxBytes">The most the answer may hold</param>
    /// <param name="cancellationToken">Ends the download</param>
    public Task<SignalHelperDownload> ReadAsync(Uri address, long maxBytes, CancellationToken cancellationToken) =>
        FetchAsync(address, maxBytes, () => new MemoryStream(), keepBytes: true, cancellationToken);

    private async Task<SignalHelperDownload> FetchAsync(
        Uri address, long maxBytes, Func<Stream> open, bool keepBytes, CancellationToken cancellationToken)
    {
        if (!IsAllowed(address))
        {
            return SignalHelperDownload.Ended(SignalHelperDownloadKind.ForeignHost);
        }

        var client = clients.CreateClient(SignalHelperInstallDefaults.HttpClientName);
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(TimeSpan.FromSeconds(SignalHelperInstallDefaults.TimeoutSeconds));
        var token = limit.Token;
        try
        {
            for (var hop = 0; hop <= SignalHelperInstallDefaults.MaxRedirects; hop++)
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, address);
                using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token);
                if (IsRedirect(response.StatusCode))
                {
                    if (response.Headers.Location is not { } location || !IsAllowed(location = new Uri(address, location)))
                    {
                        return SignalHelperDownload.Ended(SignalHelperDownloadKind.ForeignHost);
                    }

                    address = location;
                    continue;
                }

                if (response.StatusCode == HttpStatusCode.NotFound)
                {
                    return SignalHelperDownload.Ended(SignalHelperDownloadKind.NotFound);
                }

                if (response.StatusCode != HttpStatusCode.OK)
                {
                    return SignalHelperDownload.Ended(SignalHelperDownloadKind.Failed);
                }

                if (response.Content.Headers.ContentLength > maxBytes)
                {
                    return SignalHelperDownload.Ended(SignalHelperDownloadKind.TooLarge);
                }

                await using var target = open();
                return await CopyAsync(response, target, maxBytes, keepBytes, token);
            }

            return SignalHelperDownload.Ended(SignalHelperDownloadKind.Failed);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested
            && exception is HttpRequestException or OperationCanceledException or IOException)
        {
            return SignalHelperDownload.Ended(SignalHelperDownloadKind.Failed);
        }
    }

    private static bool IsRedirect(HttpStatusCode status) =>
        status is HttpStatusCode.MovedPermanently or HttpStatusCode.Found or HttpStatusCode.SeeOther
            or HttpStatusCode.TemporaryRedirect or HttpStatusCode.PermanentRedirect;

    private static bool IsAllowed(Uri address) =>
        address.Scheme == Uri.UriSchemeHttps && address.IsDefaultPort && string.IsNullOrEmpty(address.UserInfo)
        && SignalHelperInstallDefaults.AllowedHosts.Contains(address.Host);

    private static async Task<SignalHelperDownload> CopyAsync(
        HttpResponseMessage response, Stream target, long maxBytes, bool keepBytes, CancellationToken cancellationToken)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        await using var source = await response.Content.ReadAsStreamAsync(cancellationToken);
        var buffer = new byte[CopyBufferBytes];
        long total = 0;
        int read;
        while ((read = await source.ReadAsync(buffer, cancellationToken)) > 0)
        {
            total += read;
            if (total > maxBytes)
            {
                return SignalHelperDownload.Ended(SignalHelperDownloadKind.TooLarge);
            }

            hash.AppendData(buffer, 0, read);
            await target.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
        }

        return new SignalHelperDownload(
            SignalHelperDownloadKind.Done, Convert.ToHexStringLower(hash.GetHashAndReset()),
            keepBytes && target is MemoryStream memory ? memory.ToArray() : null);
    }
}
