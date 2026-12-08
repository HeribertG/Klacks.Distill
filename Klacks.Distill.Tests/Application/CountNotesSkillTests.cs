// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Assistant.Resources;
using Klacks.Distill.Api.Application.Assistant.Skills;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Time;
using Klacks.Distill.Tests.Infrastructure;
using Microsoft.Extensions.Options;
using NSubstitute;
using Shouldly;
using static Klacks.Distill.Tests.Application.AssistantSkillTestSupport;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The count_notes skill: numbers only, no external content; the filters of a note list with all states as the default; the days of
/// received_on, received_since and received_before are days of the installation time zone (proven with the real clock in a zone one
/// hour ahead of UTC in winter and two in summer, across both clock changes); a value that does not fit gives a code.
/// </summary>
[TestFixture]
public class CountNotesSkillTests
{
    private const string CentralEuropeanZone = "Europe/Zurich";

    private IAssistantReadRepository _repository = null!;
    private AssistantNoteQuery? _seen;

    [SetUp]
    public void SetUp()
    {
        _seen = null;
        _repository = Substitute.For<IAssistantReadRepository>();
        _repository.CountNotesByStateAsync(Arg.Do<AssistantNoteQuery>(query => _seen = query), Arg.Any<CancellationToken>())
            .Returns(new AssistantNoteCounts(4, 2, 7));
    }

    [Test]
    public async Task Without_a_state_the_total_is_open_and_done_because_done_holds_the_stepped_back_notes()
    {
        var result = await Skill().ExecuteAsync(Call(), CancellationToken.None);

        result.Success.ShouldBeTrue();
        var counts = result.Data.ShouldBeOfType<AssistantNoteCountResult>();
        counts.Total.ShouldBe(11);
        counts.ByState.ShouldBe(new AssistantNoteCounts(4, 2, 7));
        _seen.ShouldNotBeNull().State.ShouldBe(NoteStateFilter.All);
    }

    [TestCase("open", 4)]
    [TestCase("stepped_back", 2)]
    [TestCase("done", 7)]
    [TestCase("all", 11)]
    public async Task With_a_state_the_total_is_that_state(string state, int total)
    {
        var result = await Skill().ExecuteAsync(Call(("state", state)), CancellationToken.None);

        result.Data.ShouldBeOfType<AssistantNoteCountResult>().Total.ShouldBe(total);
    }

    [Test]
    public async Task Count_notes_has_no_external_content()
    {
        var result = await Skill().ExecuteAsync(Call(), CancellationToken.None);

        result.ContainsExternalContent.ShouldBeFalse();
        result.IsDistillAuthored.ShouldBeFalse();
        MemberNames(result).ShouldBe(["Total", "ByState", "Open", "SteppedBack", "Done"], ignoreOrder: true);
    }

    [Test]
    public async Task The_other_filters_reach_the_repository()
    {
        var accountId = Guid.NewGuid();

        await Skill().ExecuteAsync(
            Call(("kind", "request"), ("min_importance", 4L), ("account_id", accountId.ToString()), ("has_deadline", true)),
            CancellationToken.None);

        _seen.ShouldNotBeNull();
        _seen.Kind.ShouldBe(NoteKind.Request);
        _seen.MinImportance.ShouldBe(4);
        _seen.AccountId.ShouldBe(accountId);
        _seen.HasDeadline.ShouldBe(true);
    }

    [Test]
    public async Task Received_on_today_is_the_local_day_so_a_message_at_23_30_utc_the_day_before_counts()
    {
        await Skill(Zurich()).ExecuteAsync(Call(("received_on", "2026-12-02")), CancellationToken.None);

        _seen.ShouldNotBeNull();
        _seen.ReceivedSinceUtc.ShouldBe(new DateTime(2026, 12, 1, 23, 0, 0, DateTimeKind.Utc));
        _seen.ReceivedBeforeUtc.ShouldBe(new DateTime(2026, 12, 2, 23, 0, 0, DateTimeKind.Utc));
        _seen.ReceivedSinceUtc!.Value.Kind.ShouldBe(DateTimeKind.Utc);
        var lateEvening = new DateTime(2026, 12, 1, 23, 30, 0, DateTimeKind.Utc);
        (lateEvening >= _seen.ReceivedSinceUtc && lateEvening < _seen.ReceivedBeforeUtc).ShouldBeTrue();
    }

    [Test]
    public async Task The_day_of_the_spring_clock_change_has_23_hours()
    {
        await Skill(Zurich()).ExecuteAsync(Call(("received_on", "2026-03-29")), CancellationToken.None);

        _seen.ShouldNotBeNull();
        _seen.ReceivedSinceUtc.ShouldBe(new DateTime(2026, 3, 28, 23, 0, 0, DateTimeKind.Utc));
        _seen.ReceivedBeforeUtc.ShouldBe(new DateTime(2026, 3, 29, 22, 0, 0, DateTimeKind.Utc));
    }

    [Test]
    public async Task The_day_of_the_autumn_clock_change_has_25_hours()
    {
        await Skill(Zurich()).ExecuteAsync(Call(("received_on", "2026-10-25")), CancellationToken.None);

        _seen.ShouldNotBeNull();
        _seen.ReceivedSinceUtc.ShouldBe(new DateTime(2026, 10, 24, 22, 0, 0, DateTimeKind.Utc));
        _seen.ReceivedBeforeUtc.ShouldBe(new DateTime(2026, 10, 25, 23, 0, 0, DateTimeKind.Utc));
    }

    [Test]
    public async Task Received_since_and_before_are_local_days_and_narrow_received_on()
    {
        await Skill(Zurich()).ExecuteAsync(
            Call(("received_since", "2026-07-01"), ("received_before", "2026-07-03")), CancellationToken.None);

        _seen.ShouldNotBeNull();
        _seen.ReceivedSinceUtc.ShouldBe(new DateTime(2026, 6, 30, 22, 0, 0, DateTimeKind.Utc));
        _seen.ReceivedBeforeUtc.ShouldBe(new DateTime(2026, 7, 2, 22, 0, 0, DateTimeKind.Utc));

        await Skill(Zurich()).ExecuteAsync(
            Call(("received_on", "2026-07-02"), ("received_since", "2026-07-01"), ("received_before", "2026-07-10")), CancellationToken.None);

        _seen.ReceivedSinceUtc.ShouldBe(new DateTime(2026, 7, 1, 22, 0, 0, DateTimeKind.Utc));
        _seen.ReceivedBeforeUtc.ShouldBe(new DateTime(2026, 7, 2, 22, 0, 0, DateTimeKind.Utc));
    }

    [TestCase("received_on", "02.12.2026", AssistantSkillErrors.InvalidParameter)]
    [TestCase("received_on", "9999-12-31", AssistantSkillErrors.InvalidParameter)]
    [TestCase("received_since", "9999-12-31", AssistantSkillErrors.InvalidParameter)]
    [TestCase("received_before", "0001-01-01", AssistantSkillErrors.InvalidParameter)]
    [TestCase("state", "everything", AssistantSkillErrors.InvalidParameter)]
    [TestCase("account_id", "not-a-guid", AssistantSkillErrors.InvalidId)]
    public async Task A_value_that_does_not_fit_gives_a_code_and_never_reaches_the_repository(string name, string value, string code)
    {
        var result = await Skill().ExecuteAsync(Call((name, value)), CancellationToken.None);

        result.Success.ShouldBeFalse();
        result.ErrorCode.ShouldBe(code);
        await _repository.DidNotReceiveWithAnyArgs().CountNotesByStateAsync(default!, default);
    }

    [Test]
    public void It_is_read_only_and_declares_the_filters_without_sort_and_take()
    {
        var skill = Skill();

        skill.IsReadOnly.ShouldBeTrue();
        skill.Name.ShouldBe(AssistantSkillNames.CountNotes);
        skill.Parameters.Select(parameter => parameter.Name).ShouldBe(
            ["state", "min_importance", "kind", "account_id", "has_deadline", "received_on", "received_since", "received_before"]);
        skill.Parameters.ShouldAllBe(parameter => !parameter.Required);
    }

    private CountNotesSkill Skill(IDistillClock? clock = null) =>
        new(_repository, clock ?? new Integration.FixedClock(new DateTime(2026, 12, 2, 9, 0, 0, DateTimeKind.Utc)));

    private static DistillClock Zurich() => new(
        new ManualTimeProvider(new DateTimeOffset(2026, 12, 2, 9, 0, 0, TimeSpan.Zero)),
        Options.Create(new DistillOptions { TimeZoneId = CentralEuropeanZone }));
}
