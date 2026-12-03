// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Mcp;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Klacks.Distill.Tests.Api;
using Microsoft.EntityFrameworkCore;
using Microsoft.Net.Http.Headers;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// The exclusion rules over the real application, its database and the SDK client, with an unmasked token so an absence is never a
/// masking artefact: a note excluded from AI and the notes, failed and bulk messages of a notify-only account never appear in
/// <c>list_notes</c>, <c>search_notes</c>, <c>count_notes</c>, <c>get_note</c>, <c>list_failed_messages</c> or
/// <c>list_bulk_messages</c>, while one visible message of each kind does; <c>get_note</c> answers an excluded id, a notify-only id and an
/// unknown id identically; <c>list_accounts</c> leaves out the notify-only account and lists the mail account. Of the eleven tools, the
/// six that carry text from outside answer in the untrusted frame and the five others do not.
/// </summary>
[TestFixture]
public class McpAiEligibleTests
{
    private const string TokensSettingsPath = "/api/mcp/settings";
    private const string EndpointUrl = "http://localhost/mcp";
    private const string ModernProtocolVersion = "2026-07-28";
    private const string SearchWord = "Zephyr";
    private const string VisibleTopic = "Zephyr visible";
    private const string ExcludedTopic = "Zephyr excluded";
    private const string QuietTopic = "Zephyr quiet";
    private const string VisibleFailed = "Failed visible";
    private const string ExcludedFailed = "Failed excluded";
    private const string QuietFailed = "Failed quiet";
    private const string VisibleBulk = "Bulk visible";
    private const string ExcludedBulk = "Bulk excluded";
    private const string QuietBulk = "Bulk quiet";
    private const string MailAccountName = "Mailbox eligible";
    private const string QuietAccountName = "Slack notify only";
    private const string KnowledgeTopic = "external_ai_tools";
    private const int NoteLifetimeDays = 90;
    private const int ImapPort = 993;
    private const int HttpsPort = 443;
    private const int Attempts = 3;

    private static readonly string[] FramedTools =
    [
        AssistantSkillNames.ListNotes, AssistantSkillNames.SearchNotes, AssistantSkillNames.GetNote, AssistantSkillNames.ListAccounts,
        AssistantSkillNames.ListFailedMessages, AssistantSkillNames.ListBulkMessages,
    ];

    private static readonly string[] UnframedTools =
    [
        AssistantSkillNames.CountNotes, AssistantSkillNames.GetPipelineStatus, AssistantSkillNames.GetTokenBudget,
        AssistantSkillNames.ExplainDistill, AssistantSkillNames.GetAssistantState,
    ];

    private DistillApiFactory _factory = null!;
    private HttpClient _owner = null!;
    private string _plainKey = null!;
    private Guid _visibleId;
    private Guid _excludedId;
    private Guid _quietId;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        await TestDatabase.ResetAsync();
        _factory = new DistillApiFactory();
        _owner = await _factory.CreateSignedInClientAsync();
        (await _owner.PutAsJsonAsync(TokensSettingsPath, new { enabled = true })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        _plainKey = await StoreUnmaskedTokenAsync();
        await SeedAsync();
    }

    [OneTimeTearDown]
    public void OneTimeTearDown()
    {
        _owner.Dispose();
        _factory.Dispose();
    }

    [Test]
    public async Task The_note_tools_show_the_visible_note_and_never_the_excluded_or_the_notify_only_one()
    {
        await using var client = await ConnectAsync();

        var listed = await CallAsync(client, AssistantSkillNames.ListNotes);
        var searched = await CallAsync(client, AssistantSkillNames.SearchNotes, (AssistantSkillParameterNames.Words, SearchWord));
        var counted = await CallAsync(client, AssistantSkillNames.CountNotes);
        var found = await CallAsync(client, AssistantSkillNames.GetNote, (AssistantSkillParameterNames.Id, _visibleId.ToString()));

        foreach (var text in new[] { listed, searched, found })
        {
            text.ShouldContain(VisibleTopic);
            text.ShouldNotContain(ExcludedTopic);
            text.ShouldNotContain(QuietTopic);
        }

        JsonDocument.Parse(counted).RootElement.GetProperty("total").GetInt32().ShouldBe(1);
    }

    [Test]
    public async Task The_failed_and_bulk_lists_show_the_visible_message_and_never_the_excluded_or_the_notify_only_one()
    {
        await using var client = await ConnectAsync();

        var failed = await CallAsync(client, AssistantSkillNames.ListFailedMessages);
        var bulk = await CallAsync(client, AssistantSkillNames.ListBulkMessages);

        failed.ShouldContain(VisibleFailed);
        failed.ShouldNotContain(ExcludedFailed);
        failed.ShouldNotContain(QuietFailed);
        bulk.ShouldContain(VisibleBulk);
        bulk.ShouldNotContain(ExcludedBulk);
        bulk.ShouldNotContain(QuietBulk);
    }

    [Test]
    public async Task Get_note_answers_an_excluded_a_notify_only_and_an_unknown_id_identically()
    {
        await using var client = await ConnectAsync();

        var answers = new List<(bool? IsError, string Text)>();
        foreach (var id in new[] { _excludedId, _quietId, Guid.NewGuid() })
        {
            var result = await client.CallToolAsync(
                AssistantSkillNames.GetNote, new Dictionary<string, object?> { [AssistantSkillParameterNames.Id] = id.ToString() });
            answers.Add((result.IsError, TextOf(result)));
        }

        answers[0].IsError.ShouldBe(true);
        answers.Distinct().Count().ShouldBe(1);
        answers[0].Text.ShouldNotContain(_excludedId.ToString());
    }

    [Test]
    public async Task List_accounts_over_mcp_leaves_out_the_notify_only_account()
    {
        await using var client = await ConnectAsync();

        var accounts = await CallAsync(client, AssistantSkillNames.ListAccounts);

        accounts.ShouldContain(MailAccountName);
        accounts.ShouldNotContain(QuietAccountName);
        JsonDocument.Parse(accounts).RootElement.GetProperty(McpUntrustedFrame.DataKey).GetProperty("count").GetInt32().ShouldBe(1);
    }

    [Test]
    public async Task The_six_tools_with_outside_text_answer_in_the_untrusted_frame_and_the_five_others_do_not()
    {
        await using var client = await ConnectAsync();
        var tools = (await client.ListToolsAsync()).Select(tool => tool.Name).ToList();

        tools.ShouldBe([.. FramedTools, .. UnframedTools], ignoreOrder: true);
        foreach (var name in tools)
        {
            var root = JsonDocument.Parse(await CallAsync(client, name, ArgumentsFor(name))).RootElement;
            var framed = root.ValueKind == JsonValueKind.Object
                && root.TryGetProperty(McpUntrustedFrame.FlagKey, out var flag) && flag.GetBoolean()
                && root.GetProperty(McpUntrustedFrame.NoticeKey).GetString() == ToolResultMarkers.UntrustedContentNotice;

            framed.ShouldBe(FramedTools.Contains(name), name);
        }
    }

    private (string Name, string Value)[] ArgumentsFor(string tool) => tool switch
    {
        AssistantSkillNames.SearchNotes => [(AssistantSkillParameterNames.Words, SearchWord)],
        AssistantSkillNames.GetNote => [(AssistantSkillParameterNames.Id, _visibleId.ToString())],
        AssistantSkillNames.ExplainDistill => [(AssistantSkillParameterNames.Topic, KnowledgeTopic)],
        _ => [],
    };

    private static async Task<string> CallAsync(McpClient client, string tool, params (string Name, string Value)[] arguments)
    {
        var result = await client.CallToolAsync(tool, arguments.ToDictionary(pair => pair.Name, pair => (object?)pair.Value));
        var text = TextOf(result);
        result.IsError.ShouldNotBe(true, $"{tool}: {text}");
        return text;
    }

    private static string TextOf(CallToolResult result) => result.Content.OfType<TextContentBlock>().Single().Text;

    private async Task<McpClient> ConnectAsync()
    {
        var transport = new HttpClientTransport(
            new HttpClientTransportOptions
            {
                Endpoint = new Uri(EndpointUrl),
                TransportMode = HttpTransportMode.StreamableHttp,
                AdditionalHeaders = new Dictionary<string, string> { [HeaderNames.Authorization] = $"Bearer {_plainKey}" },
            },
            _factory.CreateClient(),
            ownsHttpClient: true);
        return await McpClient.CreateAsync(transport, new McpClientOptions { ProtocolVersion = ModernProtocolVersion });
    }

    private static async Task<string> StoreUnmaskedTokenAsync()
    {
        var generated = McpTokenGenerator.Generate();
        var now = DateTime.UtcNow;
        await using var context = TestDatabase.CreateContext();
        var token = new McpAccessToken
        {
            Id = Guid.NewGuid(), OwnerId = SingleRowIds.OwnerAccount, Label = "eligibility test", TokenHash = generated.Hash,
            DisplaySuffix = generated.DisplaySuffix, Kind = McpTokenKind.Personal, AccessMode = McpAccessMode.Read,
            Masking = McpMasking.Unmasked, CreatedUtc = now, ExpiresUtc = now.AddDays(McpDefaults.PersonalTokenLifetimeDays),
        };
        (await new McpTokenRepository(context).AddWithinLimitAsync(token, McpDefaults.MaxActiveTokens, now, CancellationToken.None))
            .ShouldBeTrue();
        return generated.PlainKey;
    }

    private async Task SeedAsync()
    {
        var received = DateTime.UtcNow.AddHours(-1);
        var mailId = Guid.NewGuid();
        var quietAccountId = Guid.NewGuid();
        await using (var context = TestDatabase.CreateContext())
        {
            context.SourceAccounts.AddRange(MailAccount(mailId, received), QuietSlackAccount(quietAccountId, received));
            await context.SaveChangesAsync();
        }

        _visibleId = await SeedNoteAsync(mailId, VisibleTopic, excludedFromAi: false, received);
        _excludedId = await SeedNoteAsync(mailId, ExcludedTopic, excludedFromAi: true, received);
        _quietId = await SeedNoteAsync(quietAccountId, QuietTopic, excludedFromAi: false, received);
        await SeedStateAsync(mailId, ProcessingState.Failed, VisibleFailed, excludedFromAi: false, received);
        await SeedStateAsync(mailId, ProcessingState.Failed, ExcludedFailed, excludedFromAi: true, received);
        await SeedStateAsync(quietAccountId, ProcessingState.Failed, QuietFailed, excludedFromAi: false, received);
        await SeedStateAsync(mailId, ProcessingState.Bulk, VisibleBulk, excludedFromAi: false, received);
        await SeedStateAsync(mailId, ProcessingState.Bulk, ExcludedBulk, excludedFromAi: true, received);
        await SeedStateAsync(quietAccountId, ProcessingState.Bulk, QuietBulk, excludedFromAi: false, received);
    }

    private static async Task<Guid> SeedNoteAsync(Guid accountId, string topic, bool excludedFromAi, DateTime received)
    {
        var reference = NewRef(accountId, topic, ProcessingState.Distilled, excludedFromAi, received);
        var note = new MessageNote
        {
            Id = Guid.NewGuid(), MessageRefId = reference.Id, Topic = topic, Gist = "Gist", Importance = 3, Kind = NoteKind.Notification,
            Reason = "Reason", Language = "en", CreatedUtc = received, ExpiresUtc = received.AddDays(NoteLifetimeDays),
        };
        await using var context = TestDatabase.CreateContext();
        context.MessageRefs.Add(reference);
        context.MessageNotes.Add(note);
        await context.SaveChangesAsync();
        return reference.Id;
    }

    private static async Task SeedStateAsync(Guid accountId, ProcessingState state, string subject, bool excludedFromAi, DateTime received)
    {
        var reference = NewRef(accountId, subject, state, excludedFromAi, received);
        reference.Attempts = Attempts;
        await using var context = TestDatabase.CreateContext();
        context.MessageRefs.Add(reference);
        await context.SaveChangesAsync();
    }

    private static MessageRef NewRef(Guid accountId, string subject, ProcessingState state, bool excludedFromAi, DateTime received) => new()
    {
        Id = Guid.NewGuid(), SourceAccountId = accountId, ExternalId = Guid.NewGuid().ToString("N"), Platform = MessagePlatform.Mail,
        SenderName = "Anna", SenderAddress = "anna@example.org", Subject = subject, ReceivedUtc = received, State = state,
        CreatedUtc = received, ExcludedFromAi = excludedFromAi,
    };

    private static SourceAccount MailAccount(Guid id, DateTime created) => new()
    {
        Id = id, Kind = SourceKind.Imap, AuthKind = SourceAuthKind.Password, DisplayName = MailAccountName, Host = "mail.example.org",
        Port = ImapPort, UseSsl = true, UserName = "owner", ProtectedSecret = "x", Folder = "INBOX", IsEnabled = true, CreatedUtc = created,
    };

    private static SourceAccount QuietSlackAccount(Guid id, DateTime created) => new()
    {
        Id = id, Kind = SourceKind.Slack, AuthKind = SourceAuthKind.SlackUserToken, DisplayName = QuietAccountName,
        Host = "example.slack.com", Port = HttpsPort, UseSsl = true, UserName = "berta", ProtectedSecret = "x", IsEnabled = true,
        CreatedUtc = created, ExternalTeamId = "T0QUIET1", ExternalUserId = "U0QUIET1", ProcessingMode = SourceProcessingMode.NotifyOnly,
    };
}
