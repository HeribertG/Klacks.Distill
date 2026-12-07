// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using Shouldly;

namespace Klacks.Distill.Tests.Architecture;

/// <summary>
/// Distill reads a mailbox and never changes it (design D14, plan 1j-B): every folder is opened read-only, the code that names
/// MailKit calls only the read members listed here (connect, sign in, open read-only, search, fetch the message with
/// <c>BODY.PEEK[]</c>, fetch UID and FLAGS, disconnect), and MailKit stays at the version whose message fetch was checked. A new
/// member needs a review that it reads only, then an entry here with its reason.
/// </summary>
[TestFixture]
public partial class ImapReadOnlyGuardTests
{
    private const string MailKitMarker = "MailKit";
    private const string ReadOnlyAccess = "FolderAccess.ReadOnly";
    private const string PinnedMailKit = "<PackageReference Include=\"MailKit\" Version=\"4.18.1\" />";

    private static readonly Dictionary<string, string> AllowedAsyncMembers = new(StringComparer.Ordinal)
    {
        ["ConnectAsync"] = "opens the TLS connection",
        ["AuthenticateAsync"] = "signs in (password or OAuth access token)",
        ["GetFolderAsync"] = "looks up the configured folder",
        ["OpenAsync"] = "opens the folder; only with FolderAccess.ReadOnly (EXAMINE), checked below",
        ["OpenReadOnlyAsync"] = "Distill's own wrapper around the read-only open",
        ["SearchAsync"] = "UID SEARCH, reads nothing of the message",
        ["GetMessageAsync"] = "fetches the message with BODY.PEEK[], which never sets \\Seen",
        ["FetchAsync"] = "UID FETCH of UID and FLAGS only (ImapReadStateReader.FlagsOnly)",
        ["DisconnectAsync"] = "LOGOUT",
        ["CollectAsync"] = "Distill's own helper that calls GetMessageAsync",
        ["FindAsync"] = "Distill's own helper that calls SearchAsync and GetMessageAsync",
        ["ReadAsync"] = "Distill's own helper that calls FetchAsync",
    };

    [Test]
    public void Every_folder_is_opened_read_only()
    {
        var opens = MailKitFiles()
            .SelectMany(path => FolderOpen().Matches(File.ReadAllText(path)).Select(match => (Path: RepositoryPaths.Relative(path), match.Value)))
            .ToList();

        opens.ShouldNotBeEmpty();
        opens.Where(open => !open.Value.Contains(ReadOnlyAccess, StringComparison.Ordinal)).ShouldBeEmpty();
    }

    [Test]
    public void The_mail_code_calls_only_the_read_members_of_mailkit()
    {
        var called = MailKitFiles()
            .SelectMany(path => AsyncMemberCall().Matches(File.ReadAllText(path)).Select(match => match.Groups["name"].Value))
            .Distinct()
            .ToList();

        called.ShouldContain("FetchAsync");
        called.Where(name => !AllowedAsyncMembers.ContainsKey(name)).ShouldBeEmpty(
            "A file that names MailKit calls a member that is not known to only read. Check that it changes nothing in the mailbox, "
            + "then add it with its reason to AllowedAsyncMembers in ImapReadOnlyGuardTests.");
    }

    [Test]
    public void The_open_scan_sees_a_read_write_open()
    {
        FolderOpen().Matches("await folder.OpenAsync(FolderAccess.ReadWrite, token);").Single().Value
            .ShouldNotContain(ReadOnlyAccess);
    }

    [Test]
    public void Mailkit_stays_at_the_version_whose_message_fetch_was_checked()
    {
        var project = File.ReadAllText(Path.Combine(RepositoryPaths.ApiRoot(), "Klacks.Distill.Api.csproj"));

        project.ShouldContain(
            PinnedMailKit,
            customMessage: "A new MailKit version needs a review that GetMessageAsync still fetches with BODY.PEEK[] and that FetchAsync "
                + "with UniqueId | Flags still sends FLAGS only; then change the pin here.");
    }

    private static IEnumerable<string> MailKitFiles() =>
        RepositoryPaths.ApiSourceFiles().Where(path => File.ReadAllText(path).Contains(MailKitMarker, StringComparison.Ordinal));

    [GeneratedRegex(@"\.Open(Async)?\([^)]*\)")]
    private static partial Regex FolderOpen();

    [GeneratedRegex(@"\.(?<name>[A-Z][A-Za-z]*Async)\(")]
    private static partial Regex AsyncMemberCall();
}
