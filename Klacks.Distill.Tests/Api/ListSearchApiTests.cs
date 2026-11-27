// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Text.Json;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Tests.Integration;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// The query parameter <c>search</c> of the three list routes: it narrows the list and the total, a <c>%</c> is a literal
/// character, and a refused search is a 400 with the key <c>Search</c> whose answer never repeats the submitted text.
/// </summary>
[TestFixture]
public class ListSearchApiTests
{
    private const string Marker = "Zq7marker";
    private const string ErrorKey = "Search";
    private const int NoteLifetimeDays = 30;

    private static readonly DateTime Start = new(2026, 11, 20, 8, 0, 0, DateTimeKind.Utc);

    private DistillApiFactory _factory = null!;
    private HttpClient _client = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        await TestDatabase.ResetAsync();
        _factory = new DistillApiFactory();
        _client = await _factory.CreateSignedInClientAsync();
    }

    [OneTimeTearDown]
    public void OneTimeTearDown()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        var accountId = Guid.NewGuid();
        await using var context = TestDatabase.CreateContext();
        context.SourceAccounts.Add(new SourceAccount
        {
            Id = accountId, DisplayName = "Private", Host = "imap.example.org", Port = 993, UseSsl = true, UserName = "me",
            ProtectedSecret = "x", Folder = "INBOX", IsEnabled = true, CreatedUtc = Start,
        });
        var sequence = 0;
        foreach (var (state, subject) in new[]
                 {
                     (ProcessingState.Distilled, "Save 50% now"), (ProcessingState.Distilled, "Save 500 now"),
                     (ProcessingState.Bulk, "Save 50% now"), (ProcessingState.Bulk, "Save 500 now"),
                     (ProcessingState.Failed, "Save 50% now"), (ProcessingState.Failed, "Save 500 now"),
                 })
        {
            var received = Start.AddMinutes(++sequence);
            var reference = new MessageRef
            {
                Id = Guid.NewGuid(), SourceAccountId = accountId, ExternalId = $"7:{sequence}", Platform = MessagePlatform.Mail,
                SenderName = "Shop", SenderAddress = "shop@example.org", Subject = subject, ReceivedUtc = received, State = state,
                Attempts = PipelineDefaults.MaxMessageAttempts, CreatedUtc = received,
            };
            context.MessageRefs.Add(reference);
            if (state == ProcessingState.Distilled)
            {
                context.MessageNotes.Add(new MessageNote
                {
                    Id = Guid.NewGuid(), MessageRefId = reference.Id, Topic = "Topic", Gist = "Gist", Importance = 3, Reason = "Reason",
                    Language = "en", Kind = NoteKind.Notification, CreatedUtc = received, ExpiresUtc = received.AddDays(NoteLifetimeDays),
                });
            }
        }

        await context.SaveChangesAsync();
    }

    [TestCase("/api/notes")]
    [TestCase("/api/messages/bulk")]
    [TestCase("/api/messages/failed")]
    public async Task The_search_narrows_the_list_and_the_total_and_a_percent_sign_is_literal(string path)
    {
        using var all = JsonDocument.Parse(await _client.GetStringAsync($"{path}?search=%20%20"));
        using var found = JsonDocument.Parse(await _client.GetStringAsync($"{path}?search=%20SHOP%20%2050%25%20"));

        all.RootElement.GetProperty("totalCount").GetInt32().ShouldBe(2);
        found.RootElement.GetProperty("totalCount").GetInt32().ShouldBe(1);
        found.RootElement.GetProperty("items")[0].GetProperty("subject").GetString().ShouldBe("Save 50% now");
    }

    [TestCase("/api/notes")]
    [TestCase("/api/messages/bulk")]
    [TestCase("/api/messages/failed")]
    public async Task A_search_of_the_maximum_length_with_surrounding_spaces_is_accepted(string path)
    {
        var longest = new string('a', SearchLimits.MaxLength);

        var response = await _client.GetAsync($"{path}?search=%20%20{longest}%20%20");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [TestCase("/api/notes")]
    [TestCase("/api/messages/bulk")]
    [TestCase("/api/messages/failed")]
    public async Task A_refused_search_names_the_field_and_never_repeats_the_submitted_text(string path)
    {
        var tooLong = Marker + new string('a', SearchLimits.MaxLength);
        var tooMany = string.Join('+', Enumerable.Repeat(Marker, SearchLimits.MaxTerms + 1));

        foreach (var search in new[] { tooLong, tooMany })
        {
            var response = await _client.GetAsync($"{path}?search={search}");
            var body = await response.Content.ReadAsStringAsync();

            response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
            body.ShouldNotContain(Marker);
            using var document = JsonDocument.Parse(body);
            var errors = document.RootElement.GetProperty("errors");
            errors.EnumerateObject().Select(property => property.Name).ShouldBe([ErrorKey]);
            errors.GetProperty(ErrorKey)[0].GetString()
                .ShouldBe("The field Search must have at most 100 characters and at most 5 words.");
        }
    }
}
