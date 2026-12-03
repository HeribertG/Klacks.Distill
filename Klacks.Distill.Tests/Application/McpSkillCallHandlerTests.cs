// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using System.Text.Json.Nodes;
using Klacks.Distill.Api.Application.Assistant.Resources;
using Klacks.Distill.Api.Application.Assistant.Skills;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Mcp;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Services.Assistant.Pseudonymization;
using Klacks.Distill.Tests.Api;
using Klacks.Distill.Tests.Infrastructure;
using Microsoft.Extensions.Logging;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// One tool call of a connected tool, without the protocol: a name the token cannot call (a name outside the catalogue, a hidden skill,
/// a skill that only proposes, a read skill that declares itself so) answers UnknownTool and never repeats the name; arguments are
/// restored through the token's own map and a placeholder of another token is refused before the skill runs; the failure codes of the
/// check chain arrive as codes only; a masked result carries placeholders, a result with a name left in a key is withheld, a long
/// result is cut; a call that runs too long answers TimedOut and a call the caller abandons is not a timeout; a second call of one
/// token waits and then answers Busy while another token is not blocked; parallel calls of one token never run together and keep one
/// placeholder per person; when the numbers of the map run out the map is renewed and the call answers the list-again text; an
/// unmasked token sees real values; a result with external content is framed as untrusted (masked or not) and the fixed notice never
/// trips the output net; an account list leaves out the notify-only accounts; no model resolver is among its dependencies; nothing private reaches the log.
/// </summary>
[TestFixture]
public class McpSkillCallHandlerTests
{
    private const string Person = "Anna Meier";
    private const string Words = "words";
    private const string ListName = "list_people";
    private const string SearchName = "search_people";
    private const string Secret = "exception-secret-4711";
    private const int ManyEmails = 600;
    private const int FarTooManyEmails = 10_500;
    private const int SeededMails = 9498;
    private const int LongTextChars = 20_000;
    private const int ParallelCalls = 12;
    private static readonly TimeSpan Short = TimeSpan.FromMilliseconds(200);
    private static readonly TimeSpan Long = TimeSpan.FromSeconds(30);

    private static readonly SkillParameter WordsParameter = new(Words, "What to search for.", SkillParameterType.String, true);

    private LogCapture _logs = null!;
    private McpPseudonymMapStore _maps = null!;
    private FixedPseudonymDictionarySource _dictionary = null!;

    [SetUp]
    public void SetUp()
    {
        _logs = new LogCapture();
        _maps = new McpPseudonymMapStore(new AdjustableTimeProvider(new DateTimeOffset(2026, 12, 3, 9, 0, 0, TimeSpan.Zero)));
        _dictionary = new FixedPseudonymDictionarySource(PseudonymDictionary.Build([Person], [], []));
    }

    [Test]
    public async Task A_name_outside_the_catalogue_a_hidden_skill_and_a_proposing_skill_all_answer_unknown_tool_without_the_name()
    {
        var hidden = new ConfigurableAssistantSkill("hidden_skill", McpExposure.Hidden, (_, _) => Task.FromResult(SkillResult.Ok(new { })));
        var proposes = new ConfigurableAssistantSkill("proposing_skill", McpExposure.Propose, (_, _) => Task.FromResult(SkillResult.Ok(new { })));
        var action = new ConfigurableActionSkill("action_skill");
        var handler = HandlerFor([hidden, proposes, action]);

        foreach (var name in new[] { "hidden_skill", "proposing_skill", "action_skill", "no_such_skill", null })
        {
            var result = await handler.CallAsync(Context(), name, null, CancellationToken.None);

            result.IsError.ShouldBeTrue();
            result.Outcome.ShouldBe(McpCallOutcome.UnknownTool);
            result.Tool.ShouldBe("unknown");
            result.Text.ShouldContain(McpErrorCodes.UnknownTool);
            if (name is not null)
            {
                result.Text.ShouldNotContain(name);
            }
        }

        hidden.Started.ShouldBe(0);
        proposes.Started.ShouldBe(0);
    }

    [Test]
    public async Task A_read_skill_is_found_by_any_letter_case_and_logged_under_its_catalogue_name()
    {
        var handler = HandlerFor([Plain(ListName, new { Count = 3 })]);

        var result = await handler.CallAsync(Context(), ListName.ToUpperInvariant(), null, CancellationToken.None);

        result.IsError.ShouldBeFalse();
        result.Tool.ShouldBe(ListName);
        result.Outcome.ShouldBe(McpCallOutcome.Ok);
        JsonDocument.Parse(result.Text).RootElement.GetProperty("count").GetInt32().ShouldBe(3);
    }

    [Test]
    public async Task A_placeholder_from_one_call_restores_in_the_next_call_of_the_same_token_and_is_refused_for_another_token()
    {
        var search = new ConfigurableAssistantSkill(
            SearchName, McpExposure.Read, (arguments, _) => Task.FromResult(SkillResult.Ok(new { Echo = arguments[Words] })), [WordsParameter]);
        var handler = HandlerFor([PersonList(), search]);
        var tokenA = Context();
        var tokenB = Context();

        var listed = await handler.CallAsync(tokenA, ListName, null, CancellationToken.None);
        var placeholder = JsonDocument.Parse(listed.Text).RootElement.GetProperty("items")[0].GetProperty("senderName").GetString()!;
        var again = await handler.CallAsync(tokenA, SearchName, Arguments((Words, placeholder)), CancellationToken.None);
        var foreign = await handler.CallAsync(tokenB, SearchName, Arguments((Words, placeholder)), CancellationToken.None);

        placeholder.ShouldStartWith("NAME-");
        listed.Text.ShouldNotContain(Person);
        again.IsError.ShouldBeFalse();
        search.Started.ShouldBe(1);
        foreign.IsError.ShouldBeTrue();
        foreign.Outcome.ShouldBe(McpCallOutcome.PseudonymRefused);
        foreign.Text.ShouldContain(AssistantSkillErrors.PseudonymRefused);
    }

    [Test]
    public async Task The_failure_codes_of_the_check_chain_arrive_as_codes_without_a_message()
    {
        var failing = new ConfigurableAssistantSkill(
            "failing_skill", McpExposure.Read, (_, _) => throw new InvalidOperationException(Secret));
        var notFound = new ConfigurableAssistantSkill(
            "missing_skill", McpExposure.Read, (_, _) => Task.FromResult(SkillResult.Failure(AssistantSkillErrors.InvalidId)));
        var needsWords = new ConfigurableAssistantSkill(
            SearchName, McpExposure.Read, (_, _) => Task.FromResult(SkillResult.Ok(new { })), [WordsParameter]);
        var handler = HandlerFor([failing, notFound, needsWords]);

        var threw = await handler.CallAsync(Context(), "failing_skill", null, CancellationToken.None);
        var coded = await handler.CallAsync(Context(), "missing_skill", null, CancellationToken.None);
        var invalid = await handler.CallAsync(Context(), SearchName, null, CancellationToken.None);

        threw.Outcome.ShouldBe(McpCallOutcome.ToolFailed);
        threw.Text.ShouldContain(AssistantSkillErrors.SkillFailed);
        threw.Text.ShouldNotContain(Secret);
        coded.Outcome.ShouldBe(McpCallOutcome.ToolFailed);
        coded.Text.ShouldContain(AssistantSkillErrors.InvalidId);
        invalid.Outcome.ShouldBe(McpCallOutcome.InvalidParameter);
        invalid.Text.ShouldContain(AssistantSkillErrors.InvalidParameter);
        invalid.Text.ShouldContain(Words);
        needsWords.Started.ShouldBe(0);
        _logs.AllText.ShouldAllBe(line => !line.Contains(Secret, StringComparison.Ordinal));
    }

    [Test]
    public async Task A_distill_authored_result_is_not_masked_and_a_name_left_in_a_key_is_withheld()
    {
        var knowledge = new ConfigurableAssistantSkill(
            "knowledge_skill", McpExposure.Read,
            (_, _) => Task.FromResult(SkillResult.Ok(new { Text = $"Anna Meier is only an example at https://example.org/x" }, isDistillAuthored: true)));
        var leaking = new ConfigurableAssistantSkill(
            "leaking_skill", McpExposure.Read,
            (_, _) => Task.FromResult(SkillResult.Ok(new Dictionary<string, int> { [Person] = 1 })));
        var handler = HandlerFor([knowledge, leaking]);

        var authored = await handler.CallAsync(Context(), "knowledge_skill", null, CancellationToken.None);
        var withheld = await handler.CallAsync(Context(), "leaking_skill", null, CancellationToken.None);

        authored.IsError.ShouldBeFalse();
        authored.Text.ShouldContain("https://example.org/x");
        withheld.IsError.ShouldBeTrue();
        withheld.Outcome.ShouldBe(McpCallOutcome.ResultWithheld);
        withheld.Text.ShouldContain(McpServerTexts.ResultWithheld);
        withheld.Text.ShouldNotContain(Person);
    }

    [Test]
    public async Task A_result_over_the_limit_is_cut_with_the_fixed_notice()
    {
        var handler = HandlerFor([Plain("long_skill", new { Body = new string('x', LongTextChars) })]);

        var result = await handler.CallAsync(Context(), "long_skill", null, CancellationToken.None);

        result.IsError.ShouldBeFalse();
        result.Outcome.ShouldBe(McpCallOutcome.Truncated);
        result.Text.Length.ShouldBe(AssistantDefaults.MaxToolResultChars + McpServerTexts.Truncated.Length);
        result.Text.ShouldEndWith(McpServerTexts.Truncated);
    }

    [Test]
    public async Task A_call_that_runs_too_long_answers_timed_out_and_one_the_caller_abandons_is_no_timeout()
    {
        var hanging = new ConfigurableAssistantSkill(
            "hanging_skill", McpExposure.Read, async (_, token) =>
            {
                await Task.Delay(Timeout.Infinite, token);
                return SkillResult.Ok(new { });
            });
        var handler = HandlerFor([hanging], new McpCallLimits(Long, Short));
        var patient = HandlerFor([hanging], new McpCallLimits(Long, Long));

        var timedOut = await handler.CallAsync(Context(), "hanging_skill", null, CancellationToken.None);
        using var abandoned = new CancellationTokenSource(Short);
        var cancelled = () => patient.CallAsync(Context(), "hanging_skill", null, abandoned.Token);

        timedOut.IsError.ShouldBeTrue();
        timedOut.Outcome.ShouldBe(McpCallOutcome.TimedOut);
        timedOut.Text.ShouldContain(McpErrorCodes.TimedOut);
        await Should.ThrowAsync<OperationCanceledException>(cancelled);
    }

    [Test]
    public async Task A_second_call_of_one_token_waits_then_answers_busy_while_another_token_is_not_blocked_and_the_gate_frees_afterwards()
    {
        var release = new TaskCompletionSource();
        var started = new TaskCompletionSource();
        var blocking = new ConfigurableAssistantSkill(
            "blocking_skill", McpExposure.Read, async (_, _) =>
            {
                started.TrySetResult();
                await release.Task;
                return SkillResult.Ok(new { Done = true });
            });
        var handler = HandlerFor([blocking], new McpCallLimits(Short, Long));
        var token = Context();

        var first = handler.CallAsync(token, "blocking_skill", null, CancellationToken.None);
        await started.Task.WaitAsync(Long);
        var busy = await handler.CallAsync(token, "blocking_skill", null, CancellationToken.None);
        var other = handler.CallAsync(Context(), "blocking_skill", null, CancellationToken.None);
        release.SetResult();

        busy.IsError.ShouldBeTrue();
        busy.Outcome.ShouldBe(McpCallOutcome.Busy);
        busy.Text.ShouldBeEmpty();
        (await first).IsError.ShouldBeFalse();
        (await other).IsError.ShouldBeFalse();
        (await handler.CallAsync(token, "blocking_skill", null, CancellationToken.None)).IsError.ShouldBeFalse();
    }

    [Test]
    public async Task Parallel_calls_of_one_token_never_run_together_and_keep_one_placeholder_for_one_person()
    {
        var people = new ConfigurableAssistantSkill(
            ListName, McpExposure.Read,
            async (_, _) =>
            {
                await Task.Delay(TimeSpan.FromMilliseconds(10));
                return SkillResult.Ok(new { Items = new[] { new { SenderName = Person } } });
            });
        var handler = HandlerFor([people], new McpCallLimits(Long, Long));
        var token = Context();

        var results = await Task.WhenAll(Enumerable.Range(0, ParallelCalls)
            .Select(_ => Task.Run(() => handler.CallAsync(token, ListName, null, CancellationToken.None))));

        people.Started.ShouldBe(ParallelCalls);
        people.HighestRunning.ShouldBe(1);
        results.ShouldAllBe(result => !result.IsError);
        results.Select(result => result.Text).Distinct().Count().ShouldBe(1);
        _maps.ToString().ShouldContain("maps = 1");
    }

    [Test]
    public async Task When_the_numbers_of_the_map_run_out_during_masking_the_map_is_renewed_and_the_call_answers_list_again()
    {
        var emails = new ConfigurableAssistantSkill(
            "emails_skill", McpExposure.Read,
            (_, _) => Task.FromResult(SkillResult.Ok(new { Items = Enumerable.Range(0, ManyEmails).Select(i => $"user{i}@example.org").ToArray() })));
        var handler = HandlerFor([emails]);
        var token = Context();
        SeedMails(token.TokenId);

        var refused = await handler.CallAsync(token, "emails_skill", null, CancellationToken.None);
        var renewed = await handler.CallAsync(token, "emails_skill", null, CancellationToken.None);

        refused.IsError.ShouldBeTrue();
        refused.Outcome.ShouldBe(McpCallOutcome.PseudonymRefused);
        refused.Text.ShouldContain(McpServerTexts.ListAgain);
        refused.Text.ShouldNotContain("example.org");
        renewed.IsError.ShouldBeFalse();
        renewed.Text.ShouldContain("MAIL-0001");
        renewed.Text.ShouldNotContain("example.org");
    }

    [Test]
    public async Task A_result_that_needs_more_numbers_than_a_whole_map_has_is_refused_every_time_and_never_leaks_a_value()
    {
        var emails = new ConfigurableAssistantSkill(
            "emails_skill", McpExposure.Read,
            (_, _) => Task.FromResult(SkillResult.Ok(new { Items = Enumerable.Range(0, FarTooManyEmails).Select(i => $"user{i}@example.org").ToArray() })));
        var handler = HandlerFor([emails]);
        var token = Context();

        var first = await handler.CallAsync(token, "emails_skill", null, CancellationToken.None);
        var second = await handler.CallAsync(token, "emails_skill", null, CancellationToken.None);

        first.Outcome.ShouldBe(McpCallOutcome.PseudonymRefused);
        second.Outcome.ShouldBe(McpCallOutcome.PseudonymRefused);
        (first.Text + second.Text).ShouldNotContain("example.org");
    }

    [Test]
    public async Task An_unmasked_token_sees_the_real_name_without_a_dictionary_and_a_masked_one_does_not()
    {
        var handler = HandlerFor([PersonList()]);

        var unmasked = await handler.CallAsync(Context(McpMasking.Unmasked), ListName, null, CancellationToken.None);
        var buildsAfterUnmasked = _dictionary.Builds;
        var masked = await handler.CallAsync(Context(), ListName, null, CancellationToken.None);

        unmasked.Text.ShouldContain(Person);
        unmasked.Masked.ShouldBeFalse();
        buildsAfterUnmasked.ShouldBe(0);
        masked.Text.ShouldNotContain(Person);
        masked.Masked.ShouldBeTrue();
    }

    [Test]
    public async Task A_result_with_external_content_is_framed_as_untrusted_after_the_masking_and_one_without_is_not()
    {
        var external = new ConfigurableAssistantSkill(
            ListName, McpExposure.Read,
            (_, _) => Task.FromResult(SkillResult.Ok(new { Items = new[] { new { SenderName = Person } } }, containsExternalContent: true)));
        var handler = HandlerFor([external, Plain(SearchName, new { Count = 2 })]);

        foreach (var masking in new[] { McpMasking.Masked, McpMasking.Unmasked })
        {
            var framed = await handler.CallAsync(Context(masking), ListName, null, CancellationToken.None);
            var root = JsonDocument.Parse(framed.Text).RootElement;

            framed.IsError.ShouldBeFalse();
            root.EnumerateObject().Select(property => property.Name)
                .ShouldBe([McpUntrustedFrame.FlagKey, McpUntrustedFrame.NoticeKey, McpUntrustedFrame.DataKey]);
            root.GetProperty(McpUntrustedFrame.FlagKey).GetBoolean().ShouldBeTrue();
            root.GetProperty(McpUntrustedFrame.NoticeKey).GetString().ShouldBe(ToolResultMarkers.UntrustedContentNotice);
            var sender = root.GetProperty(McpUntrustedFrame.DataKey).GetProperty("items")[0].GetProperty("senderName").GetString();
            if (masking == McpMasking.Masked)
            {
                sender.ShouldStartWith("NAME-");
            }
            else
            {
                sender.ShouldBe(Person);
            }
        }

        var plain = await handler.CallAsync(Context(), SearchName, null, CancellationToken.None);
        plain.Text.ShouldNotContain(McpUntrustedFrame.FlagKey);
        JsonDocument.Parse(plain.Text).RootElement.GetProperty("count").GetInt32().ShouldBe(2);
    }

    [Test]
    public async Task The_fixed_notice_never_trips_the_output_net_even_when_a_name_of_the_dictionary_occurs_in_it()
    {
        const string nameInTheNotice = "Chat Message";
        _dictionary = new FixedPseudonymDictionarySource(PseudonymDictionary.Build([nameInTheNotice], [], []));
        var external = new ConfigurableAssistantSkill(
            ListName, McpExposure.Read, (_, _) => Task.FromResult(SkillResult.Ok(new { Count = 1 }, containsExternalContent: true)));
        var handler = HandlerFor([external]);
        var session = await new McpSessionFactory(_dictionary, _maps).CreateAsync(Guid.NewGuid(), McpMasking.Masked, CancellationToken.None);

        var result = await handler.CallAsync(Context(), ListName, null, CancellationToken.None);

        McpOutputNet.Withholds(session, JsonValue.Create(ToolResultMarkers.UntrustedContentNotice), distillAuthored: false).ShouldBeTrue();
        result.IsError.ShouldBeFalse();
        result.Outcome.ShouldBe(McpCallOutcome.Ok);
        result.Text.ShouldContain(McpUntrustedFrame.NoticeKey);
    }

    [Test]
    public async Task An_account_list_leaves_out_the_notify_only_accounts_and_counts_again()
    {
        var accounts = new ConfigurableAssistantSkill(
            ListName, McpExposure.Read,
            (_, _) => Task.FromResult(SkillResult.Ok(
                AssistantListResult<AssistantAccountItem>.Of(
                [
                    new AssistantAccountItem(Guid.NewGuid(), "Mailbox", SourceKind.Imap, true, null, null, false, SourceProcessingMode.Distill),
                    new AssistantAccountItem(Guid.NewGuid(), "Quiet chat", SourceKind.Slack, true, null, null, false, SourceProcessingMode.NotifyOnly),
                ]),
                containsExternalContent: true)));
        var handler = HandlerFor([accounts]);

        var result = await handler.CallAsync(Context(McpMasking.Unmasked), ListName, null, CancellationToken.None);
        var data = JsonDocument.Parse(result.Text).RootElement.GetProperty(McpUntrustedFrame.DataKey);

        data.GetProperty("count").GetInt32().ShouldBe(1);
        data.GetProperty("total").GetInt32().ShouldBe(1);
        data.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("displayName").GetString()).ShouldBe(["Mailbox"]);
        result.Text.ShouldNotContain("Quiet chat");
    }

    [Test]
    public void The_handler_depends_on_no_model_resolver_or_provider()
    {
        var names = typeof(McpSkillCallHandler).GetConstructors().SelectMany(constructor => constructor.GetParameters())
            .Select(parameter => parameter.ParameterType.Name)
            .ToList();

        names.ShouldNotContain(nameof(IAssistantLlmResolver));
        names.ShouldNotContain("ILlmProviderFactory");
        names.ShouldBe(
        [
            nameof(McpToolCatalog), nameof(McpSessionFactory), nameof(McpPseudonymMapStore), nameof(McpTokenCallGate),
            nameof(McpCallLimits), "ILogger`1",
        ]);
    }

    [Test]
    public async Task Nothing_private_reaches_the_log()
    {
        var failing = new ConfigurableAssistantSkill(
            "failing_skill", McpExposure.Read, (_, _) => throw new InvalidOperationException($"{Person} {Secret}"));
        var handler = HandlerFor([failing, PersonList()]);

        await handler.CallAsync(Context(), "failing_skill", null, CancellationToken.None);
        await handler.CallAsync(Context(), ListName, null, CancellationToken.None);

        var logs = string.Join('\n', _logs.AllText);
        logs.ShouldNotContain(Secret);
        logs.ShouldNotContain(Person);
        logs.ShouldNotContain("Meier");
    }

    private McpSkillCallHandler HandlerFor(IEnumerable<IAssistantSkill> skills, McpCallLimits? limits = null)
    {
        var catalogue = new AssistantSkillCatalogue(skills);
        var effective = limits ?? McpCallLimits.Default;
        return new McpSkillCallHandler(
            new McpToolCatalog(catalogue),
            new McpSessionFactory(_dictionary, _maps),
            _maps,
            new McpTokenCallGate(effective),
            effective,
            new CapturingLogger<McpSkillCallHandler>(_logs));
    }

    private void SeedMails(Guid tokenId)
    {
        var map = _maps.MapFor(tokenId);
        for (var index = 0; index < SeededMails; index++)
        {
            map.TokenFor(PseudonymKind.Mail, $"seed{index}@seed.example");
        }
    }

    private static ConfigurableAssistantSkill Plain(string name, object data) =>
        new(name, McpExposure.Read, (_, _) => Task.FromResult(SkillResult.Ok(data)));

    private static ConfigurableAssistantSkill PersonList() =>
        new(ListName, McpExposure.Read, (_, _) => Task.FromResult(SkillResult.Ok(new { Items = new[] { new { SenderName = Person } } })));

    private static McpCallContext Context(McpMasking masking = McpMasking.Masked) =>
        new(Guid.NewGuid(), McpAccessMode.Read, masking, McpProtocolEra.Modern);

    private static Dictionary<string, JsonElement> Arguments(params (string Name, string Value)[] pairs) =>
        pairs.ToDictionary(pair => pair.Name, pair => JsonSerializer.SerializeToElement(pair.Value));
}
