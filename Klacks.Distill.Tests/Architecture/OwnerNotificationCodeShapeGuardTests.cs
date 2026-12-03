// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Shouldly;

namespace Klacks.Distill.Tests.Architecture;

/// <summary>
/// The code-policy rules "one top-level type per file, named like the file" and "no magic numbers" for the owner notification slice:
/// every API file in <c>Application/OwnerNotifications</c> and <c>Infrastructure/OwnerNotifications</c> and every other API file whose
/// name starts with <c>OwnerNotification</c> (background service, repositories, constants, domain rule, resources). The rules are the
/// ones of <see cref="AssistantCodeShapeRules"/> (strings, characters and comments removed first; constants and enum files exempt;
/// a generic file <c>Name{T}.cs</c> holds the type <c>Name</c>); each is proven by a bad sample.
/// </summary>
[TestFixture]
public class OwnerNotificationCodeShapeGuardTests
{
    private const string SliceFolder = "OwnerNotifications";
    private const string SliceFilePrefix = "OwnerNotification";
    private const int MinimumFiles = 30;

    [Test]
    public void Every_slice_file_holds_one_top_level_type_named_like_the_file()
    {
        var offenders = Files()
            .Where(path => !HoldsOneTypeNamedLikeTheFile(Path.GetFileName(path), File.ReadAllText(path)))
            .Select(RepositoryPaths.Relative)
            .ToList();

        offenders.ShouldBeEmpty();
    }

    [Test]
    public void No_slice_file_holds_a_magic_number()
    {
        var offenders = Files()
            .SelectMany(path => AssistantCodeShapeRules.MagicNumberLines(File.ReadAllText(path)).Select(line => $"{RepositoryPaths.Relative(path)}:{line}"))
            .ToList();

        offenders.ShouldBeEmpty();
    }

    [Test]
    public void The_guard_sees_the_slice_files()
    {
        var names = Files().Select(Path.GetFileName).ToList();

        names.Count.ShouldBeGreaterThanOrEqualTo(MinimumFiles);
        names.ShouldContain("TelegramBotApiContract.cs");
        names.ShouldContain("TelegramBotNotificationChannel.cs");
        names.ShouldContain("TelegramBotAnswer{T}.cs");
        names.ShouldContain("OwnerNotificationDispatcher.cs");
        names.ShouldContain("OwnerNotificationService.cs");
        names.ShouldContain("OwnerNotificationSettingsRepository.cs");
        names.ShouldContain("OwnerNotificationRules.cs");
    }

    [TestCase("TelegramBotUser.cs", "internal sealed record TelegramBotUser(long Id);", true)]
    [TestCase("TelegramBotAnswer{T}.cs", "internal sealed record TelegramBotAnswer<T>(bool Ok, T? Result);", true)]
    [TestCase("TelegramBotUser.cs", "internal sealed record TelegramBotUser(long Id);\ninternal sealed record TelegramBotChat(long Id);", false)]
    [TestCase("TelegramBotUser.cs", "internal sealed record TelegramBotChat(long Id);", false)]
    public void The_type_rule_refuses_a_second_type_and_a_wrong_name(string fileName, string source, bool fine)
    {
        HoldsOneTypeNamedLikeTheFile(fileName, source).ShouldBe(fine);
    }

    [TestCase("class C { void M() { var delay = TimeSpan.FromMinutes(10); } }", true)]
    [TestCase("class C { void M() { var url = \"https://x\" + \":\" + 443; } }", true)]
    [TestCase("class C { public const int RetryMinutes = 10; }", false)]
    [TestCase("class C { void M() { var text = \"retry in 10 minutes\"; } }", false)]
    public void The_number_rule_refuses_a_literal_outside_a_constant(string source, bool offends)
    {
        AssistantCodeShapeRules.MagicNumberLines(source).Any().ShouldBe(offends);
    }

    private static bool HoldsOneTypeNamedLikeTheFile(string fileName, string source)
    {
        var types = AssistantCodeShapeRules.TopLevelTypeNames(source);
        return types.Count == 1 && types[0] == Path.GetFileNameWithoutExtension(fileName).Split('{')[0];
    }

    private static IEnumerable<string> Files() =>
        RepositoryPaths.ApiSourceFiles().Where(path =>
            path.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Contains(SliceFolder)
            || Path.GetFileName(path).StartsWith(SliceFilePrefix, StringComparison.Ordinal));
}
