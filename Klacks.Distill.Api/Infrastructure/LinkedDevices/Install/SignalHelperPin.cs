// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Reflection;
using System.Text.RegularExpressions;
using Klacks.Distill.Api.Application.Constants;

namespace Klacks.Distill.Api.Infrastructure.LinkedDevices.Install;

/// <summary>
/// The Signal helper release Distill was built with: <c>deploy/distill-sm.pin</c>, compiled into the Api as a resource. It names the
/// release tag, the SHA-256 of <c>distill-sm-linux-amd64</c> (<see cref="LinuxAmd64Sha256"/>), of the release's <c>SHA256SUMS</c>
/// (<see cref="ChecksumsSha256"/>, which vouches for the binaries of the other targets) and of <c>THIRD-PARTY-NOTICES.txt</c>. Nothing of
/// it ever comes from a request or the network.
/// </summary>
/// <param name="Tag">The release tag, <c>distill-sm-vYYYY.MM.N</c></param>
/// <param name="LinuxAmd64Sha256">SHA-256 of <c>distill-sm-linux-amd64</c>, lower-case hex</param>
/// <param name="ChecksumsSha256">SHA-256 of <c>SHA256SUMS</c>, lower-case hex</param>
/// <param name="NoticesSha256">SHA-256 of <c>THIRD-PARTY-NOTICES.txt</c>, lower-case hex</param>
public sealed partial record SignalHelperPin(string Tag, string LinuxAmd64Sha256, string ChecksumsSha256, string NoticesSha256)
{
    private const string TagKey = "tag";
    private const string LinuxAmd64Key = "sha256";
    private const string ChecksumsKey = "sums-sha256";
    private const string NoticesKey = "notices-sha256";
    private const string InvalidPinMessage = "The built-in distill-sm pin needs tag, sha256, sums-sha256 and notices-sha256.";
    private const int FieldsPerLine = 2;
    private const string MissingResourceMessage = "The built-in distill-sm pin is missing.";

    private static readonly char[] Blanks = [' ', '\t'];

    /// <summary>
    /// Reads the pin compiled into the Api.
    /// </summary>
    public static SignalHelperPin Embedded()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(SignalHelperInstallDefaults.PinResourceName)
            ?? throw new InvalidOperationException(MissingResourceMessage);
        using var reader = new StreamReader(stream);
        return Parse(reader.ReadToEnd()) ?? throw new InvalidOperationException(InvalidPinMessage);
    }

    /// <summary>
    /// Parses the pin file: one <c>key value</c> per line; null when a key is missing, repeated or malformed.
    /// </summary>
    /// <param name="text">The content of the pin file</param>
    public static SignalHelperPin? Parse(string text)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var line in text.Split('\n'))
        {
            var fields = line.Trim().Split(Blanks, StringSplitOptions.RemoveEmptyEntries);
            if (fields.Length == FieldsPerLine && !values.TryAdd(fields[0], fields[1]))
            {
                return null;
            }
        }

        return values.TryGetValue(TagKey, out var tag) && TagPattern().IsMatch(tag)
            && values.TryGetValue(LinuxAmd64Key, out var linux) && HashPattern().IsMatch(linux)
            && values.TryGetValue(ChecksumsKey, out var sums) && HashPattern().IsMatch(sums)
            && values.TryGetValue(NoticesKey, out var notices) && HashPattern().IsMatch(notices)
                ? new SignalHelperPin(tag, linux, sums, notices)
                : null;
    }

    [GeneratedRegex(@"^distill-sm-v\d{4}\.\d{2}\.\d+$")]
    internal static partial Regex TagPattern();

    [GeneratedRegex("^[0-9a-f]{64}$")]
    private static partial Regex HashPattern();
}
