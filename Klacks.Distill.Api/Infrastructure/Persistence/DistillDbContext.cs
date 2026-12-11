// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Microsoft.EntityFrameworkCore;

namespace Klacks.Distill.Api.Infrastructure.Persistence;

/// <summary>
/// EF Core context of Klacks.Distill. Message bodies are never stored; a message is kept as a
/// reference (sender, subject, time) plus the distilled note. Slack positions live in <c>chat_cursor</c>; a Slack message is kept
/// like a mail, as a reference plus its note. WhatsApp and Signal accounts keep no cursors and no backlog; the installation's id key
/// for their helpers is the single row of <c>linked_device_key</c>.
/// </summary>
/// <param name="options">Provider and connection configuration</param>
public class DistillDbContext(DbContextOptions<DistillDbContext> options) : DbContext(options)
{
    public DbSet<SourceAccount> SourceAccounts => Set<SourceAccount>();

    public DbSet<MessageRef> MessageRefs => Set<MessageRef>();

    public DbSet<MessageNote> MessageNotes => Set<MessageNote>();

    public DbSet<ChatCursor> ChatCursors => Set<ChatCursor>();

    public DbSet<LlmUsageDay> LlmUsageDays => Set<LlmUsageDay>();

    public DbSet<LlmProviderSetting> LlmProviderSettings => Set<LlmProviderSetting>();

    public DbSet<LlmModelSetting> LlmModelSettings => Set<LlmModelSetting>();

    public DbSet<LlmModelSyncLog> LlmModelSyncLogs => Set<LlmModelSyncLog>();

    public DbSet<OwnerAccount> OwnerAccounts => Set<OwnerAccount>();

    public DbSet<OwnerSession> OwnerSessions => Set<OwnerSession>();

    public DbSet<OwnerRecoveryCode> OwnerRecoveryCodes => Set<OwnerRecoveryCode>();

    public DbSet<OwnerPasskey> OwnerPasskeys => Set<OwnerPasskey>();

    public DbSet<PendingSecurityChange> PendingSecurityChanges => Set<PendingSecurityChange>();

    public DbSet<SignInCancelNotice> SignInCancelNotices => Set<SignInCancelNotice>();

    public DbSet<AuthThrottleEntry> AuthThrottles => Set<AuthThrottleEntry>();

    public DbSet<SignInEvent> SignInEvents => Set<SignInEvent>();

    public DbSet<DistillSetting> DistillSettings => Set<DistillSetting>();

    public DbSet<BriefingMark> BriefingMarks => Set<BriefingMark>();

    public DbSet<LinkedDeviceKeyRow> LinkedDeviceKeys => Set<LinkedDeviceKeyRow>();

    public DbSet<ProfilePicture> ProfilePictures => Set<ProfilePicture>();

    public DbSet<SpeechSetting> SpeechSettings => Set<SpeechSetting>();

    public DbSet<SpeechGlossaryEntry> SpeechGlossaryEntries => Set<SpeechGlossaryEntry>();

    public DbSet<SenderBlockRule> SenderBlockRules => Set<SenderBlockRule>();

    public DbSet<ApprovedPrivateDestination> ApprovedPrivateDestinations => Set<ApprovedPrivateDestination>();

    public DbSet<AssistantMessage> AssistantMessages => Set<AssistantMessage>();

    public DbSet<AssistantActionLogEntry> AssistantActionLog => Set<AssistantActionLogEntry>();

    public DbSet<OwnerNotificationSetting> OwnerNotificationSettings => Set<OwnerNotificationSetting>();

    public DbSet<OwnerNotificationEvent> OwnerNotificationEvents => Set<OwnerNotificationEvent>();

    public DbSet<McpAccessToken> McpAccessTokens => Set<McpAccessToken>();

    public DbSet<McpSetting> McpSettings => Set<McpSetting>();

    public DbSet<MicrosoftSignInSetting> MicrosoftSignInSettings => Set<MicrosoftSignInSetting>();

    public DbSet<McpCallLogEntry> McpCallLog => Set<McpCallLogEntry>();

    public DbSet<ChannelSetupGuide> ChannelSetupGuides => Set<ChannelSetupGuide>();

    public DbSet<ChannelSetupChoice> ChannelSetupChoices => Set<ChannelSetupChoice>();

    public DbSet<ChannelVault> ChannelVaults => Set<ChannelVault>();

    public DbSet<VaultEntry> VaultEntries => Set<VaultEntry>();

    public DbSet<VaultDevice> VaultDevices => Set<VaultDevice>();

    public DbSet<SetupFallbackUse> SetupFallbackUses => Set<SetupFallbackUse>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDbFunction(typeof(PostgresFunctions).GetMethod(nameof(PostgresFunctions.Md5))!)
            .HasName(PostgresFunctions.Md5Name)
            .IsBuiltIn();

        modelBuilder.Entity<SourceAccount>(entity =>
        {
            entity.ToTable("source_account", table =>
            {
                table.HasCheckConstraint(SourceAccountCheckConstraints.KindPairName, SourceAccountCheckConstraints.KindPair);
                table.HasCheckConstraint(SourceAccountCheckConstraints.SlackIdsName, SourceAccountCheckConstraints.SlackIds);
                table.HasCheckConstraint(SourceAccountCheckConstraints.MailModeName, SourceAccountCheckConstraints.MailMode);
                table.HasCheckConstraint(SourceAccountCheckConstraints.TelegramIdsName, SourceAccountCheckConstraints.TelegramIds);
                table.HasCheckConstraint(SourceAccountCheckConstraints.LinkedDeviceModeName, SourceAccountCheckConstraints.LinkedDeviceMode);
                table.HasCheckConstraint(SourceAccountCheckConstraints.LinkedDeviceIdsName, SourceAccountCheckConstraints.LinkedDeviceIds);
                table.HasCheckConstraint(
                    SourceAccountCheckConstraints.LinkedDeviceNoBacklogName, SourceAccountCheckConstraints.LinkedDeviceNoBacklog);
                table.HasCheckConstraint(SourceAccountCheckConstraints.MastodonIdsName, SourceAccountCheckConstraints.MastodonIds);
                table.HasCheckConstraint(SourceAccountCheckConstraints.HackerNewsIdsName, SourceAccountCheckConstraints.HackerNewsIds);
                table.HasCheckConstraint(SourceAccountCheckConstraints.DiscourseIdsName, SourceAccountCheckConstraints.DiscourseIds);
                table.HasCheckConstraint(SourceAccountCheckConstraints.MisskeyIdsName, SourceAccountCheckConstraints.MisskeyIds);
            });
            entity.HasIndex(account => new { account.Kind, account.ExternalTeamId, account.ExternalUserId })
                .IsUnique()
                .HasFilter($"\"kind\" = {(int)SourceKind.Slack}");
            entity.HasIndex(account => new { account.Kind, account.ExternalUserId })
                .IsUnique()
                .HasFilter($"\"kind\" = {(int)SourceKind.Telegram}")
                .HasDatabaseName(SourceAccountCheckConstraints.TelegramUserIndexName);
            entity.HasIndex(account => new { account.Kind, account.ExternalUserId }, SourceAccountCheckConstraints.LinkedDeviceUserIndexName)
                .IsUnique()
                .HasFilter(SourceAccountCheckConstraints.LinkedDeviceUserFilter)
                .HasDatabaseName(SourceAccountCheckConstraints.LinkedDeviceUserIndexName);
            entity.HasIndex(account => new { account.Kind, account.Host, account.ExternalUserId }, SourceAccountCheckConstraints.MastodonUserIndexName)
                .IsUnique()
                .HasFilter(SourceAccountCheckConstraints.MastodonUserFilter)
                .HasDatabaseName(SourceAccountCheckConstraints.MastodonUserIndexName);
            entity.HasIndex(account => new { account.Kind, account.ExternalUserId }, SourceAccountCheckConstraints.HackerNewsUserIndexName)
                .IsUnique()
                .HasFilter(SourceAccountCheckConstraints.HackerNewsUserFilter)
                .HasDatabaseName(SourceAccountCheckConstraints.HackerNewsUserIndexName);
            entity.HasIndex(account => new { account.Kind, account.Host, account.ExternalUserId }, SourceAccountCheckConstraints.DiscourseUserIndexName)
                .IsUnique()
                .HasFilter(SourceAccountCheckConstraints.DiscourseUserFilter)
                .HasDatabaseName(SourceAccountCheckConstraints.DiscourseUserIndexName);
            entity.HasIndex(account => new { account.Kind, account.Host, account.ExternalUserId }, SourceAccountCheckConstraints.MisskeyUserIndexName)
                .IsUnique()
                .HasFilter(SourceAccountCheckConstraints.MisskeyUserFilter)
                .HasDatabaseName(SourceAccountCheckConstraints.MisskeyUserIndexName);
        });

        modelBuilder.Entity<ChatCursor>(entity =>
        {
            entity.ToTable("chat_cursor");
            entity.HasIndex(cursor => new { cursor.SourceAccountId, cursor.CursorKind, cursor.ConversationId, cursor.ThreadTs }).IsUnique();
            entity.HasOne<SourceAccount>()
                .WithMany()
                .HasForeignKey(cursor => cursor.SourceAccountId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<MessageRef>(entity =>
        {
            entity.ToTable("message_ref", table =>
            {
                table.HasCheckConstraint(MessageRefCheckConstraints.ExpiredHoldsNoTextName, MessageRefCheckConstraints.ExpiredHoldsNoText);
                table.HasCheckConstraint(
                    MessageRefCheckConstraints.ServiceKeyMatchesAuthenticityName, MessageRefCheckConstraints.ServiceKeyMatchesAuthenticity);
                table.HasCheckConstraint(
                    MessageRefCheckConstraints.ServiceReasonOnlyVerifiedName, MessageRefCheckConstraints.ServiceReasonOnlyVerified);
                table.HasCheckConstraint(
                    MessageRefCheckConstraints.ServiceAuthenticityKnownName, MessageRefCheckConstraints.ServiceAuthenticityKnown);
                table.HasCheckConstraint(
                    MessageRefCheckConstraints.FailedKeepsNoMessageIdName, MessageRefCheckConstraints.FailedKeepsNoMessageId);
                table.HasCheckConstraint(MessageRefCheckConstraints.LinkedDeviceExcludedName, MessageRefCheckConstraints.LinkedDeviceExcluded);
            });
            entity.HasIndex(message => new { message.SourceAccountId, message.ExternalId }).IsUnique();
            entity.HasOne<SourceAccount>()
                .WithMany()
                .HasForeignKey(message => message.SourceAccountId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<MessageNote>(entity =>
        {
            entity.ToTable("message_note", table =>
            {
                table.HasCheckConstraint(MessageNoteCheckConstraints.GistKindMatchesAiName, MessageNoteCheckConstraints.GistKindMatchesAi);
                table.HasCheckConstraint(
                    MessageNoteCheckConstraints.SourceReadUtcMatchesStateName, MessageNoteCheckConstraints.SourceReadUtcMatchesState);
            });
            entity.HasIndex(note => note.MessageRefId).IsUnique();
            entity.HasOne<MessageRef>()
                .WithMany()
                .HasForeignKey(note => note.MessageRefId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<LlmUsageDay>(entity =>
        {
            entity.ToTable("llm_usage_day");
            entity.HasKey(usage => usage.Day);
        });

        modelBuilder.Entity<LlmProviderSetting>(entity =>
        {
            entity.ToTable("llm_provider_setting");
            entity.HasIndex(provider => provider.ProviderId).IsUnique();
        });

        modelBuilder.Entity<LlmModelSetting>(entity =>
        {
            entity.ToTable("llm_model_setting");
            entity.HasIndex(model => model.ModelId).IsUnique();
            entity.HasIndex(model => model.IsDefault).IsUnique().HasFilter("\"is_default\" = true");
            entity.HasOne<LlmProviderSetting>()
                .WithMany()
                .HasForeignKey(model => model.ProviderId)
                .HasPrincipalKey(provider => provider.ProviderId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<LlmModelSyncLog>(entity =>
        {
            entity.ToTable("llm_model_sync_log");
            entity.HasIndex(log => log.SyncedUtc);
            entity.OwnsMany(log => log.ModelTestResults, results => results.ToJson());
        });

        modelBuilder.Entity<OwnerAccount>(entity =>
        {
            entity.ToTable("owner_account", table =>
            {
                table.HasCheckConstraint("ck_owner_account_single_row", $"id = {SingleRowIds.OwnerAccount}");
                table.HasCheckConstraint(OwnerSecondFactorTables.OwnerTotpName, OwnerSecondFactorTables.OwnerTotp);
            });
            entity.Property(owner => owner.Id).ValueGeneratedNever();
            entity.Ignore(owner => owner.HasTotp);
        });

        modelBuilder.Entity<OwnerRecoveryCode>(entity =>
        {
            entity.ToTable(OwnerSecondFactorTables.RecoveryCodeTable);
            entity.Property(code => code.Id).ValueGeneratedNever();
            entity.HasIndex(code => code.OwnerId).HasDatabaseName(OwnerSecondFactorTables.RecoveryCodeOwnerIndexName);
            entity.HasOne<OwnerAccount>()
                .WithMany()
                .HasForeignKey(code => code.OwnerId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<OwnerSession>(entity =>
        {
            entity.ToTable(OwnerSessionCheckConstraints.Table, table =>
            {
                table.HasCheckConstraint(OwnerSessionCheckConstraints.AuthMethodName, OwnerSessionCheckConstraints.AuthMethod);
                table.HasCheckConstraint(OwnerSessionCheckConstraints.DevicePlatformName, OwnerSessionCheckConstraints.DevicePlatform);
                table.HasCheckConstraint(OwnerSessionCheckConstraints.DeviceBrowserName, OwnerSessionCheckConstraints.DeviceBrowser);
                table.HasCheckConstraint(OwnerSessionCheckConstraints.ExpiryName, OwnerSessionCheckConstraints.Expiry);
                table.HasCheckConstraint(OwnerSessionCheckConstraints.TokenHashName, OwnerSessionCheckConstraints.TokenHash);
            });
            entity.Property(session => session.Id).ValueGeneratedNever();
            entity.Property(session => session.TokenHash).IsFixedLength();
            entity.HasIndex(session => session.TokenHash).IsUnique().HasDatabaseName(OwnerSessionCheckConstraints.TokenHashIndexName);
            entity.HasIndex(session => session.OwnerId).HasDatabaseName(OwnerSessionCheckConstraints.OwnerIndexName);
            entity.HasOne<OwnerAccount>()
                .WithMany()
                .HasForeignKey(session => session.OwnerId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<OwnerPasskey>(entity =>
        {
            entity.ToTable(OwnerPasskeyTables.Table, table => table.HasCheckConstraint(OwnerPasskeyTables.ValuesName, OwnerPasskeyTables.Values));
            entity.Property(passkey => passkey.Id).ValueGeneratedNever();
            entity.Property(passkey => passkey.AaGuid).HasColumnName(OwnerPasskeyTables.AaGuidColumn);
            entity.HasIndex(passkey => passkey.CredentialId).IsUnique().HasDatabaseName(OwnerPasskeyTables.CredentialIdIndexName);
            entity.HasIndex(passkey => passkey.OwnerId).HasDatabaseName(OwnerPasskeyTables.OwnerIndexName);
            entity.HasOne<OwnerAccount>()
                .WithMany()
                .HasForeignKey(passkey => passkey.OwnerId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<PendingSecurityChange>(entity =>
        {
            entity.ToTable(PendingSecurityChangeTables.Table, table =>
            {
                table.HasCheckConstraint(PendingSecurityChangeTables.KindName, PendingSecurityChangeTables.Kind);
                table.HasCheckConstraint(PendingSecurityChangeTables.TimesName, PendingSecurityChangeTables.Times);
            });
            entity.Property(change => change.Id).ValueGeneratedNever();
            entity.HasIndex(change => new { change.Kind, change.TargetId })
                .IsUnique()
                .HasDatabaseName(PendingSecurityChangeTables.KindTargetIndexName);
            entity.HasIndex(change => change.OwnerId).HasDatabaseName(PendingSecurityChangeTables.OwnerIndexName);
            entity.HasOne<OwnerAccount>()
                .WithMany()
                .HasForeignKey(change => change.OwnerId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<SignInCancelNotice>(entity =>
        {
            entity.ToTable(SignInCancelNoticeTables.Table, table =>
                table.HasCheckConstraint(SignInCancelNoticeTables.KindName, SignInCancelNoticeTables.Kind));
            entity.Property(notice => notice.Id).ValueGeneratedNever();
            entity.HasIndex(notice => notice.SessionId).HasDatabaseName(SignInCancelNoticeTables.SessionIndexName);
            entity.HasOne<OwnerSession>()
                .WithMany()
                .HasForeignKey(notice => notice.SessionId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<AuthThrottleEntry>(entity =>
        {
            entity.ToTable(SignInSecurityTables.ThrottleTable, table =>
                table.HasCheckConstraint(SignInSecurityTables.ThrottleCountsName, SignInSecurityTables.ThrottleCounts));
            entity.HasKey(entry => entry.Key);
        });

        modelBuilder.Entity<SignInEvent>(entity =>
        {
            entity.ToTable(SignInSecurityTables.EventTable, table =>
            {
                table.HasCheckConstraint(SignInSecurityTables.EventKindName, SignInSecurityTables.EventKind);
                table.HasCheckConstraint(SignInSecurityTables.EventOutcomeName, SignInSecurityTables.EventOutcome);
                table.HasCheckConstraint(SignInSecurityTables.EventMethodName, SignInSecurityTables.EventMethod);
                table.HasCheckConstraint(SignInSecurityTables.EventDevicePlatformName, SignInSecurityTables.EventDevicePlatform);
                table.HasCheckConstraint(SignInSecurityTables.EventDeviceBrowserName, SignInSecurityTables.EventDeviceBrowser);
            });
            entity.Property(entry => entry.Id).ValueGeneratedNever();
            entity.HasIndex(entry => entry.OccurredUtc).HasDatabaseName(SignInSecurityTables.EventOccurredIndexName);
        });

        modelBuilder.Entity<DistillSetting>(entity =>
        {
            entity.ToTable("distill_setting", table =>
                table.HasCheckConstraint("ck_distill_setting_single_row", $"id = {SingleRowIds.DistillSetting}"));
            entity.Property(setting => setting.Id).ValueGeneratedNever();
            entity.Property(setting => setting.AutoPollingEnabled).HasDefaultValue(true).HasSentinel(true);
            entity.Property(setting => setting.StartGreeting).HasConversion<short>();
            entity.Property(setting => setting.BriefingSentence).HasDefaultValue(true).HasSentinel(true);
        });

        modelBuilder.Entity<BriefingMark>(entity =>
        {
            entity.ToTable("briefing_mark", table =>
                table.HasCheckConstraint("ck_briefing_mark_single_row", $"id = {SingleRowIds.BriefingMark}"));
            entity.Property(mark => mark.Id).ValueGeneratedNever();
        });

        modelBuilder.Entity<AssistantMessage>(entity =>
        {
            entity.ToTable("assistant_message", table =>
                table.HasCheckConstraint(AssistantMessageCheckConstraints.ContentLengthName, AssistantMessageCheckConstraints.ContentLength));
            entity.Property(message => message.Id).ValueGeneratedNever();
            entity.HasIndex(message => message.CreatedUtc);
        });

        modelBuilder.Entity<AssistantActionLogEntry>(entity =>
        {
            entity.ToTable("assistant_action_log");
            entity.Property(entry => entry.Id).ValueGeneratedNever();
            entity.Property(entry => entry.Kind).HasConversion<short>();
            entity.Property(entry => entry.Origin).HasConversion<short>();
            entity.Property(entry => entry.Outcome).HasConversion<short>();
            entity.HasIndex(entry => entry.CreatedUtc);
        });

        modelBuilder.Entity<LinkedDeviceKeyRow>(entity =>
        {
            entity.ToTable("linked_device_key", table =>
                table.HasCheckConstraint("ck_linked_device_key_single_row", $"id = {SingleRowIds.LinkedDeviceKey}"));
            entity.Property(row => row.Id).ValueGeneratedNever();
        });

        modelBuilder.Entity<ProfilePicture>(entity =>
        {
            entity.ToTable("profile_picture", table =>
                table.HasCheckConstraint("ck_profile_picture_single_row", $"id = {SingleRowIds.ProfilePicture}"));
            entity.Property(picture => picture.Id).ValueGeneratedNever();
        });

        modelBuilder.Entity<SpeechSetting>(entity =>
        {
            entity.ToTable("speech_setting", table =>
            {
                table.HasCheckConstraint("ck_speech_setting_single_row", $"id = {SingleRowIds.SpeechSetting}");
                table.HasCheckConstraint(
                    "ck_speech_setting_reply_voice",
                    $"reply_voice IN ({string.Join(", ", SpeechVoiceIds.All.Select(voice => $"'{voice}'"))})");
            });
            entity.Property(setting => setting.Id).ValueGeneratedNever();
        });

        modelBuilder.Entity<SpeechGlossaryEntry>(entity =>
        {
            entity.ToTable("speech_glossary_entry");
            entity.Property(entry => entry.Id).ValueGeneratedNever();
        });

        modelBuilder.Entity<SenderBlockRule>(entity =>
        {
            entity.ToTable("sender_block_rule");
            entity.Property(rule => rule.Id).ValueGeneratedNever();
        });

        modelBuilder.Entity<ApprovedPrivateDestination>(entity =>
        {
            entity.ToTable("approved_private_destination");
            entity.Property(destination => destination.Id).ValueGeneratedNever();
        });

        modelBuilder.Entity<OwnerNotificationSetting>(entity =>
        {
            entity.ToTable(OwnerNotificationTables.SettingTable, table =>
            {
                table.HasCheckConstraint(
                    OwnerNotificationCheckConstraints.SettingSingleRowName, OwnerNotificationCheckConstraints.SettingSingleRow);
                table.HasCheckConstraint(
                    OwnerNotificationCheckConstraints.SettingLanguageName, OwnerNotificationCheckConstraints.SettingLanguage);
                table.HasCheckConstraint(
                    OwnerNotificationCheckConstraints.SettingChannelStateName, OwnerNotificationCheckConstraints.SettingChannelState);
                table.HasCheckConstraint(
                    OwnerNotificationCheckConstraints.SettingPairingName, OwnerNotificationCheckConstraints.SettingPairing);
            });
            entity.Property(setting => setting.Id).ValueGeneratedNever();
            entity.Property(setting => setting.TelegramEnabled).HasDefaultValue(false);
            entity.Property(setting => setting.Language).HasDefaultValue(OwnerNotificationLanguages.Default);
            entity.Property(setting => setting.ChannelState).HasDefaultValue(OwnerNotificationChannelState.NotConfigured);
        });

        modelBuilder.Entity<OwnerNotificationEvent>(entity =>
        {
            entity.ToTable(OwnerNotificationTables.EventTable, table =>
            {
                table.HasCheckConstraint(OwnerNotificationCheckConstraints.EventKindName, OwnerNotificationCheckConstraints.EventKind);
                table.HasCheckConstraint(
                    OwnerNotificationCheckConstraints.EventSubjectKeyName, OwnerNotificationCheckConstraints.EventSubjectKey);
            });
            entity.Property(row => row.Id).ValueGeneratedNever();
            entity.HasIndex(row => new { row.Kind, row.SubjectKey })
                .IsUnique()
                .HasFilter(OwnerNotificationCheckConstraints.OpenEventFilter)
                .HasDatabaseName(OwnerNotificationCheckConstraints.OpenEventIndexName);
        });

        modelBuilder.Entity<McpAccessToken>(entity =>
        {
            entity.ToTable(McpCheckConstraints.TableToken, table =>
            {
                table.HasCheckConstraint(McpCheckConstraints.TokenKindName, McpCheckConstraints.TokenKind);
                table.HasCheckConstraint(McpCheckConstraints.TokenAccessModeName, McpCheckConstraints.TokenAccessMode);
                table.HasCheckConstraint(McpCheckConstraints.TokenMaskingName, McpCheckConstraints.TokenMasking);
                table.HasCheckConstraint(McpCheckConstraints.TokenLabelName, McpCheckConstraints.TokenLabel);
                table.HasCheckConstraint(McpCheckConstraints.TokenExpiryName, McpCheckConstraints.TokenExpiry);
            });
            entity.Property(token => token.Id).ValueGeneratedNever();
            entity.Property(token => token.TokenHash).IsFixedLength();
            entity.HasIndex(token => token.TokenHash).IsUnique().HasDatabaseName(McpCheckConstraints.TokenHashIndexName);
            entity.HasOne<OwnerAccount>()
                .WithMany()
                .HasForeignKey(token => token.OwnerId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<McpSetting>(entity =>
        {
            entity.ToTable(McpCheckConstraints.TableSetting, table =>
                table.HasCheckConstraint(McpCheckConstraints.SettingSingleRowName, McpCheckConstraints.SettingSingleRow));
            entity.Property(setting => setting.Id).ValueGeneratedNever();
            entity.Property(setting => setting.Enabled).HasDefaultValue(false);
        });

        modelBuilder.Entity<MicrosoftSignInSetting>(entity =>
        {
            entity.ToTable(MicrosoftSignInCheckConstraints.TableSetting, table =>
            {
                table.HasCheckConstraint(MicrosoftSignInCheckConstraints.SettingSingleRowName, MicrosoftSignInCheckConstraints.SettingSingleRow);
                table.HasCheckConstraint(MicrosoftSignInCheckConstraints.SettingClientIdName, MicrosoftSignInCheckConstraints.SettingClientId);
            });
            entity.Property(setting => setting.Id).ValueGeneratedNever();
            entity.Property(setting => setting.ClientId).HasMaxLength(FieldLimits.MicrosoftClientIdLength);
        });

        modelBuilder.Entity<McpCallLogEntry>(entity =>
        {
            entity.ToTable(McpCheckConstraints.TableCallLog, table =>
            {
                table.HasCheckConstraint(McpCheckConstraints.CallLogMethodName, McpCheckConstraints.CallLogMethod);
                table.HasCheckConstraint(McpCheckConstraints.CallLogOutcomeName, McpCheckConstraints.CallLogOutcome);
                table.HasCheckConstraint(McpCheckConstraints.CallLogProtocolEraName, McpCheckConstraints.CallLogProtocolEra);
                table.HasCheckConstraint(McpCheckConstraints.CallLogSizesName, McpCheckConstraints.CallLogSizes);
            });
            entity.Property(entry => entry.Id).ValueGeneratedNever();
            entity.HasIndex(entry => entry.OccurredUtc).HasDatabaseName(McpCheckConstraints.CallLogOccurredIndexName);
            entity.HasIndex(entry => new { entry.TokenId, entry.OccurredUtc }).HasDatabaseName(McpCheckConstraints.CallLogTokenIndexName);
            entity.HasOne<McpAccessToken>()
                .WithMany()
                .HasForeignKey(entry => entry.TokenId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<ChannelSetupGuide>(entity =>
        {
            entity.ToTable(ChannelSetupCheckConstraints.TableGuide, table =>
            {
                table.HasCheckConstraint(ChannelSetupCheckConstraints.GuideSingleRowName, ChannelSetupCheckConstraints.GuideSingleRow);
                table.HasCheckConstraint(ChannelSetupCheckConstraints.GuideStateName, ChannelSetupCheckConstraints.GuideState);
            });
            entity.Property(guide => guide.Id).ValueGeneratedNever();
            entity.Ignore(guide => guide.Choices);
        });

        modelBuilder.Entity<ChannelSetupChoice>(entity =>
        {
            entity.ToTable(ChannelSetupCheckConstraints.TableChoice, table =>
                table.HasCheckConstraint(ChannelSetupCheckConstraints.ChoiceKindName, ChannelSetupCheckConstraints.ChoiceKind));
            entity.HasKey(choice => choice.Kind);
            entity.Property(choice => choice.Kind).ValueGeneratedNever();
        });

        modelBuilder.Entity<ChannelVault>(entity =>
        {
            entity.ToTable(VaultCheckConstraints.TableVault, table =>
            {
                table.HasCheckConstraint(VaultCheckConstraints.VaultSingleRowName, VaultCheckConstraints.VaultSingleRow);
                table.HasCheckConstraint(VaultCheckConstraints.VaultKeyMaterialName, VaultCheckConstraints.VaultKeyMaterial);
                table.HasCheckConstraint(VaultCheckConstraints.VaultPairingCodeName, VaultCheckConstraints.VaultPairingCode);
            });
            entity.Property(vault => vault.Id).ValueGeneratedNever();
            entity.Property(vault => vault.PairingCodeHash).IsFixedLength();
            entity.Ignore(vault => vault.IsInitialized);
        });

        modelBuilder.Entity<VaultEntry>(entity =>
        {
            entity.ToTable(VaultCheckConstraints.TableEntry, table =>
            {
                table.HasCheckConstraint(VaultCheckConstraints.EntryServiceKeyName, VaultCheckConstraints.EntryServiceKey);
                table.HasCheckConstraint(VaultCheckConstraints.EntryCiphertextName, VaultCheckConstraints.EntryCiphertext);
            });
            entity.Property(entry => entry.Id).ValueGeneratedNever();
            entity.HasIndex(entry => entry.ServiceKey).IsUnique().HasDatabaseName(VaultCheckConstraints.EntryServiceKeyIndexName);
        });

        modelBuilder.Entity<VaultDevice>(entity =>
        {
            entity.ToTable(VaultCheckConstraints.TableDevice, table =>
            {
                table.HasCheckConstraint(VaultCheckConstraints.DeviceNameName, VaultCheckConstraints.DeviceName);
                table.HasCheckConstraint(VaultCheckConstraints.DeviceOriginName, VaultCheckConstraints.DeviceOrigin);
            });
            entity.Property(device => device.Id).ValueGeneratedNever();
            entity.Property(device => device.TokenHash).IsFixedLength();
            entity.HasIndex(device => device.TokenHash).IsUnique().HasDatabaseName(VaultCheckConstraints.DeviceTokenHashIndexName);
        });

        modelBuilder.Entity<SetupFallbackUse>(entity =>
        {
            entity.ToTable(SetupFallbackCheckConstraints.TableUse, table =>
            {
                table.HasCheckConstraint(SetupFallbackCheckConstraints.UseKindName, SetupFallbackCheckConstraints.UseKind);
                table.HasCheckConstraint(SetupFallbackCheckConstraints.UseReasonName, SetupFallbackCheckConstraints.UseReason);
                table.HasCheckConstraint(SetupFallbackCheckConstraints.UseUsesName, SetupFallbackCheckConstraints.UseUses);
            });
            entity.Property(use => use.PlaybookKey).HasMaxLength(FieldLimits.SetupPlaybookKeyLength);
            entity.Property(use => use.Error).HasMaxLength(FieldLimits.SetupErrorLength);
            entity.HasIndex(use => new { use.Kind, use.PlaybookKey, use.Error, use.Reason })
                .IsUnique()
                .HasDatabaseName(SetupFallbackCheckConstraints.UseKeyIndexName);
        });
    }
}