// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Tests.Architecture;

/// <summary>
/// The one definition of "the mail code" that the IMAP guards share: every API file under <c>Infrastructure/Mail/</c>, and every
/// API file that names MailKit, <c>ImapFolderSession</c> or <c>IMailFolder</c>, wherever it lies. A file that reaches the folder
/// through <c>session.Folder</c> without naming MailKit is mail code all the same. The one allowance: a mail file that names none of
/// the markers may call the listed members of other types that share a name with a MailKit member (a <c>StringBuilder</c>).
/// </summary>
internal static class MailCodeFiles
{
    internal const string MailFolder = "Infrastructure/Mail/";
    internal const string MessageMapperFile = MailFolder + "ImapMessageMapper.cs";
    internal const string AppendMember = "Append";

    private const char Slash = '/';

    internal static readonly string[] Markers = ["MailKit", "ImapFolderSession", "IMailFolder"];

    internal static readonly IReadOnlyDictionary<string, string[]> NonMailKitMembers = new Dictionary<string, string[]>(StringComparer.Ordinal)
    {
        [MessageMapperFile] = [AppendMember],
    };

    internal static IReadOnlyList<string> Paths() =>
        RepositoryPaths.ApiSourceFiles().Where(path => IsMailCode(RepositoryPaths.Relative(path), File.ReadAllText(path))).ToList();

    internal static bool IsMailCode(string relativePath, string source) =>
        Normalised(relativePath).StartsWith(MailFolder, StringComparison.Ordinal) || NamesAMarker(source);

    internal static bool NamesAMarker(string source) => Markers.Any(marker => source.Contains(marker, StringComparison.Ordinal));

    internal static IReadOnlyList<string> AllowedNonMailKitMembers(string relativePath, string source) =>
        !NamesAMarker(source) && NonMailKitMembers.TryGetValue(Normalised(relativePath), out var members) ? members : [];

    internal static string Normalised(string relativePath) => relativePath.Replace('\\', Slash);
}
