// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Handlers;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The changes of the list of approved private destinations: only an address or a network in a private range is stored, never a
/// host name, a public address or an address that can never be approved; every change takes effect at once in the held list and
/// writes one row of the sign-in log (which notifies the owner); a refused change writes nothing; the local mode has no list.
/// </summary>
[TestFixture]
public class PrivateDestinationHandlerTests
{
    private const int ImapsPort = 993;
    private const int OllamaPort = 11434;
    private const string OwnLanAddress = "192.168.1.5";
    private const string OwnPublicAddress = "203.0.113.40";
    private const string MailName = "mail.office.example";

    private static readonly SignInDevice Device = new(DevicePlatform.Windows, DeviceBrowser.Edge, "203.0.113.7");
    private static readonly Guid SessionId = Guid.NewGuid();

    private InMemoryApprovedPrivateDestinationRepository _repository = null!;
    private InMemorySignInEventRepository _events = null!;
    private ApprovedPrivateDestinations _approvals = null!;
    private IDestinationNameLookup _lookup = null!;

    [SetUp]
    public void SetUp()
    {
        _repository = new InMemoryApprovedPrivateDestinationRepository();
        _events = new InMemorySignInEventRepository();
        _approvals = new ApprovedPrivateDestinations(new FixedLocalAddressSource(OwnLanAddress, OwnPublicAddress));
        _lookup = Substitute.For<IDestinationNameLookup>();
    }

    [Test]
    public async Task An_approved_address_is_stored_in_its_canonical_form_takes_effect_at_once_and_is_logged()
    {
        var result = await AddAsync("192.168.1.20", ImapsPort, "  Office mail server ");

        result.Outcome.ShouldBe(PrivateDestinationWriteOutcome.Saved);
        result.Entry.ShouldBe(new PrivateDestinationSummary(_repository.Rows.Single().Id, "192.168.1.20", ImapsPort, "Office mail server"));
        var row = _repository.Rows.Single();
        (row.Network, row.Port, row.Note).ShouldBe(("192.168.1.20/32", ImapsPort, "Office mail server"));
        _approvals.IsApproved(IPAddress.Parse("192.168.1.20"), ImapsPort).ShouldBeTrue();
        var logged = _events.Rows.ShouldHaveSingleItem();
        (logged.Kind, logged.Outcome, logged.Ip, logged.SessionId)
            .ShouldBe((SignInEventKind.PrivateDestinationsChanged, SignInEventOutcome.Succeeded, Device.Ip, SessionId));
        SecurityAlertTriggers.IsAlert(logged.Kind, logged.Outcome).ShouldBeTrue();
    }

    [Test]
    public async Task A_network_is_stored_with_its_host_bits_cleared_and_without_a_note()
    {
        var result = await AddAsync("192.168.1.77/24", null, "   ");

        result.Outcome.ShouldBe(PrivateDestinationWriteOutcome.Saved);
        result.Entry!.Network.ShouldBe("192.168.1.0/24");
        result.Entry.Note.ShouldBeNull();
        _repository.Rows.Single().Network.ShouldBe("192.168.1.0/24");
    }

    [TestCase("mail.office.example", PrivateDestinationWriteOutcome.NetworkNotValid)]
    [TestCase("localhost", PrivateDestinationWriteOutcome.NetworkNotValid)]
    [TestCase("", PrivateDestinationWriteOutcome.NetworkNotValid)]
    [TestCase("8.8.8.8", PrivateDestinationWriteOutcome.NetworkNotPrivate)]
    [TestCase("203.0.113.0/24", PrivateDestinationWriteOutcome.NetworkNotPrivate)]
    [TestCase("169.254.169.254", PrivateDestinationWriteOutcome.NetworkNeverApprovable)]
    [TestCase("::ffff:169.254.169.254", PrivateDestinationWriteOutcome.NetworkNeverApprovable)]
    [TestCase("fe80::a9fe:a9fe", PrivateDestinationWriteOutcome.NetworkNeverApprovable)]
    [TestCase("fd00:ec2::254", PrivateDestinationWriteOutcome.NetworkNeverApprovable)]
    [TestCase("100.100.100.200", PrivateDestinationWriteOutcome.NetworkNeverApprovable)]
    [TestCase("169.254.0.0/16", PrivateDestinationWriteOutcome.NetworkNeverApprovable)]
    [TestCase("0.0.0.0", PrivateDestinationWriteOutcome.NetworkNeverApprovable)]
    [TestCase("::", PrivateDestinationWriteOutcome.NetworkNeverApprovable)]
    [TestCase("224.0.0.1", PrivateDestinationWriteOutcome.NetworkNeverApprovable)]
    [TestCase("255.255.255.255", PrivateDestinationWriteOutcome.NetworkNeverApprovable)]
    [TestCase("0.0.0.0/0", PrivateDestinationWriteOutcome.NetworkNeverApprovable)]
    [TestCase("127.0.0.0/8", PrivateDestinationWriteOutcome.NetworkNeverApprovable)]
    public async Task A_host_name_a_public_address_and_an_address_that_can_never_be_approved_are_refused_and_nothing_is_written(
        string network, PrivateDestinationWriteOutcome expected)
    {
        var result = await AddAsync(network, ImapsPort, null);

        result.Outcome.ShouldBe(expected);
        result.Entry.ShouldBeNull();
        _repository.Rows.ShouldBeEmpty();
        _events.Rows.ShouldBeEmpty();
    }

    [TestCase("127.0.0.1")]
    [TestCase("::1")]
    [TestCase(OwnLanAddress)]
    [TestCase(OwnPublicAddress)]
    public async Task An_address_of_the_server_itself_is_refused_without_a_port_and_stored_with_one(string address)
    {
        (await AddAsync(address, null, "Ollama")).Outcome.ShouldBe(PrivateDestinationWriteOutcome.PortRequired);
        _repository.Rows.ShouldBeEmpty();

        (await AddAsync(address, OllamaPort, "Ollama")).Outcome.ShouldBe(PrivateDestinationWriteOutcome.Saved);

        _approvals.IsApproved(IPAddress.Parse(address), OllamaPort).ShouldBeTrue();
        _approvals.IsApproved(IPAddress.Parse(address), ImapsPort).ShouldBeFalse();
    }

    [TestCase(0)]
    [TestCase(-1)]
    [TestCase(65536)]
    public async Task A_port_outside_its_range_is_refused(int port) =>
        (await AddAsync("192.168.1.20", port, null)).Outcome.ShouldBe(PrivateDestinationWriteOutcome.PortNotValid);

    [Test]
    public async Task A_note_that_is_empty_once_cleaned_is_refused() =>
        (await AddAsync("192.168.1.20", null, "\u200B\u200B")).Outcome.ShouldBe(PrivateDestinationWriteOutcome.NoteNotValid);

    [Test]
    public async Task The_same_network_with_the_same_port_is_stored_once_and_with_another_port_again()
    {
        (await AddAsync("192.168.1.20", ImapsPort, null)).Outcome.ShouldBe(PrivateDestinationWriteOutcome.Saved);

        (await AddAsync("192.168.1.20/32", ImapsPort, "again")).Outcome.ShouldBe(PrivateDestinationWriteOutcome.NetworkTaken);
        (await AddAsync("::ffff:192.168.1.20", ImapsPort, "again")).Outcome.ShouldBe(PrivateDestinationWriteOutcome.NetworkTaken);
        (await AddAsync("192.168.1.20", null, null)).Outcome.ShouldBe(PrivateDestinationWriteOutcome.Saved);

        _repository.Rows.Count.ShouldBe(2);
        _events.Rows.Count.ShouldBe(2);
    }

    [Test]
    public async Task A_full_list_takes_no_further_entry()
    {
        for (var index = 0; index < PrivateDestinationLimits.MaxEntries; index++)
        {
            (await AddAsync($"10.0.0.{index + 1}", null, null)).Outcome.ShouldBe(PrivateDestinationWriteOutcome.Saved);
        }

        (await AddAsync("10.0.1.1", null, null)).Outcome.ShouldBe(PrivateDestinationWriteOutcome.LimitReached);

        _repository.Rows.Count.ShouldBe(PrivateDestinationLimits.MaxEntries);
        _events.Rows.Count.ShouldBe(PrivateDestinationLimits.MaxEntries);
    }

    [Test]
    public async Task A_change_of_port_and_note_takes_effect_at_once_and_is_logged()
    {
        var id = (await AddAsync("192.168.1.20", ImapsPort, "Mail")).Entry!.Id;
        _events.Rows.Clear();

        var result = await UpdateAsync(id, 143, "Mail, plain port");

        result.Outcome.ShouldBe(PrivateDestinationWriteOutcome.Saved);
        result.Entry.ShouldBe(new PrivateDestinationSummary(id, "192.168.1.20", 143, "Mail, plain port"));
        _approvals.IsApproved(IPAddress.Parse("192.168.1.20"), 143).ShouldBeTrue();
        _approvals.IsApproved(IPAddress.Parse("192.168.1.20"), ImapsPort).ShouldBeFalse();
        _events.Rows.ShouldHaveSingleItem().Kind.ShouldBe(SignInEventKind.PrivateDestinationsChanged);
    }

    [Test]
    public async Task A_change_follows_the_rules_of_a_new_entry()
    {
        var loopback = (await AddAsync("127.0.0.1", OllamaPort, null)).Entry!.Id;
        var first = (await AddAsync("192.168.1.20", ImapsPort, null)).Entry!.Id;
        (await AddAsync("192.168.1.20", 143, null)).Outcome.ShouldBe(PrivateDestinationWriteOutcome.Saved);
        _events.Rows.Clear();

        (await UpdateAsync(loopback, null, null)).Outcome.ShouldBe(PrivateDestinationWriteOutcome.PortRequired);
        (await UpdateAsync(first, 143, null)).Outcome.ShouldBe(PrivateDestinationWriteOutcome.NetworkTaken);
        (await UpdateAsync(first, 70000, null)).Outcome.ShouldBe(PrivateDestinationWriteOutcome.PortNotValid);
        (await UpdateAsync(Guid.NewGuid(), 143, null)).Outcome.ShouldBe(PrivateDestinationWriteOutcome.NotFound);

        _events.Rows.ShouldBeEmpty();
        _approvals.IsApproved(IPAddress.Loopback, OllamaPort).ShouldBeTrue();
    }

    [Test]
    public async Task A_removed_entry_stops_allowing_at_once_and_is_logged()
    {
        var id = (await AddAsync("192.168.1.0/24", null, null)).Entry!.Id;
        _events.Rows.Clear();

        var result = await DeleteAsync(id);

        result.Outcome.ShouldBe(PrivateDestinationWriteOutcome.Saved);
        _repository.Rows.ShouldBeEmpty();
        _approvals.IsApproved(IPAddress.Parse("192.168.1.20"), ImapsPort).ShouldBeFalse();
        var logged = _events.Rows.ShouldHaveSingleItem();
        (logged.Kind, logged.Outcome).ShouldBe((SignInEventKind.PrivateDestinationsChanged, SignInEventOutcome.Succeeded));
    }

    [Test]
    public async Task Removing_an_unknown_entry_changes_nothing_and_writes_no_log()
    {
        (await DeleteAsync(Guid.NewGuid())).Outcome.ShouldBe(PrivateDestinationWriteOutcome.NotFound);

        _events.Rows.ShouldBeEmpty();
    }

    [Test]
    public async Task A_held_list_that_fell_behind_the_stored_one_is_brought_back_by_the_next_change_even_a_refused_one()
    {
        var id = (await AddAsync("192.168.1.0/24", null, null)).Entry!.Id;
        _repository.Rows.Clear();
        _approvals.IsApproved(IPAddress.Parse("192.168.1.20"), ImapsPort).ShouldBeTrue();

        (await DeleteAsync(id)).Outcome.ShouldBe(PrivateDestinationWriteOutcome.NotFound);

        _approvals.IsApproved(IPAddress.Parse("192.168.1.20"), ImapsPort).ShouldBeFalse();
    }

    [Test]
    public async Task Changes_of_the_list_run_one_after_the_other()
    {
        var firstMayEnd = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        var secondStarted = false;

        var first = _approvals.ChangeAsync(() => firstMayEnd.Task, CancellationToken.None);
        var second = _approvals.ChangeAsync(
            () =>
            {
                secondStarted = true;
                return Task.FromResult(2);
            },
            CancellationToken.None);

        secondStarted.ShouldBeFalse();
        firstMayEnd.SetResult(1);
        (await first, await second).ShouldBe((1, 2));
        secondStarted.ShouldBeTrue();
    }

    [Test]
    public async Task In_the_local_mode_the_list_cannot_be_changed_and_nothing_is_looked_up()
    {
        var local = Options.Create(new DeploymentOptions());
        var add = new AddPrivateDestinationCommandHandler(_repository, _approvals, local, Recorder(), TimeProvider.System);
        var update = new UpdatePrivateDestinationCommandHandler(_repository, _approvals, local, Recorder(), TimeProvider.System);
        var delete = new DeletePrivateDestinationCommandHandler(_repository, _approvals, local, Recorder());
        var lookUp = new LookUpPrivateDestinationQueryHandler(_lookup, _approvals, local);

        (await add.Handle(new AddPrivateDestinationCommand(Input("192.168.1.20", null, null), Device, SessionId), CancellationToken.None))
            .Outcome.ShouldBe(PrivateDestinationWriteOutcome.NotAvailableInLocalMode);
        (await update.Handle(
                new UpdatePrivateDestinationCommand(Guid.NewGuid(), new PrivateDestinationChangeInput(), Device, SessionId), CancellationToken.None))
            .Outcome.ShouldBe(PrivateDestinationWriteOutcome.NotAvailableInLocalMode);
        (await delete.Handle(new DeletePrivateDestinationCommand(Guid.NewGuid(), Device, SessionId), CancellationToken.None))
            .Outcome.ShouldBe(PrivateDestinationWriteOutcome.NotAvailableInLocalMode);
        (await lookUp.Handle(new LookUpPrivateDestinationQuery(new PrivateDestinationLookupInput { Destination = MailName }), CancellationToken.None))
            .Outcome.ShouldBe(PrivateDestinationLookupOutcome.NotAvailableInLocalMode);

        _repository.Rows.ShouldBeEmpty();
        _events.Rows.ShouldBeEmpty();
        await _lookup.DidNotReceiveWithAnyArgs().LookUpAsync(default!, default);
    }

    [Test]
    public async Task A_host_name_is_looked_up_once_and_answered_as_its_addresses_and_nothing_is_stored()
    {
        IReadOnlyList<IPAddress> resolved =
        [
            IPAddress.Parse("192.168.1.20"), IPAddress.Parse("::ffff:192.168.1.20"), IPAddress.Parse(OwnLanAddress), IPAddress.Parse("203.0.113.9"),
            IPAddress.Parse("169.254.169.254"), IPAddress.Parse("fd00::20"), IPAddress.Loopback,
        ];
        _lookup.LookUpAsync(MailName, Arg.Any<CancellationToken>()).Returns(resolved);

        var result = await LookUpAsync($" {MailName} ");

        result.Outcome.ShouldBe(PrivateDestinationLookupOutcome.Listed);
        result.Candidates.ShouldBe(
        [
            new PrivateDestinationCandidate("192.168.1.20", PrivateDestinationClass.Approvable),
            new PrivateDestinationCandidate(OwnLanAddress, PrivateDestinationClass.ApprovableWithPort),
            new PrivateDestinationCandidate("203.0.113.9", PrivateDestinationClass.NotPrivate),
            new PrivateDestinationCandidate("169.254.169.254", PrivateDestinationClass.NeverApprovable),
            new PrivateDestinationCandidate("fd00::20", PrivateDestinationClass.Approvable),
            new PrivateDestinationCandidate("127.0.0.1", PrivateDestinationClass.ApprovableWithPort),
        ]);
        await _lookup.Received(1).LookUpAsync(MailName, Arg.Any<CancellationToken>());
        _repository.Rows.ShouldBeEmpty();
        _events.Rows.ShouldBeEmpty();
    }

    [TestCase("192.168.1.20", "192.168.1.20", PrivateDestinationClass.Approvable)]
    [TestCase("192.168.1.77/24", "192.168.1.0/24", PrivateDestinationClass.Approvable)]
    [TestCase("127.0.0.1", "127.0.0.1", PrivateDestinationClass.ApprovableWithPort)]
    [TestCase("8.8.8.8", "8.8.8.8", PrivateDestinationClass.NotPrivate)]
    [TestCase("169.254.169.254", "169.254.169.254", PrivateDestinationClass.NeverApprovable)]
    public async Task An_address_or_network_is_answered_as_it_would_be_stored_without_a_look_up(
        string text, string shown, PrivateDestinationClass state)
    {
        var result = await LookUpAsync(text);

        result.Candidates.ShouldBe([new PrivateDestinationCandidate(shown, state)]);
        await _lookup.DidNotReceiveWithAnyArgs().LookUpAsync(default!, default);
    }

    [TestCase("")]
    [TestCase("   ")]
    [TestCase("not a host")]
    [TestCase("http://mail.example.org/")]
    [TestCase("mail.example.org:993")]
    [TestCase("192.168.1.0/33")]
    public async Task A_text_that_is_no_address_network_or_host_name_is_refused_without_a_look_up(string text)
    {
        var result = await LookUpAsync(text);

        result.Outcome.ShouldBe(PrivateDestinationLookupOutcome.DestinationNotValid);
        result.Candidates.ShouldBeEmpty();
        await _lookup.DidNotReceiveWithAnyArgs().LookUpAsync(default!, default);
    }

    [Test]
    public async Task A_name_with_many_addresses_is_answered_up_to_the_limit_and_a_name_without_any_as_an_empty_list()
    {
        IReadOnlyList<IPAddress> many =
            [.. Enumerable.Range(1, PrivateDestinationLimits.MaxResolvedAddresses + 5).Select(index => IPAddress.Parse($"10.0.0.{index}"))];
        IReadOnlyList<IPAddress> none = [];
        _lookup.LookUpAsync(MailName, Arg.Any<CancellationToken>()).Returns(many);
        _lookup.LookUpAsync("unknown.example", Arg.Any<CancellationToken>()).Returns(none);

        (await LookUpAsync(MailName)).Candidates.Count.ShouldBe(PrivateDestinationLimits.MaxResolvedAddresses);
        var unknown = await LookUpAsync("unknown.example");

        unknown.Outcome.ShouldBe(PrivateDestinationLookupOutcome.Listed);
        unknown.Candidates.ShouldBeEmpty();
    }

    [Test]
    public async Task The_list_is_read_with_the_mode_the_lock_and_the_limit()
    {
        await AddAsync("192.168.1.20", ImapsPort, "Mail");
        await AddAsync("fd00::/64", null, null);
        var handler = new GetPrivateDestinationsQueryHandler(
            _repository, Internet(), Options.Create(new AdministrationOptions { ProviderSettingsLocked = true }));

        var summary = await handler.Handle(new GetPrivateDestinationsQuery(), CancellationToken.None);

        (summary.InternetMode, summary.Locked, summary.MaxEntries).ShouldBe((true, true, PrivateDestinationLimits.MaxEntries));
        summary.Entries.Select(entry => (entry.Network, entry.Port, entry.Note))
            .ShouldBe([("192.168.1.20", ImapsPort, "Mail"), ("fd00::/64", null, null)], ignoreOrder: true);
    }

    private Task<PrivateDestinationWriteResult> AddAsync(string network, int? port, string? note) =>
        new AddPrivateDestinationCommandHandler(_repository, _approvals, Internet(), Recorder(), TimeProvider.System)
            .Handle(new AddPrivateDestinationCommand(Input(network, port, note), Device, SessionId), CancellationToken.None);

    private Task<PrivateDestinationWriteResult> UpdateAsync(Guid id, int? port, string? note) =>
        new UpdatePrivateDestinationCommandHandler(_repository, _approvals, Internet(), Recorder(), TimeProvider.System)
            .Handle(
                new UpdatePrivateDestinationCommand(id, new PrivateDestinationChangeInput { Port = port, Note = note }, Device, SessionId),
                CancellationToken.None);

    private Task<PrivateDestinationWriteResult> DeleteAsync(Guid id) =>
        new DeletePrivateDestinationCommandHandler(_repository, _approvals, Internet(), Recorder())
            .Handle(new DeletePrivateDestinationCommand(id, Device, SessionId), CancellationToken.None);

    private Task<PrivateDestinationLookupResult> LookUpAsync(string text) =>
        new LookUpPrivateDestinationQueryHandler(_lookup, _approvals, Internet())
            .Handle(new LookUpPrivateDestinationQuery(new PrivateDestinationLookupInput { Destination = text }), CancellationToken.None);

    private SignInEventRecorder Recorder() => new(_events, TimeProvider.System, NullLogger<SignInEventRecorder>.Instance);

    private static PrivateDestinationInput Input(string network, int? port, string? note) =>
        new() { Network = network, Port = port, Note = note };

    private static IOptions<DeploymentOptions> Internet() => Options.Create(new DeploymentOptions { Mode = DeploymentMode.Internet });
}
