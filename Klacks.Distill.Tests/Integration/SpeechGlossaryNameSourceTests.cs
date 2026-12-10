// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Klacks.Distill.Tests.Infrastructure;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// The names the name list takes by itself for the AI correction come only from what may reach a model: the display names of accounts
/// in Distill mode and the most frequent recent senders of references that are not excluded from AI, not from a notify-only account and
/// not sent by a bot; the list is capped and ordered by frequency.
/// </summary>
[TestFixture]
public class SpeechGlossaryNameSourceTests
{
    private static readonly DateTime Now = new(2026, 12, 10, 9, 0, 0, DateTimeKind.Utc);

    private Guid _mailId;
    private Guid _quietId;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _mailId = Guid.NewGuid();
        _quietId = Guid.NewGuid();
        await using var context = TestDatabase.CreateContext();
        context.SourceAccounts.AddRange(
            new SourceAccount
            {
                Id = _mailId, Kind = SourceKind.Imap, AuthKind = SourceAuthKind.Password, DisplayName = "Arbeit", Host = "mail.example.org",
                Port = 993, UseSsl = true, UserName = "me@example.org", ProtectedSecret = "x", Folder = "INBOX", IsEnabled = true, CreatedUtc = Now,
            },
            new SourceAccount
            {
                Id = _quietId, Kind = SourceKind.Slack, AuthKind = SourceAuthKind.SlackUserToken, DisplayName = "Quiet Slack",
                Host = "example.slack.com", Port = 443, UseSsl = true, UserName = "me", ProtectedSecret = "x", IsEnabled = true, CreatedUtc = Now,
                ExternalTeamId = "T0QQQQ01", ExternalUserId = "U0QQQQ01", ProcessingMode = SourceProcessingMode.NotifyOnly,
            });
        await context.SaveChangesAsync();
    }

    [Test]
    public async Task Only_model_safe_names_are_read_the_most_frequent_first()
    {
        await SeedAsync(_mailId, "Berta Frequent", 3);
        await SeedAsync(_mailId, "Carl Once", 1);
        await SeedAsync(_mailId, "Excluded Erna", 5, excluded: true);
        await SeedAsync(_quietId, "Quiet Quentin", 5);
        await SeedAsync(_mailId, "Bot Bruno", 5, bot: true);
        await SeedAsync(_mailId, "Old Olga", 5, received: Now.AddDays(-40));

        var names = await ReadAsync(maxSenderNames: 10);

        names.ShouldBe(["Arbeit", "Berta Frequent", "Carl Once"]);
    }

    [Test]
    public async Task The_sender_names_are_capped()
    {
        await SeedAsync(_mailId, "Berta Frequent", 3);
        await SeedAsync(_mailId, "Carl Once", 1);

        (await ReadAsync(maxSenderNames: 1)).ShouldBe(["Arbeit", "Berta Frequent"]);
    }

    private static async Task<IReadOnlyList<string>> ReadAsync(int maxSenderNames)
    {
        await using var context = TestDatabase.CreateContext();
        return await new SpeechGlossaryNameSource(context, new ManualTimeProvider(new DateTimeOffset(Now, TimeSpan.Zero)))
            .ListLocalModelNamesAsync(maxSenderNames, CancellationToken.None);
    }

    private static async Task SeedAsync(
        Guid accountId, string sender, int count, bool excluded = false, bool bot = false, DateTime? received = null)
    {
        await using var context = TestDatabase.CreateContext();
        for (var index = 0; index < count; index++)
        {
            context.MessageRefs.Add(new MessageRef
            {
                Id = Guid.NewGuid(), SourceAccountId = accountId, ExternalId = Guid.NewGuid().ToString("N"), Platform = MessagePlatform.Mail,
                SenderName = sender, SenderAddress = "sender@example.org", Subject = "Subject", ReceivedUtc = received ?? Now.AddDays(-1),
                State = ProcessingState.Distilled, CreatedUtc = Now, ExcludedFromAi = excluded, SenderIsBot = bot,
            });
        }

        await context.SaveChangesAsync();
    }
}
