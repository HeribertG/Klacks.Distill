// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Assistant.Resources;
using Klacks.Distill.Api.Application.Assistant.Skills;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;
using NSubstitute;
using Shouldly;
using static Klacks.Distill.Tests.Application.AssistantSkillTestSupport;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The get_channel_setup skill reports the guide's state, every kind with its availability and the owner's choices, the open kinds and
/// the services that come by mail through the overview query only; its result carries no account name, host, user name or secret,
/// and the skill is read-only, hidden from MCP and takes no parameter.
/// </summary>
[TestFixture]
public class GetChannelSetupSkillTests
{
    private static readonly string[] ForbiddenJsonNames = ["displayName", "host", "userName", "secret"];

    private IRequestHandler<GetChannelSetupQuery, ChannelSetupOverview> _overview = null!;

    [SetUp]
    public void SetUp()
    {
        _overview = Substitute.For<IRequestHandler<GetChannelSetupQuery, ChannelSetupOverview>>();
    }

    [Test]
    public async Task The_skill_reports_state_kinds_and_open_kinds_without_names_hosts_or_secrets()
    {
        _overview.Handle(Arg.Any<GetChannelSetupQuery>(), Arg.Any<CancellationToken>()).Returns(new ChannelSetupOverview(
            ChannelSetupState.Guiding,
            true,
            true,
            [
                new ChannelSetupEntry(
                    SourceKind.Imap, "account-kind.imap", "channel-setup.need.imap", "channel-setup.help.imap", true, null,
                    "channel-setup.limit.microsoft-missing", 2, true, false, true),
                new ChannelSetupEntry(
                    SourceKind.Telegram, "account-kind.telegram", "channel-setup.need.telegram", "channel-setup.help.telegram", true, null,
                    null, 0, true, false, false),
            ],
            [SourceKind.Telegram],
            ["GitHub"]));

        var result = await new GetChannelSetupSkill(_overview).ExecuteAsync(Call(), CancellationToken.None);

        result.Success.ShouldBeTrue();
        result.IsDistillAuthored.ShouldBeTrue();
        result.ContainsExternalContent.ShouldBeFalse();
        var data = result.Data.ShouldBeOfType<AssistantChannelSetupResult>();
        data.State.ShouldBe(ChannelSetupState.Guiding);
        data.AiReady.ShouldBeTrue();
        data.Open.ShouldBe([SourceKind.Telegram]);
        data.MailRouteServices.ShouldBe(["GitHub"]);
        data.Kinds.ShouldBe(
            [
                new AssistantChannelItem(SourceKind.Imap, true, null, true, true, false, true),
                new AssistantChannelItem(SourceKind.Telegram, true, null, false, true, false, false),
            ]);
        var names = MemberNames(result);
        names.ShouldBe(
            [
                "State", "AiReady", "Kinds", "Kind", "Available", "Reason", "Connected", "Chosen", "Skipped", "Done", "Open",
                "MailRouteServices",
            ],
            ignoreOrder: true);
        names.ShouldNotContain(name => ForbiddenMemberNames.Contains(name)
            || ForbiddenJsonNames.Any(forbidden => string.Equals(forbidden, name, StringComparison.OrdinalIgnoreCase)));
    }

    [Test]
    public void The_skill_is_read_only_hidden_from_mcp_and_takes_no_parameter()
    {
        var skill = new GetChannelSetupSkill(_overview);

        skill.IsReadOnly.ShouldBeTrue();
        skill.McpExposure.ShouldBe(McpExposure.Hidden);
        skill.Parameters.ShouldBeEmpty();
        skill.Name.ShouldBe("get_channel_setup");
    }
}
