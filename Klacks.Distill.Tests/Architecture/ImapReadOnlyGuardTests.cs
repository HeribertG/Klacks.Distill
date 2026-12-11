// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using MailKit;
using Shouldly;

namespace Klacks.Distill.Tests.Architecture;

/// <summary>
/// Distill reads a mailbox and never changes it (design D14, plan 1j-B): every folder is opened read-only, the mail code
/// (<see cref="MailCodeFiles"/>) calls only the read members listed here (connect, sign in, open read-only, search, fetch the message
/// with <c>BODY.PEEK[]</c>, fetch UID and FLAGS, disconnect), synchronous or asynchronous, and MailKit stays at the version whose
/// message fetch was checked. A call counts as a MailKit call when MailKit's folder, store or client types declare a method of that
/// name or MailKit extends them with one, so a new write member of MailKit is refused without being listed. A new member needs a review that it reads only, then an
/// entry here with its reason. The text scan does not see generic calls (<c>Name&lt;T&gt;(</c>), method groups passed without a
/// call, or member names that contain digits.
/// </summary>
[TestFixture]
public partial class ImapReadOnlyGuardTests
{
    private const string ReadOnlyAccess = "FolderAccess.ReadOnly";
    private const string PinnedMailKit = "<PackageReference Include=\"MailKit\" Version=\"4.18.1\" />";
    private const string ProbePath = MailCodeFiles.MailFolder + "Probe.cs";

    private static readonly Dictionary<string, string> AllowedAsyncMembers = new(StringComparer.Ordinal)
    {
        ["ConnectAsync"] = "opens the TLS connection",
        ["ConnectSocketAsync"] = "Distill's connect guard: the socket to the checked address in the internet mode, before any mail command",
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
        ["GetSubfoldersAsync"] = "LIST of the top-level folders of the personal namespace, reads folder names and attributes only",
        ["OpenTrashReadOnlyAsync"] = "Distill's own wrapper that opens the SPECIAL-USE trash folder with FolderAccess.ReadOnly (EXAMINE)",
        ["ResolveAsync"] = "Distill's own helper (ImapTrashLookup) that opens the trash read-only and calls SearchAsync",
    };

    private static readonly Dictionary<string, string> AllowedSyncMembers = new(StringComparer.Ordinal)
    {
        ["Dispose"] = "drops the connection without a command (ImapClient.Dispose)",
        ["GetFolder"] = "returns a folder object MailKit already knows (the SPECIAL-USE trash listed at sign-in, or the personal namespace root); sends no command",
    };

    private static readonly Type[] MailKitWorkTypes = [typeof(IMailFolder), typeof(IMailStore), typeof(IMailService)];

    private static readonly IReadOnlySet<string> MailKitMembers = ReadMailKitMembers();

    [Test]
    public void Every_folder_is_opened_read_only()
    {
        var opens = MailCodeFiles.Paths()
            .SelectMany(path => FolderOpen().Matches(File.ReadAllText(path)).Select(match => (Path: RepositoryPaths.Relative(path), match.Value)))
            .ToList();

        opens.ShouldNotBeEmpty();
        opens.Where(open => !open.Value.Contains(ReadOnlyAccess, StringComparison.Ordinal)).ShouldBeEmpty();
    }

    [Test]
    public void The_mail_code_calls_only_the_read_members_of_mailkit()
    {
        var called = MailCodeFiles.Paths()
            .SelectMany(path => AsyncMemberCall().Matches(File.ReadAllText(path)).Select(match => match.Groups["name"].Value))
            .Distinct()
            .ToList();

        called.ShouldContain("FetchAsync");
        called.Where(name => !AllowedAsyncMembers.ContainsKey(name)).ShouldBeEmpty(
            "A mail file calls a member that is not known to only read. Check that it changes nothing in the mailbox, "
            + "then add it with its reason to AllowedAsyncMembers in ImapReadOnlyGuardTests.");
    }

    [Test]
    public void The_mail_code_calls_no_synchronous_or_asynchronous_mailkit_member_outside_the_read_list()
    {
        var offenders = MailCodeFiles.Paths()
            .SelectMany(path => MailKitCallsOutsideReadList(File.ReadAllText(path), RepositoryPaths.Relative(path))
                .Select(name => $"{RepositoryPaths.Relative(path)}: {name}"))
            .ToList();

        offenders.ShouldBeEmpty(
            "A mail file calls a member that shares its name with a MailKit member. If the call is not on a MailKit type (a string, "
            + "list or builder method of the same name), allow it for that one file in MailCodeFiles.NonMailKitMembers. Only a MailKit "
            + "member verified to change nothing in the mailbox goes with its reason into AllowedSyncMembers or AllowedAsyncMembers, "
            + "because those lists allow the name in every mail file.");
    }

    [TestCase("Unsubscribe")]
    [TestCase("Append")]
    [TestCase("AppendAsync")]
    [TestCase("SetMetadata")]
    [TestCase("SetAccessRights")]
    [TestCase("AddAccessRights")]
    [TestCase("RemoveAccessRights")]
    [TestCase("SetQuota")]
    [TestCase("Close")]
    [TestCase("Expunge")]
    [TestCase("AddFlags")]
    public void The_member_scan_refuses_a_synchronous_write_member_of_mailkit(string member)
    {
        MailKitCallsOutsideReadList($"session.Folder.{member}(argument);", ProbePath).ShouldBe([member]);
    }

    [Test]
    public void The_member_scan_lets_calls_of_other_types_pass()
    {
        MailKitCallsOutsideReadList("var uids = answers.Select(answer => answer.Uid).Distinct().ToList(); text.Trim();", ProbePath)
            .ShouldBeEmpty();
    }

    [Test]
    public void The_message_mapper_may_append_to_its_string_builder_only_while_it_names_no_mailkit_type()
    {
        MailKitCallsOutsideReadList("builder.Append(text);", MailCodeFiles.MessageMapperFile).ShouldBeEmpty();
        MailKitCallsOutsideReadList("builder.Append(text);", ProbePath).ShouldBe([MailCodeFiles.AppendMember]);
        MailKitCallsOutsideReadList("IMailFolder folder; builder.Append(text);", MailCodeFiles.MessageMapperFile)
            .ShouldBe([MailCodeFiles.AppendMember]);
    }

    [Test]
    public void Mailkit_the_folder_session_and_the_folder_type_are_named_only_in_the_mail_folder()
    {
        var outside = RepositoryPaths.ApiSourceFiles()
            .Where(path => !MailCodeFiles.Normalised(RepositoryPaths.Relative(path)).StartsWith(MailCodeFiles.MailFolder, StringComparison.Ordinal))
            .Where(path => MailCodeFiles.NamesAMarker(File.ReadAllText(path)))
            .Select(RepositoryPaths.Relative)
            .ToList();

        outside.ShouldBeEmpty("MailKit and its folder may be used only in Infrastructure/Mail, where the IMAP guards look first.");
    }

    [TestCase("Infrastructure/Mail/ImapConnectionTester.cs", "var count = 1;", true)]
    [TestCase("Infrastructure\\Mail\\ImapConnectionTester.cs", "var count = 1;", true)]
    [TestCase("Infrastructure/Other/Probe.cs", "internal static void Drop(ImapFolderSession session) { }", true)]
    [TestCase("Infrastructure/Other/Probe.cs", "internal static void Drop(IMailFolder folder) { }", true)]
    [TestCase("Infrastructure/Other/Probe.cs", "using MailKit;", true)]
    [TestCase("Infrastructure/Other/Probe.cs", "var count = 1;", false)]
    public void A_file_is_mail_code_by_its_folder_or_by_the_types_it_names(string relativePath, string source, bool expected)
    {
        MailCodeFiles.IsMailCode(relativePath, source).ShouldBe(expected);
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

    private static IReadOnlyList<string> MailKitCallsOutsideReadList(string source, string relativePath)
    {
        var allowedHere = MailCodeFiles.AllowedNonMailKitMembers(relativePath, source);
        return MemberCall().Matches(source)
            .Select(match => match.Groups["name"].Value)
            .Where(name => MailKitMembers.Contains(name)
                && !AllowedAsyncMembers.ContainsKey(name)
                && !AllowedSyncMembers.ContainsKey(name)
                && !allowedHere.Contains(name, StringComparer.Ordinal))
            .Distinct()
            .ToList();
    }

    private static IReadOnlySet<string> ReadMailKitMembers()
    {
        var exported = typeof(IMailFolder).Assembly.GetExportedTypes();
        var declared = exported
            .Where(IsWorkType)
            .SelectMany(type => type.GetInterfaces().Concat([type]))
            .SelectMany(type => type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static))
            .Where(method => !method.IsSpecialName && method.GetBaseDefinition().DeclaringType != typeof(object));
        var extensions = exported
            .SelectMany(type => type.GetMethods(BindingFlags.Public | BindingFlags.Static))
            .Where(method => method.IsDefined(typeof(ExtensionAttribute), false)
                && IsWorkType(method.GetParameters()[0].ParameterType));

        return declared.Concat(extensions).Select(method => method.Name).ToHashSet(StringComparer.Ordinal);
    }

    private static bool IsWorkType(Type type) => MailKitWorkTypes.Any(work => work.IsAssignableFrom(type));

    [GeneratedRegex(@"\.Open(Async)?\([^)]*\)")]
    private static partial Regex FolderOpen();

    [GeneratedRegex(@"\.(?<name>[A-Z][A-Za-z]*Async)\(")]
    private static partial Regex AsyncMemberCall();

    [GeneratedRegex(@"\.(?<name>[A-Z][A-Za-z]*)\(")]
    private static partial Regex MemberCall();
}
