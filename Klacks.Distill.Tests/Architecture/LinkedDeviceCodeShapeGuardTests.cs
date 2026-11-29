// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using Shouldly;

namespace Klacks.Distill.Tests.Architecture;

/// <summary>
/// For the linked-device code only (every API file in <c>Infrastructure/LinkedDevices</c> and every API file whose name starts with
/// <c>LinkedDevice</c> or <c>Helper</c>): exactly one top-level type per file, named like the file, and no numeric literal other than
/// 0 and 1 outside a <c>const</c> declaration and an enum member (the code-policy rules "one type per file" and "no magic numbers",
/// which Klacks.Distill does not check elsewhere). String literals are removed before numbers are looked for.
/// </summary>
[TestFixture]
public partial class LinkedDeviceCodeShapeGuardTests
{
    private const string LinkedDevicesFolder = "LinkedDevices";

    [Test]
    public void Every_linked_device_file_holds_one_top_level_type_named_like_the_file()
    {
        var offenders = Files()
            .Select(path => (Path: path, Types: TopLevelType().Matches(File.ReadAllText(path)).Select(match => match.Groups["name"].Value).ToList()))
            .Where(file => file.Types.Count != 1 || file.Types[0] != Path.GetFileNameWithoutExtension(file.Path).Split('{')[0])
            .Select(file => RepositoryPaths.Relative(file.Path))
            .ToList();

        offenders.ShouldBeEmpty();
    }

    [Test]
    public void No_linked_device_file_holds_a_magic_number()
    {
        var offenders = new List<string>();
        foreach (var path in Files())
        {
            foreach (var (line, number) in File.ReadLines(path).Select((line, index) => (line, index + 1)))
            {
                var code = StringLiteral().Replace(line, string.Empty).Trim();
                if (code.StartsWith("//", StringComparison.Ordinal) || code.StartsWith('[') || code.Contains(" const ", StringComparison.Ordinal)
                    || code.StartsWith("const ", StringComparison.Ordinal) || EnumMember().IsMatch(code))
                {
                    continue;
                }

                if (NumericLiteral().Matches(code).Any(match => match.Value is not ("0" or "1")))
                {
                    offenders.Add($"{RepositoryPaths.Relative(path)}:{number}");
                }
            }
        }

        offenders.ShouldBeEmpty();
    }

    [Test]
    public void The_guard_sees_the_linked_device_files()
    {
        Files().Count().ShouldBeGreaterThan(30);
    }

    private static IEnumerable<string> Files() =>
        RepositoryPaths.ApiSourceFiles().Where(path =>
            path.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Contains(LinkedDevicesFolder)
            || Path.GetFileName(path).StartsWith("LinkedDevice", StringComparison.Ordinal)
            || Path.GetFileName(path).StartsWith("Helper", StringComparison.Ordinal));

    [GeneratedRegex(@"^(?:public |internal |file )?(?:sealed |static |abstract |partial |readonly )*(?:class|interface|record|struct|enum)\s+(?<name>\w+)", RegexOptions.Multiline)]
    private static partial Regex TopLevelType();

    [GeneratedRegex("\"(?:[^\"\\\\]|\\\\.)*\"|'(?:[^'\\\\]|\\\\.)'")]
    private static partial Regex StringLiteral();

    [GeneratedRegex(@"(?<![\w.])\d+(?:\.\d+)?(?![\w.])")]
    private static partial Regex NumericLiteral();

    [GeneratedRegex(@"^\w+ = -?\d+,?$")]
    private static partial Regex EnumMember();
}
