// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using Shouldly;

namespace Klacks.Distill.Tests.Architecture;

/// <summary>
/// <c>unlink</c> is the only network write besides <c>link</c> (design D12). It may be sent only from the owner's delete and from the
/// link-failure cases of the link flow. The guard scans every API source file and names, for each use of <c>UnlinkAsync</c> outside a
/// comment (a call or a method group), the file and the method it stands in; the set of callers must be exactly the allowed one (a new
/// caller fails, and so does a vanished one, so the list cannot rot). The same holds one step further out: the delete flow
/// (<c>UnlinkAndRemoveAsync</c>), the ending of a pending link for a removal (<c>EndLinksOfAccountAsync</c>), the contract word itself
/// (<c>HelperContract.Unlink</c>), and the raw word <c>"unlink"</c>, which stands only in the contract.
/// </summary>
[TestFixture]
public partial class LinkedDeviceUnlinkCallerGuardTests
{
    private const string UnlinkLiteral = "\"unlink\"";
    private const string CommentStart = "//";

    private static readonly string[] AllowedUnlinkCallers =
    [
        "HelperLinkSession.cs:UnlinkAsync",
        "HelperSession.cs:UnlinkAsync",
        "HelperSupervisor.cs:RefuseAdoptionAsync",
        "HelperSupervisor.cs:UnlinkAsync",
        "HelperSupervisor.cs:UnlinkWithOwnHelperAsync",
        "LinkedDeviceAccountSession.cs:UnlinkAndRemoveAsync",
        "LinkedDeviceLinking.cs:CompleteAsync",
        "LinkedDeviceLinking.cs:EndLinksOfAccountAsync",
        "LinkedDeviceLinking.cs:FailAsync",
    ];

    [Test]
    public void Unlink_is_sent_only_from_the_delete_and_the_link_failures()
    {
        CallersOf("UnlinkAsync").ShouldBe(AllowedUnlinkCallers, ignoreOrder: true);
    }

    [Test]
    public void The_delete_flow_is_started_only_by_the_delete_handler()
    {
        CallersOf("UnlinkAndRemoveAsync").ShouldBe(["DeleteSourceAccountCommandHandler.cs:Handle"]);
        CallersOf("EndLinksOfAccountAsync").ShouldBe(["LinkedDeviceAccountSession.cs:UnlinkAndRemoveAsync"]);
    }

    [Test]
    public void The_unlink_word_of_the_contract_is_written_by_the_command_writer_only()
    {
        RepositoryPaths.ApiSourceFiles()
            .Where(path => File.ReadAllText(path).Contains("HelperContract.Unlink)", StringComparison.Ordinal)
                || File.ReadAllText(path).Contains("HelperContract.Unlink,", StringComparison.Ordinal))
            .Select(Path.GetFileName)
            .ShouldBe(["HelperCommandWriter.cs"]);
    }

    [Test]
    public void The_raw_unlink_word_stands_only_in_the_contract()
    {
        RepositoryPaths.ApiSourceFiles()
            .Where(path => File.ReadAllText(path).Contains(UnlinkLiteral, StringComparison.Ordinal))
            .Select(Path.GetFileName)
            .ShouldBe(["HelperContract.cs"]);
    }

    [TestCase("        await session.UnlinkAsync(CancellationToken.None);", "UnlinkAsync", true)]
    [TestCase("        _ = Detach(session.UnlinkAsync);", "UnlinkAsync", true)]
    [TestCase("        Func<CancellationToken, Task<bool?>> unlink = session.UnlinkAsync;", "UnlinkAsync", true)]
    [TestCase("/// first (<see cref=\"UnlinkAsync\"/>): a link whose helper", "UnlinkAsync", false)]
    [TestCase("        // UnlinkAsync is sent here", "UnlinkAsync", false)]
    [TestCase("        await links.UnlinkAndRemoveAsync(id, token);", "UnlinkAsync", false)]
    [TestCase("        await links.UnlinkAndRemoveAsync(id, token);", "UnlinkAndRemoveAsync", true)]
    public void The_scan_finds_calls_and_method_groups_but_not_comments(string line, string name, bool found)
    {
        IsUseOf(line, name).ShouldBe(found);
    }

    [TestCase("    public async Task<RemoteLogoutResult> UnlinkAsync(Guid accountId, CancellationToken cancellationToken)", "UnlinkAsync")]
    [TestCase("    private async Task RefuseAdoptionAsync(HelperSlot? slot, HelperLinkSession link)", "RefuseAdoptionAsync")]
    [TestCase("    public Task<bool?> UnlinkAsync(CancellationToken cancellationToken) => Session.UnlinkAsync(cancellationToken);", "UnlinkAsync")]
    [TestCase("    Task<RemoteLogoutResult> UnlinkAsync(Guid accountId, CancellationToken cancellationToken);", "UnlinkAsync")]
    [TestCase("        var x = await session.UnlinkAsync(CancellationToken.None);", null)]
    public void The_scan_reads_method_declarations(string line, string? method)
    {
        (MethodDeclaration().Match(line) is { Success: true } match ? match.Groups["name"].Value : null).ShouldBe(method);
    }

    private static bool IsUseOf(string line, string name) =>
        !line.TrimStart().StartsWith(CommentStart, StringComparison.Ordinal) && new Regex(@"(?<!\w)" + name + @"(?!\w)").IsMatch(line);

    private static List<string> CallersOf(string name)
    {
        var callers = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var path in RepositoryPaths.ApiSourceFiles())
        {
            string? method = null;
            foreach (var line in File.ReadLines(path))
            {
                var declaration = MethodDeclaration().Match(line);
                if (declaration.Success)
                {
                    method = declaration.Groups["name"].Value;
                }

                var code = declaration.Success ? line[(declaration.Index + declaration.Length)..] : line;
                if (IsUseOf(code, name))
                {
                    callers.Add($"{Path.GetFileName(path)}:{method}");
                }
            }
        }

        return [.. callers];
    }

    [GeneratedRegex(@"^ {4}(?:(?:public|private|internal|protected|static|async|override|sealed|virtual|abstract) )*[\w<>\[\]?,.]+\s(?<name>\w+)\([^)]*\)?")]
    private static partial Regex MethodDeclaration();
}
