// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using Shouldly;

namespace Klacks.Distill.Tests.Architecture;

/// <summary>
/// For the linked-device code only (every API file in <c>Infrastructure/LinkedDevices</c>, every API file whose name starts with
/// <c>LinkedDevice</c> or <c>Helper</c>, and every file of the FakeHelper project): exactly one top-level type per file, named like
/// the file (a <c>Program.cs</c> of top-level statements holds none), and no numeric literal (decimal, hex or binary, with or without
/// a type suffix) other than 0 and 1 outside a <c>const</c> declaration and an enum member (the code-policy rules "one type per file"
/// and "no magic numbers", which Klacks.Distill does not check elsewhere). String literals are removed before numbers are looked for.
/// </summary>
[TestFixture]
public partial class LinkedDeviceCodeShapeGuardTests
{
    private const string LinkedDevicesFolder = "LinkedDevices";
    private const string FakeHelperProjectFolder = "Klacks.Distill.FakeHelper";
    private const string TopLevelProgramFile = "Program.cs";

    [Test]
    public void Every_linked_device_file_holds_one_top_level_type_named_like_the_file()
    {
        var offenders = Files()
            .Select(path => (Path: path, Types: TopLevelType().Matches(File.ReadAllText(path)).Select(match => match.Groups["name"].Value).ToList()))
            .Where(file => !(file.Types.Count == 0 && Path.GetFileName(file.Path) == TopLevelProgramFile)
                && (file.Types.Count != 1 || file.Types[0] != Path.GetFileNameWithoutExtension(file.Path).Split('{')[0]))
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

    [Test]
    public void The_guard_sees_the_linked_device_files()
    {
        Files().Count().ShouldBeGreaterThan(30);
    }

    [Test]
    public void The_guard_sees_the_fake_helper_project()
    {
        Files().Count(path => path.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Contains(FakeHelperProjectFolder))
            .ShouldBeGreaterThan(1);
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
        RepositoryPaths.ApiSourceFiles().Where(path =>
            path.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Contains(LinkedDevicesFolder)
            || Path.GetFileName(path).StartsWith("LinkedDevice", StringComparison.Ordinal)
            || Path.GetFileName(path).StartsWith("Helper", StringComparison.Ordinal))
        .Concat(RepositoryPaths.FakeHelperSourceFiles());

    [GeneratedRegex(@"^(?:public |internal |file )?(?:sealed |static |abstract |partial |readonly )*(?:class|interface|record|struct|enum)\s+(?<name>\w+)", RegexOptions.Multiline)]
    private static partial Regex TopLevelType();

    [GeneratedRegex("\"(?:[^\"\\\\]|\\\\.)*\"|'(?:[^'\\\\]|\\\\.)'")]
    private static partial Regex StringLiteral();

    [GeneratedRegex(@"(?<![\w.])(?:0[xX][0-9A-Fa-f_]+|0[bB][01_]+|\d[\d_]*(?:\.\d+)?(?:[eE][+-]?\d+)?)(?:[uU][lL]?|[lL][uU]?|[fFdDmM])?(?![\w.])")]
    private static partial Regex NumericLiteral();

    [GeneratedRegex(@"^\w+ = -?\d+,?$")]
    private static partial Regex EnumMember();
}
