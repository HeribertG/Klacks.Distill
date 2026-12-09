// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using System.Text.RegularExpressions;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.SetupPlaybooks;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Tests.Architecture;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The safety net of the setup playbooks: the error universe is counted from the enums of the server (connection test, Microsoft
/// sign-in, linking a device) and the account status constants, minus an exact list of values that are no errors, and every error
/// has an explanation in the general part. Every explanation key exists as a text in all four language files of the browser and
/// carries a prefix the guide translates (read from the list in the UI constants, not from the file as a whole) and needs no value
/// filled in, because the bubble translates it without one; a stumble of a playbook explains only an error the server knows.
/// </summary>
[TestFixture]
public partial class SetupExplanationGuardTests
{
    private const string Placeholder = "{{";
    private const string PrefixListGroup = "list";
    private const string QuotedGroup = "text";

    private static readonly string[] Languages = ["de", "en", "fr", "it"];
    private static readonly SetupPlaybookCatalogue Catalogue = new();

    private static IEnumerable<string> Errors() => SetupErrorUniverse.Errors;

    private static IEnumerable<string> AllKeys() =>
        SetupExplanationKeys.General.Values.Concat(SetupExplanationKeys.ByKind.Values).Distinct(StringComparer.Ordinal);

    [Test]
    public void The_universe_counts_the_error_kinds_from_the_enums_of_the_server()
    {
        var expected = Enum.GetValues<SourceConnectionTestKind>().Length
            + Enum.GetValues<StartMicrosoftSignInResult>().Length
            + Enum.GetValues<CompleteMicrosoftSignInResult>().Length
            + Enum.GetValues<StartLinkResult>().Length
            + Enum.GetValues<LinkFailureReason>().Length
            + typeof(SourceAccountErrors).GetFields().Count(field => field.IsLiteral && field.FieldType == typeof(string));

        SetupErrorUniverse.All.Count.ShouldBe(expected);
        SetupErrorUniverse.All.Distinct(StringComparer.Ordinal).Count().ShouldBe(expected);
        SetupErrorUniverse.Errors.Count.ShouldBe(expected - SetupErrorUniverse.NotErrors.Count);
    }

    [Test]
    public void The_values_that_are_no_errors_are_exactly_these()
    {
        SetupErrorUniverse.NotErrors.ShouldBe(
        [
            "SourceConnectionTestKind.Connected",
            "StartMicrosoftSignInResult.Started",
            "CompleteMicrosoftSignInResult.Completed",
            "CompleteMicrosoftSignInResult.Pending",
            "StartLinkResult.Started",
        ], ignoreOrder: true);
        SetupErrorUniverse.NotErrors.ShouldBeSubsetOf(SetupErrorUniverse.All);
    }

    [TestCaseSource(nameof(Errors))]
    public void Every_error_kind_has_an_explanation(string error)
    {
        SetupExplanationKeys.General.ContainsKey(error).ShouldBeTrue($"'{error}' has no explanation in the general part.");
    }

    [Test]
    public void No_explanation_is_kept_for_an_error_that_does_not_exist()
    {
        SetupExplanationKeys.General.Keys.ShouldBeSubsetOf(SetupErrorUniverse.Errors);
        SetupExplanationKeys.ByKind.Keys.Select(key => key.Error).ShouldBeSubsetOf(SetupErrorUniverse.Errors);
    }

    [Test]
    public void Every_stumble_of_a_playbook_explains_an_error_kind_of_the_server()
    {
        foreach (var playbook in Catalogue.All)
        {
            playbook.Stumbles.Select(stumble => stumble.Error).ShouldBeSubsetOf(SetupErrorUniverse.Errors, playbook.Key);
        }
    }

    [TestCaseSource(nameof(Languages))]
    public void Every_explanation_exists_as_a_text_in_the_language(string language)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(RepositoryPaths.UiI18nFile(language)));

        foreach (var key in AllKeys())
        {
            document.RootElement.TryGetProperty(key, out var text).ShouldBeTrue($"'{key}' is missing in {language}.json");
            text.GetString().ShouldNotBeNullOrWhiteSpace(key);
            text.GetString()!.ShouldNotContain(Placeholder, Case.Sensitive, $"'{key}' in {language}.json needs a value the bubble does not give");
        }
    }

    [Test]
    public void Every_explanation_key_has_a_prefix_the_ui_translates()
    {
        foreach (var key in AllKeys())
        {
            SetupExplanationKeys.UiPrefixes.Any(prefix => key.StartsWith(prefix, StringComparison.Ordinal)).ShouldBeTrue(key);
        }

        var uiConstants = File.ReadAllText(RepositoryPaths.UiAppFile("domain", "constants", "channel-setup.constants.ts"));
        var declared = UiPrefixList().Match(uiConstants);
        declared.Success.ShouldBeTrue("CHANNEL_SETUP_KEY_PREFIXES was not found in the UI constants");
        var uiPrefixes = QuotedText().Matches(declared.Groups[PrefixListGroup].Value).Select(match => match.Groups[QuotedGroup].Value).ToList();
        foreach (var prefix in SetupExplanationKeys.UiPrefixes)
        {
            uiPrefixes.ShouldContain(prefix);
        }
    }

    [Test]
    public void A_stumble_wins_over_the_general_part_and_a_kind_wins_over_the_general_key()
    {
        SetupExplanations.Explains(Catalogue.Get("mail-gmail"), "SourceConnectionTestKind.AuthenticationFailed").ShouldBeTrue();
        SetupExplanations.StumbleOf(Catalogue.Get("mail-gmail"), "SourceConnectionTestKind.AuthenticationFailed").ShouldNotBeNull();
        SetupExplanations.StumbleOf(Catalogue.Get("mail-gmail"), "SourceConnectionTestKind.TlsFailed").ShouldBeNull();
        SetupExplanationKeys.Find(SourceKind.Slack, "SourceConnectionTestKind.Failed").ShouldBe("connection-test.kind.slack-failed");
        SetupExplanationKeys.Find(SourceKind.Imap, "SourceConnectionTestKind.Failed").ShouldBe("connection-test.kind.failed");
        SetupExplanationKeys.Find(SourceKind.Imap, "Something.New").ShouldBeNull();
        SetupExplanations.Explains(Catalogue.Get("mail-gmail"), "Something.New").ShouldBeFalse();
    }

    [GeneratedRegex(@"CHANNEL_SETUP_KEY_PREFIXES[^=]*=\s*\[(?<list>[^\]]*)\]")]
    private static partial Regex UiPrefixList();

    [GeneratedRegex("'(?<text>[^']+)'")]
    private static partial Regex QuotedText();
}
