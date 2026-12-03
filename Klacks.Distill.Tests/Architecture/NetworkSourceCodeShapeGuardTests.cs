// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using Shouldly;

namespace Klacks.Distill.Tests.Architecture;

/// <summary>
/// For the network-source code only (every API file in <c>Infrastructure/Mastodon</c>, <c>Infrastructure/HackerNews</c>,
/// <c>Infrastructure/Discourse</c>, <c>Infrastructure/DiscourseAuthorisation</c>, <c>Infrastructure/Misskey</c> and
/// <c>Infrastructure/Network</c>, every API file whose name holds <c>Mastodon</c>, <c>HackerNews</c>, <c>Discourse</c> or
/// <c>Misskey</c>, and the scaffold files named below): exactly one top-level type per file, named like the
/// file (<c>Name{T}.cs</c> for a generic type), and no numeric literal (decimal, hex or binary, with or without a type suffix) other
/// than 0 and 1 outside a <c>const</c> declaration and an enum member (the code-policy rules "one type per file" and "no magic
/// numbers", which Klacks.Distill does not check elsewhere). String literals are removed before numbers are looked for. The same
/// two checks for the linked-device code are in <see cref="LinkedDeviceCodeShapeGuardTests"/>; the regexes are copied, not shared,
/// so that guard stays untouched.
/// </summary>
[TestFixture]
public partial class NetworkSourceCodeShapeGuardTests
{
    private const int MinimumFiles = 20;
    private const string SharedTransportFile = "BoundedJsonResponse.cs";

    private static readonly string[] Folders =
    [
        "Infrastructure/Mastodon/", "Infrastructure/HackerNews/", "Infrastructure/Discourse/", "Infrastructure/DiscourseAuthorisation/",
        "Infrastructure/Misskey/", "Infrastructure/Network/",
    ];

    private static readonly string[] Markers = ["Mastodon", "HackerNews", "Discourse", "Misskey"];

    private static readonly string[] MisskeyFiles =
    [
        "MisskeyApiClient.cs", "MisskeyApiConstants.cs", "MisskeyApiPaths.cs", "MisskeyAuthorisationService.cs", "MisskeyAuthorisationStore.cs",
        "MisskeyCandidate.cs", "MisskeyChatMapper.cs", "MisskeyChatPage.cs", "MisskeyChatReader.cs", "MisskeyCheckAnswer.cs",
        "MisskeyMessageParts.cs", "MisskeyNotificationMapper.cs", "MisskeyNotificationPage.cs", "MisskeyPass.cs", "MisskeyProbe.cs",
        "MisskeyServerInfo.cs", "MisskeyTokenProbe.cs", "PendingMisskeyAuthorisation.cs", "MisskeyWireWords.cs",
    ];

    private static readonly string[] ScaffoldFiles =
    [
        "NotificationMessageMapper.cs", "NotificationCursorRule.cs", "NetworkHostRule.cs", "NetworkNotificationKind.cs",
        "NotificationReadMode.cs", "AddressedNotification.cs", "NotificationFirstReadRule.cs", "NotificationReadModeRule.cs",
        "IChatSourceKindReader.cs", "AllowedRoute.cs", "NotificationReadContext.cs", "QueryRule.cs", "NetworkDefaults.cs",
        "RequestBodyRule.cs", "RequestBodyCheck.cs", "JsonValueRules.cs",
    ];

    [Test]
    public void Every_network_source_file_holds_one_top_level_type_named_like_the_file()
    {
        var offenders = Files()
            .Select(path => (Path: path, Types: TopLevelType().Matches(File.ReadAllText(path)).Select(match => match.Groups["name"].Value).ToList()))
            .Where(file => file.Types.Count != 1 || file.Types[0] != Path.GetFileNameWithoutExtension(file.Path).Split('{')[0])
            .Select(file => RepositoryPaths.Relative(file.Path))
            .ToList();

        offenders.ShouldBeEmpty();
    }

    [Test]
    public void No_network_source_file_holds_a_magic_number()
    {
        var offenders = new List<string>();
        foreach (var path in Files())
        {
            foreach (var (line, number) in File.ReadLines(path).Select((line, index) => (line, index + 1)))
            {
                if (HoldsMagicNumber(line))
                {
                    offenders.Add($"{RepositoryPaths.Relative(path)}:{number}");
                }
            }
        }

        offenders.ShouldBeEmpty();
    }

    [TestCase("        var mask = 0x100;", true)]
    [TestCase("        var flags = 0b101;", true)]
    [TestCase("        var limit = 42L;", true)]
    [TestCase("        var share = 2.5m;", true)]
    [TestCase("        var seconds = 30;", true)]
    [TestCase("        var none = 0;", false)]
    [TestCase("        var one = 1L;", false)]
    [TestCase("        var empty = 0x0;", false)]
    [TestCase("    private const int Mask = 0x100;", false)]
    [TestCase("        var text = \"0x100 and 42\";", false)]
    [TestCase("        var name = Item2;", false)]
    public void The_number_check_sees_decimal_hex_binary_and_suffixed_literals(string line, bool magic)
    {
        HoldsMagicNumber(line).ShouldBe(magic);
    }

    [TestCase("public sealed class A;\npublic sealed class B;", 2)]
    [TestCase("public sealed record MastodonCallResult<T>(int A);", 1)]
    [TestCase("internal static class A\n{\n    private sealed class Nested;\n}", 1)]
    public void The_type_check_counts_top_level_types(string source, int expected)
    {
        TopLevelType().Matches(source).Count.ShouldBe(expected);
    }

    [Test]
    public void The_guard_sees_the_network_source_files()
    {
        Files().Count().ShouldBeGreaterThan(MinimumFiles);
    }

    [Test]
    public void The_guard_sees_the_generalised_scaffold_files()
    {
        var names = Files().Select(path => Path.GetFileName(path)).ToList();

        ScaffoldFiles.Append(SharedTransportFile).Where(name => !names.Contains(name)).ShouldBeEmpty();
    }

    [Test]
    public void The_guard_sees_every_misskey_file()
    {
        var names = Files().Select(path => Path.GetFileName(path)).ToList();

        MisskeyFiles.Where(name => !names.Contains(name)).ShouldBeEmpty();
    }

    [TestCase("Infrastructure/Misskey/MisskeyFutureThing.cs", true)]
    [TestCase("Application/Constants/MisskeyOther.cs", true)]
    [TestCase("Infrastructure/Network/RequestBodyCheck.cs", true)]
    [TestCase("Infrastructure/Slack/SlackThing.cs", false)]
    public void The_file_selection_takes_a_misskey_folder_file_or_name(string relative, bool taken)
    {
        IsNetworkSourceFile(relative).ShouldBe(taken);
    }

    private static bool HoldsMagicNumber(string line)
    {
        var code = StringLiteral().Replace(line, string.Empty).Trim();
        if (code.StartsWith("//", StringComparison.Ordinal) || code.StartsWith('[') || code.Contains(" const ", StringComparison.Ordinal)
            || code.StartsWith("const ", StringComparison.Ordinal) || EnumMember().IsMatch(code))
        {
            return false;
        }

        return NumericLiteral().Matches(code).Any(match => !IsZeroOrOne(match.Value));
    }

    private static bool IsZeroOrOne(string literal)
    {
        var digits = literal.Replace("_", string.Empty, StringComparison.Ordinal);
        if (digits.Length > 2 && digits[0] == '0' && digits[1] is 'x' or 'X' or 'b' or 'B')
        {
            return digits[2..].TrimEnd('u', 'U', 'l', 'L').TrimStart('0') is "" or "1";
        }

        return digits.TrimEnd('u', 'U', 'l', 'L', 'f', 'F', 'd', 'D', 'm', 'M') is "0" or "1";
    }

    private static IEnumerable<string> Files() =>
        RepositoryPaths.ApiSourceFiles().Where(path => IsNetworkSourceFile(RepositoryPaths.Relative(path)));

    private static bool IsNetworkSourceFile(string relativePath)
    {
        var relative = relativePath.Replace('\\', '/');
        var name = Path.GetFileName(relative);
        return Folders.Any(folder => relative.StartsWith(folder, StringComparison.Ordinal))
            || Markers.Any(marker => name.Contains(marker, StringComparison.Ordinal))
            || ScaffoldFiles.Contains(name);
    }

    [GeneratedRegex(@"^(?:public |internal |file )?(?:sealed |static |abstract |partial |readonly )*(?:class|interface|record|struct|enum)\s+(?<name>\w+)", RegexOptions.Multiline)]
    private static partial Regex TopLevelType();

    [GeneratedRegex("\"(?:[^\"\\\\]|\\\\.)*\"|'(?:[^'\\\\]|\\\\.)'")]
    private static partial Regex StringLiteral();

    [GeneratedRegex(@"(?<![\w.])(?:0[xX][0-9A-Fa-f_]+|0[bB][01_]+|\d[\d_]*(?:\.\d+)?(?:[eE][+-]?\d+)?)(?:[uU][lL]?|[lL][uU]?|[fFdDmM])?(?![\w.])")]
    private static partial Regex NumericLiteral();

    [GeneratedRegex(@"^\w+ = -?\d+,?$")]
    private static partial Regex EnumMember();
}
