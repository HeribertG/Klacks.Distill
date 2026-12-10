// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Mediator;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Klacks.Distill.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

[TestFixture]
public class LocalApiTests
{
    private const string ExpectedDatabase = "distill_test";
    private const string MailboxPassword = "mailbox-secret-5d41402a";
    private const string LlmKey = "llm-key-secret-7b8c9d0e";
    private const string ExceptionMarker = "EXCEPTION-MARKER-3e2f1a";
    private const string LocalModelId = "local-chat";
    private const string RemoteModelId = "remote-chat";
    private const string UnknownId = "does-not-exist";
    private const int NoteLifetimeDays = 30;

    private static readonly string[] ProviderProperties =
        ["providerId", "providerName", "baseUrl", "apiVersion", "requiresApiKey", "hasApiKey", "isEnabled", "priority"];

    private static readonly string[] FailedMessageProperties =
        ["messageRefId", "sourceAccountId", "sourceAccountName", "platform", "senderName", "senderAddress", "subject", "receivedUtc", "attempts", "externalId",
         "failureReason", "chatContext", "serviceKey", "serviceAuthenticity"];

    private static readonly string[] BulkMessageProperties =
        ["messageRefId", "sourceAccountId", "sourceAccountName", "platform", "senderName", "senderAddress", "subject", "receivedUtc", "preChecked", "promoted", "chatContext", "serviceKey",
         "serviceAuthenticity"];

    private static readonly string[] AccountProperties =
        ["id", "displayName", "host", "userName", "folder", "isEnabled", "lastSyncUtc", "lastError", "authKind", "needsSignIn", "kind", "processingMode", "aiAllowed", "notifyPreviewEnabled", "includeBotMessages", "iconKey", "mailOpenLinkState", "mailOpenLinksDeclined", "stepBackWhenRead", "port", "useSsl", "stepBackWhenAnswered"];

    private DistillApiFactory _factory = null!;
    private HttpClient _client = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        await TestDatabase.ResetAsync();
        _factory = new DistillApiFactory();
        _client = await _factory.CreateSignedInClientAsync();
        await using var scope = _factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<DistillDbContext>();
        context.Database.GetDbConnection().Database.ShouldBe(ExpectedDatabase);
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
        await TestDatabase.EndSessionsAsync();
        await DistillApiFactory.SignInAsync(_client);
        await using var scope = _factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<LlmProviderPresetSeeder>().SeedAsync(CancellationToken.None);
        _factory.Logs.Clear();
    }

    [Test]
    public async Task The_access_token_cache_and_its_locks_are_shared_across_scopes_while_the_resolver_is_per_scope()
    {
        await using var pass = _factory.Services.CreateAsyncScope();
        await using var request = _factory.Services.CreateAsyncScope();

        pass.ServiceProvider.GetRequiredService<IMicrosoftAccessTokenCache>()
            .ShouldBeSameAs(request.ServiceProvider.GetRequiredService<IMicrosoftAccessTokenCache>());
        pass.ServiceProvider.GetRequiredService<IMailboxCredentialResolver>()
            .ShouldNotBeSameAs(request.ServiceProvider.GetRequiredService<IMailboxCredentialResolver>());
    }

    [Test]
    public async Task The_pending_sign_in_store_is_one_process_wide_instance_and_the_sign_in_handlers_are_per_scope()
    {
        await using var first = _factory.Services.CreateAsyncScope();
        await using var second = _factory.Services.CreateAsyncScope();

        _factory.Services.GetRequiredService<IPendingSignInStore>()
            .ShouldBeSameAs(first.ServiceProvider.GetRequiredService<IPendingSignInStore>());
        first.ServiceProvider.GetRequiredService<IPendingSignInStore>()
            .ShouldBeSameAs(second.ServiceProvider.GetRequiredService<IPendingSignInStore>());
        first.ServiceProvider.GetRequiredService<IRequestHandler<StartMicrosoftSignInCommand, StartMicrosoftSignInOutcome>>()
            .ShouldNotBeSameAs(second.ServiceProvider.GetRequiredService<IRequestHandler<StartMicrosoftSignInCommand, StartMicrosoftSignInOutcome>>());
        first.ServiceProvider.GetRequiredService<IRequestHandler<CompleteMicrosoftSignInCommand, CompleteMicrosoftSignInOutcome>>()
            .ShouldNotBeSameAs(second.ServiceProvider.GetRequiredService<IRequestHandler<CompleteMicrosoftSignInCommand, CompleteMicrosoftSignInOutcome>>());
    }

    [Test]
    public async Task The_lists_start_empty_and_the_seven_presets_are_listed_disabled_without_a_key()
    {
        var accounts = await _client.GetStringAsync("/api/source-accounts");
        var notes = JsonDocument.Parse(await _client.GetStringAsync("/api/notes")).RootElement;
        var models = await _client.GetStringAsync("/api/llm/models");
        var providers = await GetArrayAsync("/api/llm/providers");

        accounts.ShouldBe("[]");
        notes.GetProperty("items").GetArrayLength().ShouldBe(0);
        notes.GetProperty("totalCount").GetInt32().ShouldBe(0);
        notes.GetProperty("page").GetInt32().ShouldBe(ListPaging.FirstPage);
        notes.GetProperty("pageSize").GetInt32().ShouldBe(ListPaging.DefaultPageSize);
        models.ShouldBe("[]");
        providers.Count.ShouldBe(7);
        providers.ShouldAllBe(provider => !provider.GetProperty("hasApiKey").GetBoolean() && !provider.GetProperty("isEnabled").GetBoolean());
    }

    [Test]
    public async Task A_mailbox_password_and_an_llm_key_never_appear_in_any_response_or_log()
    {
        var created = await _client.PostAsJsonAsync("/api/source-accounts", NewAccount(MailboxPassword));
        var updated = await _client.PutAsJsonAsync(
            $"/api/llm/providers/{LlmProviderIds.DeepSeek}", new { apiKey = LlmKey, isEnabled = true });
        created.StatusCode.ShouldBe(HttpStatusCode.OK);
        updated.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var protectedSecrets = await ReadProtectedSecretsAsync();
        protectedSecrets.Count.ShouldBe(2);

        var everything = string.Join(
            "\n",
            await created.Content.ReadAsStringAsync(),
            await updated.Content.ReadAsStringAsync(),
            await _client.GetStringAsync("/api/source-accounts"),
            await _client.GetStringAsync("/api/llm/providers"),
            await _client.GetStringAsync("/api/llm/models"),
            await _client.GetStringAsync("/api/notes"),
            string.Join("\n", _factory.Logs.AllText));

        everything.ShouldNotContain(MailboxPassword);
        everything.ShouldNotContain(LlmKey);
        foreach (var protectedSecret in protectedSecrets)
        {
            protectedSecret.ShouldNotContain(MailboxPassword);
            protectedSecret.ShouldNotContain(LlmKey);
            everything.ShouldNotContain(protectedSecret);
        }
    }

    [Test]
    public async Task The_summaries_expose_only_the_documented_properties_and_a_boolean_for_the_key()
    {
        await _client.PostAsJsonAsync("/api/source-accounts", NewAccount(MailboxPassword));
        await _client.PutAsJsonAsync($"/api/llm/providers/{LlmProviderIds.DeepSeek}", new { apiKey = LlmKey, isEnabled = true });

        var accounts = await GetArrayAsync("/api/source-accounts");
        var providers = await GetArrayAsync("/api/llm/providers");

        accounts.Single().EnumerateObject().Select(property => property.Name).ShouldBe(AccountProperties, ignoreOrder: true);
        accounts.Single().GetProperty("authKind").GetString().ShouldBe("Password");
        accounts.Single().GetProperty("needsSignIn").GetBoolean().ShouldBeFalse();
        accounts.Single().GetProperty("mailOpenLinkState").GetString().ShouldBe("NotSetUp");
        accounts.Single().GetProperty("mailOpenLinksDeclined").GetBoolean().ShouldBeFalse();
        foreach (var provider in providers)
        {
            provider.EnumerateObject().Select(property => property.Name).ShouldBe(ProviderProperties, ignoreOrder: true);
        }

        providers.Single(provider => provider.GetProperty("providerId").GetString() == LlmProviderIds.DeepSeek)
            .GetProperty("hasApiKey").ValueKind.ShouldBe(JsonValueKind.True);
    }

    [Test]
    public async Task Rejected_input_does_not_echo_the_secret_it_carried()
    {
        var tooLongKey = LlmKey + new string('x', FieldLimits.SecretInputLength);

        var badKey = await _client.PutAsJsonAsync($"/api/llm/providers/{LlmProviderIds.DeepSeek}", new { apiKey = tooLongKey, isEnabled = true });
        var badAccount = await _client.PostAsJsonAsync("/api/source-accounts", NewAccount(MailboxPassword, port: 0));

        badKey.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        badAccount.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await badKey.Content.ReadAsStringAsync()).ShouldNotContain(LlmKey);
        (await badAccount.Content.ReadAsStringAsync()).ShouldNotContain(MailboxPassword);
        (await _client.GetStringAsync("/api/source-accounts")).ShouldBe("[]");
    }

    [Test]
    public async Task A_model_of_a_provider_that_is_not_ready_cannot_become_default_and_the_default_stays()
    {
        await _client.PutAsJsonAsync($"/api/llm/providers/{LlmProviderIds.Ollama}", new { isEnabled = true });
        (await AddModelAsync(LocalModelId, LlmProviderIds.Ollama)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await AddModelAsync(RemoteModelId, LlmProviderIds.DeepSeek)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await SetDefaultAsync(LocalModelId)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var notReady = await SetDefaultAsync(RemoteModelId);
        var unknown = await SetDefaultAsync(UnknownId);

        notReady.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        unknown.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await DefaultModelIdsAsync()).ShouldBe([LocalModelId]);
    }

    [Test]
    public async Task A_model_can_be_deleted_except_the_default_one()
    {
        await _client.PutAsJsonAsync($"/api/llm/providers/{LlmProviderIds.Ollama}", new { isEnabled = true });
        (await AddModelAsync(LocalModelId, LlmProviderIds.Ollama)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await AddModelAsync(RemoteModelId, LlmProviderIds.DeepSeek)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await SetDefaultAsync(LocalModelId)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await _client.DeleteAsync($"/api/llm/models/{LocalModelId}")).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await _client.DeleteAsync($"/api/llm/models/{RemoteModelId}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await _client.DeleteAsync($"/api/llm/models/{UnknownId}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        var models = await GetArrayAsync("/api/llm/models");
        models.Select(model => model.GetProperty("modelId").GetString()).ShouldBe([LocalModelId]);
        (await DefaultModelIdsAsync()).ShouldBe([LocalModelId]);
    }

    [TestCase("provider/model-name")]
    [TestCase("/")]
    [TestCase(".")]
    [TestCase("..")]
    [TestCase(" . ")]
    public async Task A_model_id_that_no_route_can_address_is_refused_at_creation(string modelId)
    {
        var response = await AddModelAsync(modelId, LlmProviderIds.Ollama);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await GetArrayAsync("/api/llm/models")).ShouldBeEmpty();
    }

    [Test]
    public async Task A_model_with_a_slash_in_its_api_model_id_is_accepted_and_can_be_deleted_by_its_own_id()
    {
        const string apiModelId = "meta/llama-3";
        const string modelId = "llama-3:latest";
        var add = await _client.PostAsJsonAsync(
            "/api/llm/models", new { modelId, modelName = modelId, apiModelId, providerId = LlmProviderIds.Ollama });

        add.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await GetArrayAsync("/api/llm/models")).Single().GetProperty("apiModelId").GetString().ShouldBe(apiModelId);
        (await _client.DeleteAsync($"/api/llm/models/{Uri.EscapeDataString(modelId)}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task A_model_of_a_disabled_provider_cannot_become_default()
    {
        (await AddModelAsync(LocalModelId, LlmProviderIds.Ollama)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var response = await SetDefaultAsync(LocalModelId);

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await DefaultModelIdsAsync()).ShouldBeEmpty();
    }

    [Test]
    public async Task Adding_a_model_reports_an_unknown_provider_and_a_duplicate_id()
    {
        (await AddModelAsync(LocalModelId, LlmProviderIds.Ollama)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await AddModelAsync(LocalModelId, LlmProviderIds.Ollama)).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await AddModelAsync(RemoteModelId, UnknownId)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await GetArrayAsync("/api/llm/models")).Count.ShouldBe(1);
    }

    [Test]
    public async Task Updating_an_unknown_provider_is_not_found()
    {
        var response = await _client.PutAsJsonAsync($"/api/llm/providers/{UnknownId}", new { apiKey = LlmKey, isEnabled = true });

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [TestCase("ftp://llm.example.org/v1/")]
    [TestCase("http://llm.example.org/v1/")]
    public async Task A_provider_url_the_rule_refuses_is_a_bad_request_and_nothing_is_stored(string baseUrl)
    {
        var response = await _client.PutAsJsonAsync(
            $"/api/llm/providers/{LlmProviderIds.DeepSeek}", new { apiKey = LlmKey, baseUrl, isEnabled = true });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).ShouldNotContain(LlmKey);
        (await ReadProtectedSecretsAsync()).ShouldBeEmpty();
        await using var context = TestDatabase.CreateContext();
        var stored = await context.LlmProviderSettings.SingleAsync(provider => provider.ProviderId == LlmProviderIds.DeepSeek);
        stored.BaseUrl.ShouldBe("https://api.deepseek.com/v1/");
        stored.IsEnabled.ShouldBeFalse();
    }

    [Test]
    public async Task A_manual_run_returns_the_counters_of_the_pipeline()
    {
        await using var factory = new DistillApiFactory(services =>
            services.AddScoped<IDistillPipeline>(_ => new StubDistillPipeline { Result = new PipelineRunResult(5, 4, 3, 2, 1, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15) }));
        using var client = await factory.CreateSignedInClientAsync();

        var response = await client.PostAsync("/api/pipeline/run", content: null);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var counters = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        counters.GetProperty("fetched").GetInt32().ShouldBe(5);
        counters.GetProperty("skippedNoLlm").GetInt32().ShouldBe(7);
        counters.GetProperty("llmUnavailable").GetInt32().ShouldBe(8);
        counters.GetProperty("bulkPromoted").GetInt32().ShouldBe(9);
        counters.GetProperty("bulkUnchecked").GetInt32().ShouldBe(10);
        counters.GetProperty("bulkRechecked").GetInt32().ShouldBe(11);
        counters.GetProperty("bulkRecheckPromoted").GetInt32().ShouldBe(12);
        counters.GetProperty("bulkRecheckGivenUp").GetInt32().ShouldBe(13);
        counters.GetProperty("bulkRecheckGone").GetInt32().ShouldBe(14);
        counters.GetProperty("notified").GetInt32().ShouldBe(15);
    }

    [Test]
    public async Task A_second_manual_run_while_the_first_is_running_gets_409_with_an_empty_body()
    {
        var stub = new StubDistillPipeline { Release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously) };
        await using var factory = new DistillApiFactory(services => services.AddScoped<IDistillPipeline>(_ => stub));
        using var client = await factory.CreateSignedInClientAsync();

        var first = client.PostAsync("/api/pipeline/run", content: null);
        await stub.Entered.Task.WaitAsync(TimeSpan.FromSeconds(10));
        var second = await client.PostAsync("/api/pipeline/run", content: null);

        second.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await second.Content.ReadAsStringAsync()).ShouldBeEmpty();
        stub.RunCount.ShouldBe(1);

        stub.Release!.SetResult();
        (await first).StatusCode.ShouldBe(HttpStatusCode.OK);
        var third = await client.PostAsync("/api/pipeline/run", content: null);
        third.StatusCode.ShouldBe(HttpStatusCode.OK);
        stub.RunCount.ShouldBe(2);
    }

    [Test]
    public async Task An_exception_inside_a_request_never_reaches_the_response()
    {
        await using var factory = new DistillApiFactory(services =>
            services.AddScoped<IDistillPipeline>(_ => new StubDistillPipeline { Failure = new InvalidOperationException(ExceptionMarker) }));
        using var client = await factory.CreateSignedInClientAsync();

        var response = await client.PostAsync("/api/pipeline/run", content: null);

        response.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        var body = await response.Content.ReadAsStringAsync();
        body.ShouldNotContain(ExceptionMarker);
        body.ShouldNotContain(nameof(InvalidOperationException));
        body.ShouldNotContain("Klacks.Distill");
    }

    [Test]
    public async Task The_failed_messages_are_listed_newest_first_and_only_the_failed_ones()
    {
        var accountId = Guid.NewGuid();
        var oldest = new DateTime(2026, 11, 20, 8, 0, 0, DateTimeKind.Utc);
        await using (var context = TestDatabase.CreateContext())
        {
            context.SourceAccounts.Add(new SourceAccount
            {
                Id = accountId, DisplayName = "Private", Host = "imap.example.org", Port = 993, UseSsl = true, UserName = "me",
                ProtectedSecret = "x", Folder = "INBOX", IsEnabled = true, CreatedUtc = oldest,
            });
            context.MessageRefs.AddRange(
                FailedRef(accountId, "7:1", ProcessingState.Failed, oldest, "Old failure"),
                FailedRef(accountId, "7:2", ProcessingState.Failed, oldest.AddDays(3), "New failure"),
                FailedRef(accountId, "7:3", ProcessingState.Pending, oldest.AddDays(5), "Still waiting"),
                FailedRef(accountId, "7:4", ProcessingState.Distilled, oldest.AddDays(6), "Done"));
            await context.SaveChangesAsync();
        }

        var items = await GetItemsAsync("/api/messages/failed");

        items.Select(item => item.GetProperty("subject").GetString()).ShouldBe(["New failure", "Old failure"]);
        items[0].EnumerateObject().Select(property => property.Name).ShouldBe(FailedMessageProperties, ignoreOrder: true);
        items[0].GetProperty("serviceKey").ValueKind.ShouldBe(JsonValueKind.Null);
        items[0].GetProperty("serviceAuthenticity").ValueKind.ShouldBe(JsonValueKind.Null);
        items[0].GetProperty("attempts").GetInt32().ShouldBe(PipelineDefaults.MaxMessageAttempts);
        items[0].GetProperty("senderAddress").GetString().ShouldBe("anna@example.org");
        items.Select(item => item.GetProperty("sourceAccountId").GetGuid()).ShouldAllBe(id => id == accountId);
        items.Select(item => item.GetProperty("sourceAccountName").GetString()).ShouldAllBe(name => name == "Private");
        items[0].GetProperty("platform").GetString().ShouldBe("Mail");
        items.Select(item => item.GetProperty("externalId").GetString()).ShouldBe(["7:2", "7:1"]);
        items.Select(item => item.GetProperty("failureReason").GetString()).ShouldAllBe(reason => reason == "Other");
    }

    [Test]
    public async Task The_failed_message_list_is_empty_when_nothing_failed()
    {
        await ShouldBeEmptyPageAsync("/api/messages/failed");
    }

    [Test]
    public async Task The_bulk_messages_are_listed_newest_first_and_only_the_bulk_ones_with_their_pre_check_flag()
    {
        var accountId = Guid.NewGuid();
        var oldest = new DateTime(2026, 11, 20, 8, 0, 0, DateTimeKind.Utc);
        await using (var context = TestDatabase.CreateContext())
        {
            context.SourceAccounts.Add(NewStoredAccount(accountId, "Private", oldest));
            context.MessageRefs.AddRange(
                FailedRef(accountId, "7:1", ProcessingState.Bulk, oldest, "Old digest", preChecked: true),
                FailedRef(accountId, "7:2", ProcessingState.Bulk, oldest.AddDays(3), "New digest", preChecked: false),
                FailedRef(accountId, "7:3", ProcessingState.Failed, oldest.AddDays(5), "Given up"),
                FailedRef(accountId, "7:4", ProcessingState.Distilled, oldest.AddDays(6), "Promoted"),
                FailedRef(accountId, "7:5", ProcessingState.Pending, oldest.AddDays(7), "Waiting"),
                FailedRef(accountId, "7:6", ProcessingState.Bulk, oldest.AddDays(1), "Worth a look", promoted: true));
            await context.SaveChangesAsync();
        }

        var items = await GetItemsAsync("/api/messages/bulk");

        items.Select(item => item.GetProperty("subject").GetString()).ShouldBe(["New digest", "Worth a look", "Old digest"]);
        items[0].EnumerateObject().Select(property => property.Name).ShouldBe(BulkMessageProperties, ignoreOrder: true);
        items[0].GetProperty("serviceKey").ValueKind.ShouldBe(JsonValueKind.Null);
        items[0].GetProperty("serviceAuthenticity").ValueKind.ShouldBe(JsonValueKind.Null);
        items.Select(item => item.GetProperty("preChecked").GetBoolean()).ShouldBe([false, false, true]);
        items.Select(item => item.GetProperty("promoted").GetBoolean()).ShouldBe([false, true, false]);
        items[0].GetProperty("senderAddress").GetString().ShouldBe("anna@example.org");
        items[0].GetProperty("senderName").GetString().ShouldBe("Anna");
        items[0].GetProperty("platform").GetString().ShouldBe("Mail");
        items.Select(item => item.GetProperty("sourceAccountId").GetGuid()).ShouldAllBe(id => id == accountId);
        items.Select(item => item.GetProperty("sourceAccountName").GetString()).ShouldAllBe(name => name == "Private");
    }

    [Test]
    public async Task The_bulk_message_list_is_empty_when_there_is_no_bulk_mail()
    {
        await ShouldBeEmptyPageAsync("/api/messages/bulk");
    }

    [Test]
    public async Task The_bulk_message_list_never_returns_more_than_one_page_and_names_the_total()
    {
        var accountId = Guid.NewGuid();
        var start = new DateTime(2026, 11, 1, 8, 0, 0, DateTimeKind.Utc);
        await using (var context = TestDatabase.CreateContext())
        {
            context.SourceAccounts.Add(NewStoredAccount(accountId, "Private", start));
            context.MessageRefs.AddRange(Enumerable.Range(0, ListPaging.MaxPageSize + 5)
                .Select(index => FailedRef(accountId, $"7:{index}", ProcessingState.Bulk, start.AddMinutes(index), $"Digest {index}")));
            await context.SaveChangesAsync();
        }

        using var document = JsonDocument.Parse(await _client.GetStringAsync("/api/messages/bulk?pageSize=100"));
        var items = document.RootElement.GetProperty("items");

        items.GetArrayLength().ShouldBe(ListPaging.MaxPageSize);
        document.RootElement.GetProperty("totalCount").GetInt32().ShouldBe(ListPaging.MaxPageSize + 5);
        items[0].GetProperty("subject").GetString().ShouldBe($"Digest {ListPaging.MaxPageSize + 4}");
    }

    [Test]
    public async Task The_notes_name_their_mailbox_and_enums_are_written_as_strings()
    {
        var accountId = Guid.NewGuid();
        var received = DateTime.UtcNow;
        var failedRef = FailedRef(accountId, "7:1", ProcessingState.Distilled, received, "Offer");
        await using (var context = TestDatabase.CreateContext())
        {
            context.SourceAccounts.Add(NewStoredAccount(accountId, "Private", received));
            context.MessageRefs.Add(failedRef);
            context.MessageNotes.Add(new MessageNote
            {
                Id = Guid.NewGuid(), MessageRefId = failedRef.Id, Topic = "Topic", Gist = "Gist", Importance = 4, Reason = "Reason",
                Language = "en", Kind = NoteKind.Reply, CreatedUtc = received, ExpiresUtc = received.AddDays(NoteLifetimeDays),
            });
            await context.SaveChangesAsync();
        }

        var notes = await GetItemsAsync("/api/notes?sort=Received&pageSize=100");

        notes.Single().GetProperty("sourceAccountId").GetGuid().ShouldBe(accountId);
        notes.Single().GetProperty("sourceAccountName").GetString().ShouldBe("Private");
        notes.Single().GetProperty("platform").GetString().ShouldBe("Mail");
        notes.Single().GetProperty("importance").GetInt32().ShouldBe(4);
        notes.Single().GetProperty("kind").GetString().ShouldBe("Reply");
        notes.Single().TryGetProperty("gistKind", out var gistKind).ShouldBeTrue();
        gistKind.GetString().ShouldBe("Summary");
        notes.Single().TryGetProperty("senderIsBot", out var senderIsBot).ShouldBeTrue();
        senderIsBot.ValueKind.ShouldBe(JsonValueKind.False);
    }

    [Test]
    public async Task A_note_of_a_message_from_a_bot_or_an_app_says_so_in_the_list()
    {
        var accountId = Guid.NewGuid();
        var received = DateTime.UtcNow;
        var botRef = FailedRef(accountId, "7:2", ProcessingState.Distilled, received, "Alert");
        botRef.SenderIsBot = true;
        await using (var context = TestDatabase.CreateContext())
        {
            context.SourceAccounts.Add(NewStoredAccount(accountId, "Private", received));
            context.MessageRefs.Add(botRef);
            context.MessageNotes.Add(new MessageNote
            {
                Id = Guid.NewGuid(), MessageRefId = botRef.Id, Topic = "Topic", Gist = "Gist", Importance = 3, Reason = "Reason",
                Language = "en", Kind = NoteKind.Notification, CreatedUtc = received, ExpiresUtc = received.AddDays(NoteLifetimeDays),
            });
            await context.SaveChangesAsync();
        }

        var notes = await GetItemsAsync("/api/notes?sort=Received&pageSize=100");

        notes.Single().GetProperty("senderIsBot").GetBoolean().ShouldBeTrue();
    }

    [TestCase("/api/notes?pageSize=0")]
    [TestCase("/api/notes?pageSize=101")]
    [TestCase("/api/notes?page=0")]
    [TestCase("/api/notes?minImportance=6")]
    [TestCase("/api/notes?kind=Gossip")]
    [TestCase("/api/notes?sort=Sender")]
    [TestCase("/api/messages/bulk?pageSize=0")]
    [TestCase("/api/messages/failed?page=0")]
    [TestCase("/api/notes?search=aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    [TestCase("/api/notes?search=a+b+c+d+e+f")]
    [TestCase("/api/messages/bulk?search=aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    [TestCase("/api/messages/bulk?search=a+b+c+d+e+f")]
    [TestCase("/api/messages/failed?search=aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    [TestCase("/api/messages/failed?search=a+b+c+d+e+f")]
    public async Task A_list_query_outside_the_rules_is_refused(string path)
    {
        (await _client.GetAsync(path)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task The_notes_page_has_exactly_the_documented_envelope()
    {
        using var document = JsonDocument.Parse(await _client.GetStringAsync("/api/notes"));

        document.RootElement.EnumerateObject().Select(property => property.Name)
            .ShouldBe(["items", "totalCount", "page", "pageSize"], ignoreOrder: true);
    }

    [Test]
    public async Task The_connection_test_of_an_unknown_account_is_not_found()
    {
        var tester = new FakeSourceConnectionTester();
        await using var factory = new DistillApiFactory(services => services.AddSingleton<ISourceConnectionTester>(tester));
        using var client = await factory.CreateSignedInClientAsync();

        var response = await client.PostAsync($"/api/source-accounts/{Guid.NewGuid()}/test", content: null);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        tester.TestedAccountIds.ShouldBeEmpty();
    }

    [TestCase(true, "Connected", 12)]
    [TestCase(false, "AuthenticationFailed", null)]
    [TestCase(false, "ServerUnreachable", null)]
    [TestCase(false, "TlsFailed", null)]
    [TestCase(false, "FolderNotFound", null)]
    [TestCase(false, "Failed", null)]
    [TestCase(false, "SignInRequired", null)]
    [TestCase(false, "SignInNotConfigured", null)]
    [TestCase(false, "SignInServiceUnreachable", null)]
    [TestCase(false, "SignInAppRejected", null)]
    public async Task The_connection_test_answers_with_ok_a_result_kind_as_string_and_the_message_count(
        bool ok, string kindName, int? messageCount)
    {
        var kind = Enum.Parse<SourceConnectionTestKind>(kindName);
        var tester = new FakeSourceConnectionTester
        {
            Result = ok ? SourceConnectionTestResult.Connected(messageCount!.Value) : SourceConnectionTestResult.Failure(kind),
        };
        await using var factory = new DistillApiFactory(services => services.AddSingleton<ISourceConnectionTester>(tester));
        using var client = await factory.CreateSignedInClientAsync();
        await TestDatabase.ResetAsync();
        var created = await client.PostAsJsonAsync("/api/source-accounts", NewAccount(MailboxPassword));
        var accountId = (await created.Content.ReadFromJsonAsync<Guid>())!;

        var response = await client.PostAsync($"/api/source-accounts/{accountId}/test", content: null);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var body = await response.Content.ReadAsStringAsync();
        var json = JsonDocument.Parse(body).RootElement;
        json.EnumerateObject().Select(property => property.Name).ShouldBe(["ok", "kind", "messageCount"], ignoreOrder: true);
        json.GetProperty("ok").GetBoolean().ShouldBe(ok);
        json.GetProperty("kind").GetString().ShouldBe(kindName);
        var countElement = json.GetProperty("messageCount");
        int? actualCount = countElement.ValueKind == JsonValueKind.Null ? null : countElement.GetInt32();
        actualCount.ShouldBe(messageCount);
        tester.TestedAccountIds.ShouldBe([accountId]);
        tester.ReceivedCredentials.Select(credential => credential.Secret).ShouldBe([MailboxPassword]);
        tester.ReceivedCredentials.ShouldAllBe(credential => !credential.IsAccessToken);
        body.ShouldNotContain(MailboxPassword);
    }

    [Test]
    public async Task Deleting_an_account_answers_no_content_and_removes_it_and_an_unknown_id_is_not_found()
    {
        var created = await _client.PostAsJsonAsync("/api/source-accounts", NewAccount(MailboxPassword));
        var accountId = (await created.Content.ReadFromJsonAsync<Guid>())!;

        var first = await _client.DeleteAsync($"/api/source-accounts/{accountId}");
        var second = await _client.DeleteAsync($"/api/source-accounts/{accountId}");

        first.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await first.Content.ReadAsStringAsync()).ShouldBeEmpty();
        second.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await _client.GetStringAsync("/api/source-accounts")).ShouldBe("[]");
    }

    private static SourceAccount NewStoredAccount(Guid id, string name, DateTime created) => new()
    {
        Id = id, DisplayName = name, Host = "imap.example.org", Port = 993, UseSsl = true, UserName = "me",
        ProtectedSecret = "x", Folder = "INBOX", IsEnabled = true, CreatedUtc = created,
    };

    private static MessageRef FailedRef(
        Guid accountId, string externalId, ProcessingState state, DateTime received, string subject, bool preChecked = false, bool promoted = false) => new()
    {
        Id = Guid.NewGuid(), SourceAccountId = accountId, ExternalId = externalId, Platform = MessagePlatform.Mail,
        SenderName = "Anna", SenderAddress = "anna@example.org", Subject = subject, ReceivedUtc = received, State = state,
        Attempts = PipelineDefaults.MaxMessageAttempts, BulkPreChecked = preChecked, BulkPromoted = promoted, CreatedUtc = received,
    };

    private static object NewAccount(string password, int port = 993) => new
    {
        displayName = "Private", host = "imap.example.org", port, useSsl = true, userName = "me", password,
    };

    private Task<HttpResponseMessage> AddModelAsync(string modelId, string providerId) =>
        _client.PostAsJsonAsync("/api/llm/models", new { modelId, modelName = modelId, apiModelId = modelId, providerId });

    private Task<HttpResponseMessage> SetDefaultAsync(string modelId) =>
        _client.PutAsync($"/api/llm/models/{modelId}/default", content: null);

    private async Task ShouldBeEmptyPageAsync(string path)
    {
        using var document = JsonDocument.Parse(await _client.GetStringAsync(path));
        document.RootElement.GetProperty("items").GetArrayLength().ShouldBe(0);
        document.RootElement.GetProperty("totalCount").GetInt32().ShouldBe(0);
    }

    private async Task<List<JsonElement>> GetItemsAsync(string path)
    {
        using var document = JsonDocument.Parse(await _client.GetStringAsync(path));
        return document.RootElement.GetProperty("items").EnumerateArray().Select(element => element.Clone()).ToList();
    }

    private async Task<List<JsonElement>> GetArrayAsync(string path)
    {
        var document = JsonDocument.Parse(await _client.GetStringAsync(path));
        return document.RootElement.EnumerateArray().Select(element => element.Clone()).ToList();
    }

    private static async Task<List<string>> ReadProtectedSecretsAsync()
    {
        await using var context = TestDatabase.CreateContext();
        var accountSecrets = await context.SourceAccounts.Select(account => account.ProtectedSecret).ToListAsync();
        var keys = await context.LlmProviderSettings
            .Where(provider => provider.ProtectedApiKey != null)
            .Select(provider => provider.ProtectedApiKey!)
            .ToListAsync();
        return accountSecrets.Concat(keys).ToList();
    }

    private static async Task<List<string>> DefaultModelIdsAsync()
    {
        await using var context = TestDatabase.CreateContext();
        return await context.LlmModelSettings.Where(model => model.IsDefault).Select(model => model.ModelId).ToListAsync();
    }
}
