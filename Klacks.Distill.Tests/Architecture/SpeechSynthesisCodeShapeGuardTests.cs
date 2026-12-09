// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using Shouldly;

namespace Klacks.Distill.Tests.Architecture;

/// <summary>
/// The code-policy rules for the files that spoken replies added (the explicit list of <see cref="SpeechSynthesisCodeFiles"/>): one
/// top-level type per file named like the file, no numeric literal other than 0 and 1 outside a constant, no log call that carries
/// content or an exception (the rules of <see cref="AssistantLogStatementRules"/>), and no log template that names the spoken text,
/// the audio, the body, the address or the key as a placeholder. The rules are the ones of <see cref="AssistantCodeShapeRules"/>; the
/// placeholder rule is proven by bad samples here.
/// </summary>
[TestFixture]
public partial class SpeechSynthesisCodeShapeGuardTests
{
    private const int ExpectedFileCount = 28;
    private const int MinimumClientLogCalls = 3;

    [Test]
    public void The_guard_sees_every_listed_file()
    {
        var paths = SpeechSynthesisCodeFiles.Paths();

        paths.Count.ShouldBe(ExpectedFileCount);
        paths.Where(path => !File.Exists(path)).Select(RepositoryPaths.Relative).ShouldBeEmpty();
    }

    [Test]
    public void Every_file_holds_one_top_level_type_named_like_the_file()
    {
        var offenders = SpeechSynthesisCodeFiles.Paths()
            .Select(path => (Path: path, Types: AssistantCodeShapeRules.TopLevelTypeNames(File.ReadAllText(path))))
            .Where(file => file.Types.Count != 1 || file.Types[0] != Path.GetFileNameWithoutExtension(file.Path))
            .Select(file => RepositoryPaths.Relative(file.Path))
            .ToList();

        offenders.ShouldBeEmpty();
    }

    [Test]
    public void No_file_holds_a_magic_number()
    {
        var offenders = SpeechSynthesisCodeFiles.Paths()
            .SelectMany(path => AssistantCodeShapeRules.MagicNumberLines(File.ReadAllText(path)).Select(line => $"{RepositoryPaths.Relative(path)}:{line}"))
            .ToList();

        offenders.ShouldBeEmpty();
    }

    [Test]
    public void No_log_call_carries_content_an_exception_or_a_placeholder_for_the_text()
    {
        var offenders = SpeechSynthesisCodeFiles.Paths()
            .SelectMany(path =>
            {
                var source = File.ReadAllText(path);
                return AssistantLogStatementRules.Violations(source).Concat(PlaceholderViolations(source)).Select(violation => $"{RepositoryPaths.Relative(path)}: {violation}");
            })
            .ToList();

        offenders.ShouldBeEmpty();
    }

    [Test]
    public void The_log_rules_see_the_log_calls_of_the_voice_client()
    {
        var source = File.ReadAllText(Path.Combine(RepositoryPaths.ApiRoot(), "Infrastructure", "Speech", "LocalTtsClient.cs"));

        AssistantLogStatementRules.LogCallCount(source).ShouldBeGreaterThanOrEqualTo(MinimumClientLogCalls);
    }

    [TestCase("logger.LogError(exception, \"It failed\");", true)]
    [TestCase("logger.LogInformation(\"Spoke {Text}\", prepared);", true)]
    [TestCase("logger.LogInformation(\"Spoke {text}\", n);", true)]
    [TestCase("logger.LogInformation(\"Sent to {Url}\", n);", true)]
    [TestCase("logger.LogInformation(\"Answer {Body}\", n);", true)]
    [TestCase("logger.LogInformation(\"Input {Input}\", n);", true)]
    [TestCase("logger.LogInformation(\"Audio {Audio}\", n);", true)]
    [TestCase("logger.LogInformation(\"Key {ApiKey}\", n);", true)]
    [TestCase("logger.LogInformation($\"Spoke {prepared}\");", true)]
    [TestCase("logger.LogInformation(\"The local voice refused a sentence ({Kind})\", kind);", false)]
    [TestCase("logger.LogInformation(\"The local voice did not answer ({ExceptionType})\", exception.GetType().Name);", false)]
    public void The_log_rules_catch_each_leak_and_leave_a_kind_or_a_type_name_alone(string source, bool offends)
    {
        (AssistantLogStatementRules.Violations(source).Concat(PlaceholderViolations(source)).Any()).ShouldBe(offends);
    }

    private static IEnumerable<string> PlaceholderViolations(string source) =>
        TextPlaceholder().Matches(source).Select(match => $"log placeholder {match.Value} names content");

    [GeneratedRegex(@"\{(?:text|input|body|url|address|audio|apikey|key|wav)\}", RegexOptions.IgnoreCase)]
    private static partial Regex TextPlaceholder();
}
