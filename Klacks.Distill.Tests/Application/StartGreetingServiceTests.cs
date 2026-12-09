// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Assistant;
using Klacks.Distill.Api.Application.Assistant.Greeting;
using Klacks.Distill.Api.Application.Assistant.Resources;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Handlers;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Application.SetupPlaybooks;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services.Assistant.Providers;
using Klacks.Distill.Api.Domain.Services.Assistant.Pseudonymization;
using Klacks.Distill.Tests.Infrastructure;
using Klacks.Distill.Tests.Integration;
using Microsoft.Extensions.Options;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The start greeting service with doubles at every edge: the owner's setting, the full greeting once per installation day, the
/// facts, the model call (success, no model, budget, limit of calls, time limit, failure, rejection) and what each costs, what the
/// request carries, and that nothing but kind, source, reason and counts is logged.
/// </summary>
[TestFixture]
public class StartGreetingServiceTests
{
    private const string English = "en";
    private const string ModelId = "greeting-model";
    private const int Budget = 1_000_000;
    private const int FactsNew = 3;
    private const int FactsOpen = 12;
    private const int FactsUrgent = 2;
    private const int FactsToday = 5;
    private const int FactsTomorrow = 6;
    private const int FactsOverdue = 4;
    private const int ReportedInput = 300;
    private const int ReportedOutput = 40;
    private const int Simultaneous = 16;
    private const string TextMarker = "greeting-text-marker-zeta";
    private const string ExceptionMarker = "exception-marker-5e07";
    private const string Goodmorning = "Good morning. 3 new notes came in.";

    private static readonly DateTime Morning = new(2026, 12, 3, 9, 0, 0, DateTimeKind.Utc);

    private IAssistantLlmResolver _resolver = null!;
    private IDistillSettingsProvider _settings = null!;
    private IAssistantReadRepository _notes = null!;
    private ILlmSettingsRepository _llmSettings = null!;
    private ISourceAccountRepository _sources = null!;
    private IChannelSetupRepository _channelSetup = null!;
    private static readonly SetupPlaybookCatalogue PlaybookCatalogue = new();

    private ChannelSetupGuide _guide = null!;
    private SetupPlaybookRunStore _playbookRuns = null!;
    private List<SourceAccount> _accounts = null!;
    private bool _quiet;
    private InMemoryOwnerNotificationDispatchStore _situations = null!;
    private RecordingUsageRepository _usage = null!;
    private UsageRecordingBreaker _breaker = null!;
    private MovableClock _clock = null!;
    private ManualTimeProvider _time = null!;
    private StartGreetingDayLedger _ledger = null!;
    private LogCapture _logs = null!;
    private List<AssistantNoteQuery> _queries = null!;
    private int _resolverCalls;
    private int _budget;
    private StartGreetingMode _mode;
    private StartGreetingService? _service;
    private TaskCompletionSource _called = new();

    private StartGreetingService Service => _service ??= Create();

    [SetUp]
    public void SetUp()
    {
        _resolver = Substitute.For<IAssistantLlmResolver>();
        _settings = Substitute.For<IDistillSettingsProvider>();
        _notes = Substitute.For<IAssistantReadRepository>();
        _situations = new InMemoryOwnerNotificationDispatchStore("protected-token", 1);
        _usage = new RecordingUsageRepository();
        _breaker = new UsageRecordingBreaker();
        _clock = new MovableClock(Morning);
        _time = new ManualTimeProvider(new DateTimeOffset(Morning, TimeSpan.Zero));
        _ledger = new StartGreetingDayLedger();
        _logs = new LogCapture();
        _queries = [];
        _resolverCalls = 0;
        _budget = Budget;
        _mode = StartGreetingMode.Model;
        _service = null;
        _settings.GetAsync(Arg.Any<CancellationToken>()).Returns(_ => Task.FromResult(new EffectiveDistillSettings("en", _budget, _mode)));
        _notes.CountNotesAsync(Arg.Any<AssistantNoteQuery>(), Arg.Any<CancellationToken>())
            .Returns(call => Task.FromResult(Count(call.Arg<AssistantNoteQuery>())));
        _quiet = false;
        _accounts = [new SourceAccount { Id = Guid.NewGuid() }];
        _llmSettings = Substitute.For<ILlmSettingsRepository>();
        _llmSettings.FindDefaultModelAsync(Arg.Any<CancellationToken>()).Returns(_ => Task.FromResult<LlmModelSetting?>(
            new LlmModelSetting { Id = Guid.NewGuid(), ModelId = ModelId, ProviderId = "greeting-provider", IsEnabled = false, IsDefault = true }));
        _sources = Substitute.For<ISourceAccountRepository>();
        _sources.ListAsync(Arg.Any<CancellationToken>()).Returns(_ => Task.FromResult(_accounts.ToList()));
        _sources.ListKindStatsAsync(Arg.Any<CancellationToken>()).Returns(_ => Task.FromResult<IReadOnlyList<SourceKindStat>>(_accounts
            .GroupBy(account => account.Kind)
            .Select(group => new SourceKindStat(group.Key, group.Count(), group.Max(account => account.CreatedUtc)))
            .ToList()));
        _guide = new ChannelSetupGuide { State = ChannelSetupState.NotStarted };
        _playbookRuns = new SetupPlaybookRunStore(TimeProvider.System);
        _channelSetup = Substitute.For<IChannelSetupRepository>();
        _channelSetup.FindAsync(Arg.Any<CancellationToken>()).Returns(_ => Task.FromResult(_guide));
    }

    [Test]
    public async Task A_postponed_guide_with_open_kinds_adds_the_reminder_also_to_a_greeting_with_facts_and_the_model_still_words_it()
    {
        _guide = new ChannelSetupGuide
        {
            State = ChannelSetupState.Postponed,
            Choices = [new ChannelSetupChoice { Kind = SourceKind.Signal, ChosenUtc = _clock.UtcNow }],
        };
        var provider = UseModel(GreetingScriptProvider.Says(Goodmorning));

        var greeting = await Service.ComposeAsync(English, null, CancellationToken.None);

        greeting.ShouldNotBeNull().Facts.FirstStep.ShouldBe(StartGreetingFirstStep.ContinueChannelSetup);
        greeting.Facts.NewNotes.ShouldBe(FactsNew);
        greeting.Source.ShouldBe(StartGreetingSource.Model);
        provider.Requests.ShouldHaveSingleItem();
    }

    [Test]
    public async Task A_skipped_or_connected_choice_brings_no_reminder()
    {
        var chosen = _clock.UtcNow;
        _accounts = [new SourceAccount { Id = Guid.NewGuid(), Kind = SourceKind.Telegram, CreatedUtc = chosen.AddMinutes(1) }];
        _guide = new ChannelSetupGuide
        {
            State = ChannelSetupState.Postponed,
            Choices =
            [
                new ChannelSetupChoice { Kind = SourceKind.Signal, Skipped = true, ChosenUtc = chosen },
                new ChannelSetupChoice { Kind = SourceKind.Telegram, ChosenUtc = chosen },
            ],
        };

        (await Service.ComposeAsync(English, null, CancellationToken.None)).ShouldNotBeNull().Facts.FirstStep
            .ShouldBe(StartGreetingFirstStep.None);
    }

    [Test]
    public async Task A_connected_mail_choice_whose_playbook_run_awaits_the_check_still_brings_the_reminder()
    {
        _quiet = true;
        var chosen = _clock.UtcNow;
        _accounts = [new SourceAccount { Id = Guid.NewGuid(), Kind = SourceKind.Imap, CreatedUtc = chosen.AddMinutes(1) }];
        _guide = new ChannelSetupGuide
        {
            State = ChannelSetupState.Guiding,
            Choices = [new ChannelSetupChoice { Kind = SourceKind.Imap, ChosenUtc = chosen }],
        };
        var run = new SetupPlaybookRun(PlaybookCatalogue.DefaultOf(SourceKind.Imap));
        run.Saved(_accounts[0].Id);
        _playbookRuns.Start(run);

        (await Service.ComposeAsync(English, null, CancellationToken.None)).ShouldNotBeNull().Facts.FirstStep
            .ShouldBe(StartGreetingFirstStep.ContinueChannelSetup);

        _playbookRuns.End();

        (await Service.ComposeAsync(English, null, CancellationToken.None)).ShouldNotBeNull().Facts.FirstStep
            .ShouldBe(StartGreetingFirstStep.None);
    }

    [Test]
    public async Task Without_a_default_model_the_ai_step_wins_over_the_reminder()
    {
        _quiet = true;
        _llmSettings.FindDefaultModelAsync(Arg.Any<CancellationToken>()).Returns(Task.FromResult<LlmModelSetting?>(null));
        _guide = new ChannelSetupGuide
        {
            State = ChannelSetupState.Guiding,
            Choices = [new ChannelSetupChoice { Kind = SourceKind.Telegram, ChosenUtc = _clock.UtcNow }],
        };

        (await Service.ComposeAsync(English, null, CancellationToken.None)).ShouldNotBeNull().Facts.FirstStep
            .ShouldBe(StartGreetingFirstStep.ConnectAi);
    }

    [Test]
    public async Task A_reminder_with_nothing_to_report_is_not_a_welcome_and_the_model_may_word_it()
    {
        _quiet = true;
        _guide = new ChannelSetupGuide
        {
            State = ChannelSetupState.Postponed,
            Choices = [new ChannelSetupChoice { Kind = SourceKind.Mastodon, ChosenUtc = _clock.UtcNow }],
        };
        var provider = UseModel(GreetingScriptProvider.Says(Goodmorning));

        var greeting = await Service.ComposeAsync(English, null, CancellationToken.None);

        greeting.ShouldNotBeNull().Facts.FirstStep.ShouldBe(StartGreetingFirstStep.ContinueChannelSetup);
        provider.Requests.ShouldHaveSingleItem();
    }

    [Test]
    public async Task A_fresh_installation_without_a_default_model_is_welcomed_with_the_step_to_connect_an_ai_provider()
    {
        _quiet = true;
        _llmSettings.FindDefaultModelAsync(Arg.Any<CancellationToken>()).Returns(Task.FromResult<LlmModelSetting?>(null));
        _accounts.Clear();

        var greeting = await Service.ComposeAsync(English, null, CancellationToken.None);

        greeting.ShouldNotBeNull();
        greeting.Kind.ShouldBe(StartGreetingKind.Full);
        greeting.Source.ShouldBe(StartGreetingSource.Template);
        greeting.Facts.FirstStep.ShouldBe(StartGreetingFirstStep.ConnectAi);
        greeting.FallbackReason.ShouldBeNull();
        _resolverCalls.ShouldBe(0);
    }

    [Test]
    public async Task With_a_model_but_no_source_the_welcome_names_the_first_source_and_never_asks_the_model()
    {
        _quiet = true;
        _accounts.Clear();
        var provider = UseModel(GreetingScriptProvider.Says(Goodmorning));

        var greeting = await Service.ComposeAsync(English, null, CancellationToken.None);

        greeting.ShouldNotBeNull();
        greeting.Facts.FirstStep.ShouldBe(StartGreetingFirstStep.ConnectSource);
        greeting.Source.ShouldBe(StartGreetingSource.Template);
        greeting.Text.ShouldBeNull();
        _resolverCalls.ShouldBe(0);
        provider.Requests.ShouldBeEmpty();
        _usage.Added.ShouldBeEmpty();
    }

    [Test]
    public async Task A_default_model_that_is_switched_off_later_never_brings_the_welcome_back_and_the_template_mode_also_welcomes()
    {
        _quiet = true;
        _mode = StartGreetingMode.TemplateOnly;

        (await Service.ComposeAsync(English, null, CancellationToken.None)).ShouldNotBeNull().Facts.FirstStep.ShouldBe(StartGreetingFirstStep.None);
        _ledger.ReleaseFull(_clock.Today);
        _accounts.Clear();

        (await Service.ComposeAsync(English, null, CancellationToken.None)).ShouldNotBeNull().Facts.FirstStep.ShouldBe(StartGreetingFirstStep.ConnectSource);
    }

    [Test]
    public async Task A_greeting_with_something_to_report_is_never_replaced_by_the_welcome()
    {
        _accounts.Clear();
        _llmSettings.FindDefaultModelAsync(Arg.Any<CancellationToken>()).Returns(Task.FromResult<LlmModelSetting?>(null));

        var greeting = await Service.ComposeAsync(English, null, CancellationToken.None);

        greeting.ShouldNotBeNull().Facts.FirstStep.ShouldBe(StartGreetingFirstStep.None);
        greeting.Facts.NewNotes.ShouldBe(FactsNew);
    }

    [Test]
    public async Task The_welcome_comes_once_a_day_and_a_further_greeting_is_the_short_one()
    {
        _quiet = true;
        _accounts.Clear();
        (await Service.ComposeAsync(English, null, CancellationToken.None)).ShouldNotBeNull().Facts.FirstStep.ShouldBe(StartGreetingFirstStep.ConnectSource);

        var again = await Service.ComposeAsync(English, null, CancellationToken.None);

        again.ShouldNotBeNull().Kind.ShouldBe(StartGreetingKind.Short);
        again.Facts.ShouldBe(StartGreetingFacts.None);
    }

    [Test]
    public async Task Off_gives_nothing_and_touches_neither_the_model_nor_the_notes_nor_the_claim()
    {
        _mode = StartGreetingMode.Off;
        var provider = UseModel(GreetingScriptProvider.Says(Goodmorning));

        var greeting = await Service.ComposeAsync(English, null, CancellationToken.None);

        greeting.ShouldBeNull();
        _resolverCalls.ShouldBe(0);
        provider.Requests.ShouldBeEmpty();
        _queries.ShouldBeEmpty();
        _ledger.TryClaimFull(_clock.Today).ShouldBeTrue();
    }

    [Test]
    public async Task Template_only_gives_the_full_template_with_the_facts_and_never_asks_the_model()
    {
        _mode = StartGreetingMode.TemplateOnly;
        var provider = UseModel(GreetingScriptProvider.Says(Goodmorning));

        var greeting = await Service.ComposeAsync(English, null, CancellationToken.None);

        greeting.ShouldNotBeNull();
        greeting.Kind.ShouldBe(StartGreetingKind.Full);
        greeting.Source.ShouldBe(StartGreetingSource.Template);
        greeting.Text.ShouldBeNull();
        greeting.FallbackReason.ShouldBeNull();
        greeting.Tokens.ShouldBe(StartGreetingTokens.None);
        greeting.Facts.ShouldBe(new StartGreetingFacts(FactsNew, FactsOpen, FactsToday, FactsTomorrow, FactsOverdue, FactsUrgent, 0, false));
        greeting.Day.ShouldBe(new DateOnly(2026, 12, 3));
        _resolverCalls.ShouldBe(0);
        provider.Requests.ShouldBeEmpty();
        _usage.Added.ShouldBeEmpty();
    }

    [Test]
    public async Task The_model_greeting_is_shown_and_its_reported_tokens_are_charged_once()
    {
        var provider = UseModel(GreetingScriptProvider.Says(Goodmorning, ReportedInput, ReportedOutput));

        var greeting = await Service.ComposeAsync(English, null, CancellationToken.None);

        greeting.ShouldNotBeNull();
        greeting.Kind.ShouldBe(StartGreetingKind.Full);
        greeting.Source.ShouldBe(StartGreetingSource.Model);
        greeting.Text.ShouldBe(Goodmorning);
        greeting.FallbackReason.ShouldBeNull();
        greeting.Daypart.ShouldBe(StartGreetingDaypart.Morning);
        greeting.Tokens.ShouldBe(new StartGreetingTokens(ReportedInput, ReportedOutput));
        provider.Requests.Count.ShouldBe(1);
        _usage.Added.Select(entry => (entry.Input, entry.Output)).ShouldBe([(ReportedInput, ReportedOutput)]);
        _usage.Added.Single().Day.ShouldBe(new DateOnly(2026, 12, 3));
    }

    [Test]
    public async Task A_provider_that_reports_no_usage_is_charged_by_estimate()
    {
        UseModel(GreetingScriptProvider.Says(Goodmorning));

        var greeting = await Service.ComposeAsync(English, null, CancellationToken.None);

        greeting!.Source.ShouldBe(StartGreetingSource.Model);
        greeting.Tokens.Input.ShouldBeGreaterThan(0);
        greeting.Tokens.Output.ShouldBeGreaterThan(0);
        _usage.Added.Count.ShouldBe(1);
    }

    [TestCase(0, StartGreetingDaypart.Morning)]
    [TestCase(5, StartGreetingDaypart.Morning)]
    [TestCase(11, StartGreetingDaypart.Morning)]
    [TestCase(12, StartGreetingDaypart.Afternoon)]
    [TestCase(17, StartGreetingDaypart.Afternoon)]
    [TestCase(18, StartGreetingDaypart.Evening)]
    [TestCase(23, StartGreetingDaypart.Evening)]
    public async Task The_day_part_follows_the_local_hour(int hour, StartGreetingDaypart expected)
    {
        _mode = StartGreetingMode.TemplateOnly;
        _clock.UtcNow = new DateTime(2026, 12, 3, hour, 30, 0, DateTimeKind.Utc);

        var greeting = await Service.ComposeAsync(English, null, CancellationToken.None);

        greeting!.Daypart.ShouldBe(expected);
    }

    [Test]
    public async Task The_second_greeting_of_the_day_is_short_a_template_without_facts_and_without_the_model()
    {
        var provider = UseModel(GreetingScriptProvider.Says(Goodmorning));
        await Service.ComposeAsync(English, null, CancellationToken.None);
        _queries.Clear();

        var second = await Service.ComposeAsync(English, null, CancellationToken.None);
        var third = await Service.ComposeAsync(English, null, CancellationToken.None);

        foreach (var greeting in new[] { second, third })
        {
            greeting!.Kind.ShouldBe(StartGreetingKind.Short);
            greeting.Source.ShouldBe(StartGreetingSource.Template);
            greeting.Text.ShouldBeNull();
            greeting.FallbackReason.ShouldBeNull();
            greeting.Facts.ShouldBe(StartGreetingFacts.None);
            greeting.Tokens.ShouldBe(StartGreetingTokens.None);
        }

        provider.Requests.Count.ShouldBe(1);
        _queries.ShouldBeEmpty();
    }

    [Test]
    public async Task A_new_installation_day_gives_a_full_greeting_again()
    {
        _mode = StartGreetingMode.TemplateOnly;
        (await Service.ComposeAsync(English, null, CancellationToken.None))!.Kind.ShouldBe(StartGreetingKind.Full);
        (await Service.ComposeAsync(English, null, CancellationToken.None))!.Kind.ShouldBe(StartGreetingKind.Short);

        _clock.UtcNow = Morning.AddDays(1);

        (await Service.ComposeAsync(English, null, CancellationToken.None))!.Kind.ShouldBe(StartGreetingKind.Full);
    }

    [Test]
    public async Task Of_many_simultaneous_requests_exactly_one_is_full_and_asks_the_model_once()
    {
        var provider = UseModel(GreetingScriptProvider.Says(Goodmorning));

        var all = await Task.WhenAll(Enumerable.Range(0, Simultaneous).Select(_ => Task.Run(() => Service.ComposeAsync(English, null, CancellationToken.None))));

        all.Count(greeting => greeting!.Kind == StartGreetingKind.Full).ShouldBe(1);
        provider.Requests.Count.ShouldBe(1);
    }

    [Test]
    public async Task A_failed_full_greeting_keeps_the_claim()
    {
        UseModel(new GreetingScriptProvider((_, _) => throw new HttpRequestException(ExceptionMarker)));

        (await Service.ComposeAsync(English, null, CancellationToken.None))!.Kind.ShouldBe(StartGreetingKind.Full);
        (await Service.ComposeAsync(English, null, CancellationToken.None))!.Kind.ShouldBe(StartGreetingKind.Short);
    }

    [Test]
    public async Task Without_a_usable_model_the_full_greeting_is_a_template_with_the_reason_no_model()
    {
        _resolver.ResolveAsync(Arg.Any<CancellationToken>()).Returns(Task.FromResult<AssistantLlm?>(null));

        var greeting = await Service.ComposeAsync(English, null, CancellationToken.None);

        greeting!.Source.ShouldBe(StartGreetingSource.Template);
        greeting.FallbackReason.ShouldBe(StartGreetingFallbackReason.NoModel);
        greeting.Facts.NewNotes.ShouldBe(FactsNew);
        _usage.Added.ShouldBeEmpty();
    }

    [Test]
    public async Task A_model_that_cannot_be_resolved_gives_the_template_with_the_reason_failed()
    {
        _resolver.ResolveAsync(Arg.Any<CancellationToken>()).Returns<Task<AssistantLlm?>>(_ => throw new InvalidOperationException(ExceptionMarker));

        var greeting = await Service.ComposeAsync(English, null, CancellationToken.None);

        greeting!.FallbackReason.ShouldBe(StartGreetingFallbackReason.Failed);
        _logs.AllText.ShouldAllBe(line => !line.Contains(ExceptionMarker, StringComparison.Ordinal));
    }

    [TestCase(0)]
    [TestCase(100)]
    public async Task A_budget_that_does_not_hold_the_call_gives_the_template_and_no_call_and_no_charge(int budget)
    {
        _budget = budget;
        var provider = UseModel(GreetingScriptProvider.Says(Goodmorning));

        var greeting = await Service.ComposeAsync(English, null, CancellationToken.None);

        greeting!.Source.ShouldBe(StartGreetingSource.Template);
        greeting.FallbackReason.ShouldBe(StartGreetingFallbackReason.BudgetUsedUp);
        greeting.Tokens.ShouldBe(StartGreetingTokens.None);
        provider.Requests.ShouldBeEmpty();
        _usage.Added.ShouldBeEmpty();
    }

    [Test]
    public async Task Usage_already_stored_counts_against_the_budget()
    {
        _usage.StoredTokens = Budget;
        var provider = UseModel(GreetingScriptProvider.Says(Goodmorning));

        var greeting = await Service.ComposeAsync(English, null, CancellationToken.None);

        greeting!.FallbackReason.ShouldBe(StartGreetingFallbackReason.BudgetUsedUp);
        provider.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task Usage_that_cannot_be_stored_at_all_gives_the_template_with_the_reason_failed()
    {
        for (var failure = 0; failure < PipelineDefaults.FailedUsageWritesBeforeModelGateCloses; failure++)
        {
            _breaker.RecordFailedWrite(new DateOnly(2026, 12, 3), 1, 1);
        }

        _breaker.GateClosed.ShouldBeTrue();
        var provider = UseModel(GreetingScriptProvider.Says(Goodmorning));

        var greeting = await Service.ComposeAsync(English, null, CancellationToken.None);

        greeting!.FallbackReason.ShouldBe(StartGreetingFallbackReason.Failed);
        provider.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task After_the_limit_of_model_calls_of_the_day_the_full_greeting_is_a_template_with_the_reason_day_limit()
    {
        var provider = UseModel(HangingModel());
        for (var call = 0; call < StartGreetingDefaults.MaxModelCallsPerDay; call++)
        {
            await CancelledRequestAsync();
        }

        var greeting = await Service.ComposeAsync(English, null, CancellationToken.None);

        greeting!.Kind.ShouldBe(StartGreetingKind.Full);
        greeting.FallbackReason.ShouldBe(StartGreetingFallbackReason.DayLimit);
        provider.Requests.Count.ShouldBe(StartGreetingDefaults.MaxModelCallsPerDay);
    }

    [Test]
    public async Task A_request_that_is_cancelled_gives_the_claim_of_the_full_greeting_back()
    {
        UseModel(HangingModel());
        await CancelledRequestAsync();
        UseModel(GreetingScriptProvider.Says(Goodmorning));

        var greeting = await Service.ComposeAsync(English, null, CancellationToken.None);

        greeting!.Kind.ShouldBe(StartGreetingKind.Full);
        greeting.Source.ShouldBe(StartGreetingSource.Model);
    }

    [Test]
    public async Task A_request_that_is_cancelled_while_the_facts_are_read_gives_the_claim_back()
    {
        _mode = StartGreetingMode.TemplateOnly;
        using var source = new CancellationTokenSource();
        _notes.CountNotesAsync(Arg.Any<AssistantNoteQuery>(), Arg.Any<CancellationToken>()).Returns<Task<int>>(call =>
        {
            source.Cancel();
            call.Arg<CancellationToken>().ThrowIfCancellationRequested();
            return Task.FromResult(0);
        });

        await Should.ThrowAsync<OperationCanceledException>(Service.ComposeAsync(English, null, source.Token));
        _notes.CountNotesAsync(Arg.Any<AssistantNoteQuery>(), Arg.Any<CancellationToken>())
            .Returns(call => Task.FromResult(Count(call.Arg<AssistantNoteQuery>())));

        (await Service.ComposeAsync(English, null, CancellationToken.None))!.Kind.ShouldBe(StartGreetingKind.Full);
    }

    [Test]
    public async Task Facts_that_cannot_be_read_end_the_request_with_the_error_and_give_the_claim_back()
    {
        _mode = StartGreetingMode.TemplateOnly;
        _notes.CountNotesAsync(Arg.Any<AssistantNoteQuery>(), Arg.Any<CancellationToken>())
            .Returns<Task<int>>(_ => throw new InvalidOperationException(ExceptionMarker));

        await Should.ThrowAsync<InvalidOperationException>(Service.ComposeAsync(English, null, CancellationToken.None));
        _notes.CountNotesAsync(Arg.Any<AssistantNoteQuery>(), Arg.Any<CancellationToken>())
            .Returns(call => Task.FromResult(Count(call.Arg<AssistantNoteQuery>())));

        (await Service.ComposeAsync(English, null, CancellationToken.None))!.Kind.ShouldBe(StartGreetingKind.Full);
    }

    [Test]
    public async Task A_provider_that_throws_after_the_caller_went_away_ends_the_request_and_the_started_call_is_charged_once()
    {
        using var source = new CancellationTokenSource();
        var called = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        UseModel(new GreetingScriptProvider(async (_, token) =>
        {
            called.SetResult();
            try
            {
                await Task.Delay(Timeout.InfiniteTimeSpan, token);
            }
            catch (OperationCanceledException)
            {
                throw new HttpRequestException(ExceptionMarker);
            }

            return new LLMProviderResponse();
        }));

        var running = Service.ComposeAsync(English, null, source.Token);
        await called.Task;
        await source.CancelAsync();

        await Should.ThrowAsync<HttpRequestException>(running);
        _usage.Added.Count.ShouldBe(1);
    }

    [Test]
    public async Task A_call_that_runs_into_the_time_limit_gives_the_template_with_the_reason_timeout_and_is_charged_by_estimate()
    {
        var called = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        UseModel(new GreetingScriptProvider(async (_, token) =>
        {
            called.SetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
            return new LLMProviderResponse();
        }));

        var running = Service.ComposeAsync(English, null, CancellationToken.None);
        await called.Task;
        _time.Advance(TimeSpan.FromSeconds(StartGreetingDefaults.ModelTimeLimitSeconds));
        var greeting = await running;

        greeting!.Source.ShouldBe(StartGreetingSource.Template);
        greeting.FallbackReason.ShouldBe(StartGreetingFallbackReason.Timeout);
        greeting.Tokens.Input.ShouldBeGreaterThan(0);
        _usage.Added.Count.ShouldBe(1);
    }

    [Test]
    public async Task A_provider_that_throws_gives_the_template_with_the_reason_failed_and_the_text_of_the_exception_is_not_logged()
    {
        UseModel(new GreetingScriptProvider((_, _) => throw new HttpRequestException(ExceptionMarker)));

        var greeting = await Service.ComposeAsync(English, null, CancellationToken.None);

        greeting!.Source.ShouldBe(StartGreetingSource.Template);
        greeting.FallbackReason.ShouldBe(StartGreetingFallbackReason.Failed);
        _logs.AllText.ShouldAllBe(line => !line.Contains(ExceptionMarker, StringComparison.Ordinal));
        _logs.Messages.ShouldContain(line => line.Contains(nameof(HttpRequestException), StringComparison.Ordinal));
        _usage.Added.Count.ShouldBe(1);
    }

    [Test]
    public async Task A_provider_that_reports_failure_gives_the_reason_failed_and_the_call_is_charged()
    {
        UseModel(new GreetingScriptProvider((_, _) => Task.FromResult(new LLMProviderResponse { Success = false, Error = ExceptionMarker })));

        var greeting = await Service.ComposeAsync(English, null, CancellationToken.None);

        greeting!.FallbackReason.ShouldBe(StartGreetingFallbackReason.Failed);
        greeting.Tokens.Input.ShouldBeGreaterThan(0);
        _usage.Added.Count.ShouldBe(1);
    }

    [TestCase("")]
    [TestCase("   ")]
    public async Task An_empty_answer_gives_the_reason_failed(string content)
    {
        UseModel(GreetingScriptProvider.Says(content));

        (await Service.ComposeAsync(English, null, CancellationToken.None))!.FallbackReason.ShouldBe(StartGreetingFallbackReason.Failed);
    }

    [Test]
    public async Task A_model_that_only_reasoned_gives_the_reason_failed()
    {
        UseModel(new GreetingScriptProvider((_, _) => Task.FromResult(new LLMProviderResponse { ReasoningWithoutContent = true })));

        (await Service.ComposeAsync(English, null, CancellationToken.None))!.FallbackReason.ShouldBe(StartGreetingFallbackReason.Failed);
    }

    [TestCase("You have 99 new notes.")]
    [TestCase("Hello NAME-0003.")]
    [TestCase("Hello.\nTwo.\nThree.")]
    [TestCase("See https://example.org.")]
    public async Task An_answer_that_breaks_a_rule_gives_the_template_with_the_reason_rejected_and_is_charged(string content)
    {
        UseModel(GreetingScriptProvider.Says(content, ReportedInput, ReportedOutput));

        var greeting = await Service.ComposeAsync(English, null, CancellationToken.None);

        greeting!.Source.ShouldBe(StartGreetingSource.Template);
        greeting.Text.ShouldBeNull();
        greeting.FallbackReason.ShouldBe(StartGreetingFallbackReason.Rejected);
        greeting.Tokens.ShouldBe(new StartGreetingTokens(ReportedInput, ReportedOutput));
        _usage.Added.Count.ShouldBe(1);
    }

    [Test]
    public async Task An_answer_that_was_cut_at_the_output_limit_is_rejected()
    {
        UseModel(new GreetingScriptProvider((_, _) => Task.FromResult(new LLMProviderResponse { Content = "Good morning", OutputTruncated = true })));

        (await Service.ComposeAsync(English, null, CancellationToken.None))!.FallbackReason.ShouldBe(StartGreetingFallbackReason.Rejected);
    }

    [Test]
    public async Task A_caller_that_goes_away_ends_the_greeting_with_a_cancellation_and_the_started_call_is_charged()
    {
        using var source = new CancellationTokenSource();
        var called = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        UseModel(new GreetingScriptProvider(async (_, token) =>
        {
            called.SetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
            return new LLMProviderResponse();
        }));

        var running = Service.ComposeAsync(English, null, source.Token);
        await called.Task;
        await source.CancelAsync();

        await Should.ThrowAsync<OperationCanceledException>(running);
        _usage.Added.Count.ShouldBe(1);
    }

    [Test]
    public async Task The_request_carries_the_language_the_day_part_and_the_numbers_and_switches_thinking_off()
    {
        var provider = UseModel(GreetingScriptProvider.Says(Goodmorning));

        await Service.ComposeAsync("fr", null, CancellationToken.None);

        var sent = provider.Requests.Single();
        sent.Message.ShouldBe(string.Join(
            '\n',
            "language: French",
            "daypart: morning",
            "new_notes: 3",
            "open_notes: 12",
            "due_today: 5",
            "due_tomorrow: 6",
            "overdue: 4",
            "urgent: 2"));
        sent.SystemPrompt.ShouldBe(StartGreetingPrompt.SystemText);
        sent.ThinkingBudget.ShouldBe(0);
        sent.MaxTokens.ShouldBe(StartGreetingDefaults.MaxOutputTokens);
        sent.Stream.ShouldBeFalse();
        sent.HistoryCount.ShouldBe(0);
        sent.FunctionCount.ShouldBe(0);
    }

    [Test]
    public async Task The_hints_about_accounts_come_from_the_due_open_situations_only()
    {
        var now = _clock.UtcNow;
        _situations.Rows.AddRange(
        [
            Situation(OwnerNotificationKind.FetchFailing, now.AddHours(-1)),
            Situation(OwnerNotificationKind.FetchFailing, now.AddHours(1)),
            Situation(OwnerNotificationKind.SignInLost, now.AddMinutes(-5)),
            Situation(OwnerNotificationKind.DeadlineSoon, now.AddHours(-1)),
            Situation(OwnerNotificationKind.FetchFailing, now.AddHours(-1), resolved: true),
        ]);
        var provider = UseModel(GreetingScriptProvider.Says(Goodmorning));

        var greeting = await Service.ComposeAsync(English, null, CancellationToken.None);

        greeting!.Facts.FailingAccounts.ShouldBe(1);
        greeting.Facts.SignInLost.ShouldBeTrue();
        provider.Requests.Single().Message.ShouldContain("accounts_failing_to_fetch: 1");
        provider.Requests.Single().Message.ShouldContain("account_needs_new_sign_in: yes");
    }

    [Test]
    public async Task The_request_passes_the_masking_door_for_a_cloud_model_although_names_stand_in_the_dictionary()
    {
        var session = new PseudonymSession(PseudonymDictionary.Build(["Morning", "Urgent", "Hans Gruber", "Overdue"], [], []));
        var provider = GreetingScriptProvider.Says(Goodmorning);
        _resolver.ResolveAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<AssistantLlm?>(new AssistantLlm(new PseudonymizingLlmProvider(provider, session), session, ModelId)));

        var greeting = await Service.ComposeAsync(English, null, CancellationToken.None);

        greeting!.Source.ShouldBe(StartGreetingSource.Model);
        provider.Requests.Single().Message.ShouldNotContain("Gruber");
        provider.Requests.Single().Message.ShouldNotContain("NAME-");
    }

    [Test]
    public async Task The_log_names_kind_source_reason_and_counts_and_never_the_text()
    {
        UseModel(GreetingScriptProvider.Says(TextMarker + " " + Goodmorning, ReportedInput, ReportedOutput));

        await Service.ComposeAsync(English, null, CancellationToken.None);
        await Service.ComposeAsync(English, null, CancellationToken.None);

        _logs.AllText.ShouldAllBe(line => !line.Contains(TextMarker, StringComparison.Ordinal));
        _logs.Messages.Count(line => line.Contains("start greeting", StringComparison.Ordinal)).ShouldBe(2);
        _logs.Messages.ShouldContain(line => line.Contains("Full", StringComparison.Ordinal) && line.Contains("Model", StringComparison.Ordinal));
    }

    private static OwnerNotificationEvent Situation(OwnerNotificationKind kind, DateTime dueUtc, bool resolved = false) => new()
    {
        Id = Guid.NewGuid(), Kind = kind, SubjectKey = Guid.NewGuid().ToString("N"), ConditionSinceUtc = dueUtc, DueUtc = dueUtc,
        ResolvedUtc = resolved ? dueUtc : null,
    };

    private GreetingScriptProvider HangingModel() => new(async (_, token) =>
    {
        _called.TrySetResult();
        await Task.Delay(Timeout.InfiniteTimeSpan, token);
        return new LLMProviderResponse();
    });

    private async Task CancelledRequestAsync()
    {
        _called = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var source = new CancellationTokenSource();
        var running = Service.ComposeAsync(English, null, source.Token);
        await _called.Task;
        await source.CancelAsync();
        await Should.ThrowAsync<OperationCanceledException>(running);
    }

    private GreetingScriptProvider UseModel(GreetingScriptProvider provider)
    {
        _resolver.ResolveAsync(Arg.Any<CancellationToken>()).Returns(_ =>
        {
            _resolverCalls++;
            return Task.FromResult<AssistantLlm?>(new AssistantLlm(provider, new PassThroughPseudonymSession(), ModelId));
        });
        return provider;
    }

    private int Count(AssistantNoteQuery query)
    {
        lock (_queries)
        {
            _queries.Add(query);
        }

        var today = _clock.Today;
        if (_quiet)
        {
            return 0;
        }

        if (query.ReceivedSinceUtc is not null)
        {
            return FactsNew;
        }

        if (query.MinImportance is not null)
        {
            return FactsUrgent;
        }

        if (query.DeadlineFrom == today)
        {
            return FactsToday;
        }

        if (query.DeadlineFrom == today.AddDays(1))
        {
            return FactsTomorrow;
        }

        return query.DeadlineBefore == today ? FactsOverdue : FactsOpen;
    }

    private StartGreetingService Create() => new(
        _resolver,
        new StartGreetingFactsReader(_notes, new ListOpenOwnerNotificationsQueryHandler(_situations, _situations, _clock, Options.Create(new DeploymentOptions())), _clock),
        new StartGreetingFirstStepReader(
            _llmSettings, _sources, _channelSetup,
            new SetupPlaybookRunReader(_playbookRuns, PlaybookCatalogue, Options.Create(new MicrosoftSignInOptions()))),
        _ledger,
        _settings,
        _usage,
        _breaker,
        _clock,
        _time,
        new CapturingLogger<StartGreetingService>(_logs));
}
