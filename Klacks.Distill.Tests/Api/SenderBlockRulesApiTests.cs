// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Presentation.Constants;
using Klacks.Distill.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// The sender block routes on the real server: a rule is made from a mail note (the sender comes from the stored reference, in lower
/// case, the whole domain only when asked), listed with its hit counter, its subject phrase changed and removed; a chat note, a forged
/// sender and a twin rule are refused with the field key and nothing of the body or the sender repeated; a full list is a 409, an
/// unknown note or rule a 404, a body over the limit a 413; the routes need the session and a write the guard header. The note list
/// says which notes come from a mailbox.
/// </summary>
[TestFixture]
public class SenderBlockRulesApiTests
{
    private const string RulesPath = "/api/sender-block-rules";
    private const string NotesPath = "/api/notes";
    private const string ErrorsProperty = "errors";
    private const string Marker = "block-marker-4b7e";
    private const string JobsAddress = "Jobs-Listings@LinkedIn.com";

    private static readonly DateTime Now = DateTime.UtcNow;

    private DistillApiFactory _factory = null!;
    private HttpClient _client = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        await TestDatabase.ResetAsync();
        _factory = DistillApiFactory.StartOnKestrel();
        _client = await _factory.CreateSignedInClientAsync();
    }

    [OneTimeTearDown]
    public void OneTimeTearDown()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [SetUp]
    public Task SetUp() => TestDatabase.ResetAsync();

    [Test]
    public async Task A_rule_made_from_a_mail_note_is_listed_changed_and_removed()
    {
        var note = await AddNoteAsync(SourceKind.Imap, JobsAddress);

        var response = await _client.PostAsJsonAsync(RulesPath, new { messageRefId = note, subjectPhrase = "  Job‮angebot " });

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var created = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        created.GetProperty("sender").GetString().ShouldBe("jobs-listings@linkedin.com");
        created.GetProperty("scope").GetString().ShouldBe("Address");
        created.GetProperty("channel").GetString().ShouldBe("Mail");
        created.GetProperty("subjectPhrase").GetString().ShouldBe("Jobangebot");
        created.GetProperty("hitCount").GetInt32().ShouldBe(0);
        var id = created.GetProperty("id").GetGuid();
        (await ListAsync()).Single().GetProperty("id").GetGuid().ShouldBe(id);

        (await _client.PutAsJsonAsync($"{RulesPath}/{id}", new { subjectPhrase = "  " })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await ListAsync()).Single().GetProperty("subjectPhrase").ValueKind.ShouldBe(JsonValueKind.Null);

        (await _client.DeleteAsync($"{RulesPath}/{id}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await ListAsync()).ShouldBeEmpty();
    }

    [Test]
    public async Task The_whole_domain_is_taken_only_when_asked()
    {
        var note = await AddNoteAsync(SourceKind.Imap, "Offers@Shop.Example.org");

        var response = await _client.PostAsJsonAsync(RulesPath, new { messageRefId = note, wholeDomain = true });

        var created = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        created.GetProperty("sender").GetString().ShouldBe("shop.example.org");
        created.GetProperty("scope").GetString().ShouldBe("Domain");
    }

    [Test]
    public async Task A_chat_note_a_forged_sender_an_address_without_domain_and_a_twin_rule_are_refused_without_repeating_anything()
    {
        await ShouldBeRefusedWithAsync(
            await PostAsync(await AddNoteAsync(SourceKind.Slack, $"{Marker}@example.org")), "MessageRefId");
        await ShouldBeRefusedWithAsync(
            await PostAsync(await AddNoteAsync(SourceKind.Imap, $"{Marker}@linkedin.com", ServiceAuthenticity.Failed)), "MessageRefId");
        await ShouldBeRefusedWithAsync(await PostAsync(await AddNoteAsync(SourceKind.Imap, Marker)), "MessageRefId");

        var note = await AddNoteAsync(SourceKind.Imap, $"{Marker}@example.org");
        (await PostAsync(note)).StatusCode.ShouldBe(HttpStatusCode.Created);
        await ShouldBeRefusedWithAsync(await PostAsync(note), "SubjectPhrase");
        (await ListAsync()).Count.ShouldBe(1);
    }

    [Test]
    public async Task The_whole_domain_of_a_recognised_service_is_refused_but_its_one_address_may_be_hidden()
    {
        var note = await AddNoteAsync(SourceKind.Imap, JobsAddress, ServiceAuthenticity.Verified);

        await ShouldBeRefusedWithAsync(await _client.PostAsJsonAsync(RulesPath, new { messageRefId = note, wholeDomain = true }), "WholeDomain");
        (await PostAsync(note)).StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    [Test]
    public async Task The_whole_domain_of_a_service_is_refused_also_for_a_mail_without_a_verdict_and_for_its_sub_domains()
    {
        var plain = await AddNoteAsync(SourceKind.Imap, "Jobs@LinkedIn.com", ServiceAuthenticity.None);
        var sub = await AddNoteAsync(SourceKind.Imap, "news@e.linkedin.com", ServiceAuthenticity.None);

        await ShouldBeRefusedWithAsync(await _client.PostAsJsonAsync(RulesPath, new { messageRefId = plain, wholeDomain = true }), "WholeDomain");
        await ShouldBeRefusedWithAsync(await _client.PostAsJsonAsync(RulesPath, new { messageRefId = sub, wholeDomain = true }), "WholeDomain");
        (await PostAsync(plain)).StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    [Test]
    public async Task A_too_long_subject_phrase_is_refused_with_the_field_key()
    {
        var note = await AddNoteAsync(SourceKind.Imap, JobsAddress);
        var phrase = Marker + new string('x', SenderBlockLimits.MaxSubjectPhraseLength);

        await ShouldBeRefusedWithAsync(await _client.PostAsJsonAsync(RulesPath, new { messageRefId = note, subjectPhrase = phrase }), "SubjectPhrase");
    }

    [Test]
    public async Task A_full_list_is_409_and_an_unknown_note_or_rule_404()
    {
        (await PostAsync(Guid.NewGuid())).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await _client.PutAsJsonAsync($"{RulesPath}/{Guid.NewGuid()}", new { subjectPhrase = "x" })).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await _client.DeleteAsync($"{RulesPath}/{Guid.NewGuid()}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        await using (var context = TestDatabase.CreateContext())
        {
            for (var index = 0; index < SenderBlockLimits.MaxRules; index++)
            {
                context.SenderBlockRules.Add(new SenderBlockRule
                {
                    Id = Guid.NewGuid(), Channel = SenderBlockChannel.Mail, Sender = $"sender{index}@example.org", CreatedUtc = Now,
                });
            }

            await context.SaveChangesAsync();
        }

        (await PostAsync(await AddNoteAsync(SourceKind.Imap, JobsAddress))).StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Test]
    public async Task A_body_over_the_limit_is_refused_with_413()
    {
        var body = $"{{\"subjectPhrase\":\"{new string('a', SecretRequestLimits.MaxBodyBytes)}\"}}";

        var response = await _client.PostAsync(RulesPath, new StringContent(body, Encoding.UTF8, "application/json"));

        response.StatusCode.ShouldBe(HttpStatusCode.RequestEntityTooLarge);
    }

    [Test]
    public async Task Without_a_session_the_list_is_401_and_without_the_guard_header_a_write_is_403()
    {
        using var anonymous = _factory.CreateGuardedClient();
        (await anonymous.GetAsync(RulesPath)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        using var unguarded = await _factory.CreateSignedInClientAsync(guarded: false);
        (await unguarded.PostAsJsonAsync(RulesPath, new { messageRefId = await AddNoteAsync(SourceKind.Imap, JobsAddress) }))
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await ListAsync()).ShouldBeEmpty();
    }

    [Test]
    public async Task The_note_list_says_which_notes_come_from_a_mailbox()
    {
        var mail = await AddNoteAsync(SourceKind.Imap, JobsAddress);
        var chat = await AddNoteAsync(SourceKind.Slack, "someone@example.org");

        var items = JsonDocument.Parse(await _client.GetStringAsync($"{NotesPath}?state=All")).RootElement.GetProperty("items").EnumerateArray().ToList();

        items.Single(item => item.GetProperty("messageRefId").GetGuid() == mail).GetProperty("fromMailbox").GetBoolean().ShouldBeTrue();
        items.Single(item => item.GetProperty("messageRefId").GetGuid() == chat).GetProperty("fromMailbox").GetBoolean().ShouldBeFalse();
        items.Single(item => item.GetProperty("messageRefId").GetGuid() == mail).GetProperty("knownServiceDomain").GetBoolean().ShouldBeTrue();
        items.Single(item => item.GetProperty("messageRefId").GetGuid() == chat).GetProperty("knownServiceDomain").GetBoolean().ShouldBeFalse();
    }

    private Task<HttpResponseMessage> PostAsync(Guid messageRefId) => _client.PostAsJsonAsync(RulesPath, new { messageRefId });

    private async Task<List<JsonElement>> ListAsync() =>
        JsonDocument.Parse(await _client.GetStringAsync(RulesPath)).RootElement.EnumerateArray().ToList();

    private static async Task<Guid> AddNoteAsync(
        SourceKind kind, string senderAddress, ServiceAuthenticity authenticity = ServiceAuthenticity.None)
    {
        var chat = kind == SourceKind.Slack;
        var account = new SourceAccount
        {
            Id = Guid.NewGuid(), Kind = kind, AuthKind = chat ? SourceAuthKind.SlackUserToken : SourceAuthKind.Password,
            DisplayName = "Source", Host = chat ? "example.slack.com" : "imap.example.org", Port = 993, UseSsl = true, UserName = "me",
            Folder = "INBOX", ProtectedSecret = "secret", IsEnabled = true, CreatedUtc = Now,
            ExternalTeamId = chat ? "T0TEAM01" : null, ExternalUserId = chat ? "U0SELF01" : null,
        };
        var messageRef = new MessageRef
        {
            Id = Guid.NewGuid(), SourceAccountId = account.Id,
            ExternalId = chat ? $"D0CONV01:1.{Random.Shared.Next(100000, 999999)}" : $"7:{Random.Shared.Next(1, int.MaxValue)}",
            Platform = chat ? MessagePlatform.Slack : MessagePlatform.Mail, ChatContext = chat ? ChatContext.DirectMessage : null,
            ReceivedUtc = Now, State = ProcessingState.Distilled, CreatedUtc = Now, SenderAddress = senderAddress,
            ServiceKey = authenticity == ServiceAuthenticity.None ? null : KnownServices.LinkedInKey, ServiceAuthenticity = authenticity,
        };
        await using var context = TestDatabase.CreateContext();
        context.SourceAccounts.Add(account);
        context.MessageRefs.Add(messageRef);
        context.MessageNotes.Add(new MessageNote
        {
            Id = Guid.NewGuid(), MessageRefId = messageRef.Id, Topic = "T", Gist = "G", Importance = 3, Reason = "R", Language = "en",
            CreatedUtc = Now, ExpiresUtc = Now.AddDays(PipelineDefaults.NoteRetentionDays),
        });
        await context.SaveChangesAsync();
        return messageRef.Id;
    }

    private static async Task ShouldBeRefusedWithAsync(HttpResponseMessage response, string key)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var text = await response.Content.ReadAsStringAsync();
        text.ShouldNotContain(Marker);
        JsonDocument.Parse(text).RootElement.GetProperty(ErrorsProperty).EnumerateObject().Select(property => property.Name).ShouldContain(key);
    }
}
