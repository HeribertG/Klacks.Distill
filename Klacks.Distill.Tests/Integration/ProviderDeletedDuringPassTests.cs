// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Identity;
using Klacks.Distill.Api.Infrastructure.Llm;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Klacks.Distill.Api.Infrastructure.Security;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// A pass resolves the default model and its provider once at its start and keeps them in memory. The owner switching the default and
/// deleting the old provider while the pass runs neither breaks the pass nor changes the model it uses; the usage stays counted.
/// </summary>
[TestFixture]
public class ProviderDeletedDuringPassTests
{
    private const string OldProviderId = "old-provider";
    private const string NewProviderId = "new-provider";
    private const string OldModelId = "old-model";
    private const string NewModelId = "new-model";
    private const string OldApiModelId = "old-api-model";
    private const string MailboxPassword = "mailbox-secret-91d0";

    private static readonly DateTime Now = new(2026, 11, 29, 8, 0, 0, DateTimeKind.Utc);
    private static readonly Guid FirstAccount = Guid.Parse("44444444-4444-4444-4444-444444444444");
    private static readonly Guid SecondAccount = Guid.Parse("55555555-5555-5555-5555-555555555555");

    private readonly DataProtectionSecretProtector _protector = new(new EphemeralDataProtectionProvider());
    private DistillDbContext _context = null!;
    private ServiceProvider _services = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _context = TestDatabase.CreateContext();
        _context.LlmProviderSettings.AddRange(Provider(OldProviderId), Provider(NewProviderId));
        _context.LlmModelSettings.AddRange(
            Model(OldModelId, OldApiModelId, OldProviderId, isDefault: true),
            Model(NewModelId, "new-api-model", NewProviderId, isDefault: false));
        _context.SourceAccounts.AddRange(Account(FirstAccount), Account(SecondAccount));
        await _context.SaveChangesAsync();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        services.AddHttpClient(LlmProviderFactory.HttpClientName);
        _services = services.BuildServiceProvider();
    }

    [TearDown]
    public async Task TearDown()
    {
        await _services.DisposeAsync();
        await _context.DisposeAsync();
    }

    [Test]
    public async Task Deleting_the_old_provider_mid_pass_keeps_the_pass_on_its_model_and_loses_no_note_or_token()
    {
        var reader = new FakeSourceReader();
        reader.MessagesByAccount[FirstAccount] = [Mail(10), Mail(11)];
        reader.MessagesByAccount[SecondAccount] = [Mail(20), Mail(21)];
        var notes = new FakeDistiller();
        var deleted = DeleteLlmProviderResult.UnknownProvider;
        var distiller = new HookedDistiller(notes, async () =>
        {
            await using var owner = TestDatabase.CreateContext();
            var repository = new LlmSettingsRepository(owner);
            (await repository.SetDefaultModelAsync(NewModelId, CancellationToken.None)).ShouldBeTrue();
            deleted = await repository.RemoveProviderAsync(OldProviderId, CancellationToken.None);
        });

        var result = await CreatePipeline(reader, distiller).RunOnceAsync(CancellationToken.None);

        deleted.ShouldBe(DeleteLlmProviderResult.Deleted);
        result.Distilled.ShouldBe(4);
        notes.ApiModelIds.ShouldAllBe(apiModelId => apiModelId == OldApiModelId);
        await using var check = TestDatabase.CreateContext();
        (await check.MessageNotes.CountAsync()).ShouldBe(4);
        (await check.LlmUsageDays.SingleAsync()).InputTokens.ShouldBe(4 * FakeDistiller.TokensPerCall);
        (await check.SourceAccounts.Select(account => account.LastError).ToListAsync()).ShouldAllBe(error => error == null);
        (await check.LlmProviderSettings.AnyAsync(provider => provider.ProviderId == OldProviderId)).ShouldBeFalse();
    }

    private DistillPipeline CreatePipeline(FakeSourceReader reader, IMessageDistiller distiller) => new(
        new SourceAccountRepository(_context),
        new MessageRepository(_context),
        new LlmUsageRepository(_context),
        reader,
        new FakeChatSourceReader(),
        new ChatCursorRepository(_context),
        distiller,
        new FakeBulkChecker(),
        new MailboxCredentialResolver(
            new SourceAccountRepository(_context),
            _protector,
            Substitute.For<IMicrosoftTokenClient>(),
            new InMemoryMicrosoftAccessTokenCache(TimeProvider.System),
            Options.Create(new MicrosoftSignInOptions()),
            NullLogger<MailboxCredentialResolver>.Instance),
        new FixedClock(Now),
        new LlmProviderFactory(
            _services, _services.GetRequiredService<IHttpClientFactory>(), new LlmSettingsRepository(_context), _protector,
            NullLogger<LlmProviderFactory>.Instance),
        new FixedDistillSettingsProvider(new EffectiveDistillSettings(DistillerDefaults.DefaultNoteLanguage, 100000, StartGreetingMode.Model)),
        NullLogger<DistillPipeline>.Instance,
        usageBreaker: new UsageRecordingBreaker());

    private LlmProviderSetting Provider(string providerId) => new()
    {
        Id = Guid.NewGuid(), ProviderId = providerId, ProviderName = providerId, BaseUrl = "https://llm.test/v1/",
        ProtectedApiKey = _protector.Protect("provider-key"), RequiresApiKey = true, IsEnabled = true,
        Priority = LlmProviderRules.DefaultPriority,
    };

    private static LlmModelSetting Model(string modelId, string apiModelId, string providerId, bool isDefault) => new()
    {
        Id = Guid.NewGuid(), ModelId = modelId, ModelName = modelId, ApiModelId = apiModelId, ProviderId = providerId,
        IsEnabled = true, IsDefault = isDefault,
    };

    private SourceAccount Account(Guid id) => new()
    {
        Id = id, DisplayName = "Mail", Host = $"imap-{id:N}.test", Port = 993, UseSsl = true, UserName = "user",
        ProtectedSecret = _protector.Protect(MailboxPassword), Folder = "INBOX", IsEnabled = true, CreatedUtc = Now,
    };

    private static SourceMessage Mail(long uid) => new(
        uid, $"{FakeSourceReader.UidValidity}:{uid}", "Anna", "anna@example.org", $"Subject {uid}", Now, "Body", false, MessagePlatform.Mail);
}
