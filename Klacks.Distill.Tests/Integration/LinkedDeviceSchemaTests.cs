// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Klacks.Distill.Tests.LinkedDevices;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// The database keeps the linked-device invariants of migration LinkedDeviceSources with plain SQL (no Distill code involved): a
/// WhatsApp or Signal row is always NotifyOnly, has a keyed own id and no backlog values, one Distill account per own key and kind,
/// a reference of either platform is always excluded from AI, the id key table holds one row at most, and notes get the notice None.
/// </summary>
[TestFixture]
public class LinkedDeviceSchemaTests
{
    private static readonly string ModeRefused = $"23514/{SourceAccountCheckConstraints.LinkedDeviceModeName}";
    private static readonly string OwnIdRefused = $"23514/{SourceAccountCheckConstraints.LinkedDeviceIdsName}";
    private static readonly string BacklogRefused = $"23514/{SourceAccountCheckConstraints.LinkedDeviceNoBacklogName}";
    private static readonly string SameKeyRefused = $"23505/{SourceAccountCheckConstraints.LinkedDeviceUserIndexName}";
    private static readonly string NotExcludedRefused = $"23514/{MessageRefCheckConstraints.LinkedDeviceExcludedName}";
    private const string SecondKeyRowRefused = "23514/ck_linked_device_key_single_row";
    private const string SameKeyRowRefused = "23505/pk_linked_device_key";

    [SetUp]
    public async Task SetUp() => await TestDatabase.ResetAsync();

    [TestCase(SourceKind.WhatsApp)]
    [TestCase(SourceKind.Signal)]
    public async Task A_valid_linked_device_row_is_stored(SourceKind kind)
    {
        await ExecuteAsync(InsertAccount(Guid.NewGuid(), kind, SourceProcessingMode.NotifyOnly, LinkedDeviceTestData.SelfKey));

        (await CountAsync("SELECT count(*)::int AS \"Value\" FROM source_account")).ShouldBe(1);
    }

    [TestCase(SourceKind.WhatsApp)]
    [TestCase(SourceKind.Signal)]
    public async Task A_linked_device_row_in_distill_mode_is_refused(SourceKind kind)
    {
        (await FailureOfAsync(InsertAccount(Guid.NewGuid(), kind, SourceProcessingMode.Distill, LinkedDeviceTestData.SelfKey)))
            .ShouldBe(ModeRefused);
    }

    [TestCase("4915112345678")]
    [TestCase("2x6xv2p3cr47agjdn44n6beher")]
    [TestCase("")]
    [TestCase("c0ffee00111142228333444455556666")]
    public async Task A_linked_device_row_without_a_keyed_own_id_is_refused(string ownId)
    {
        (await FailureOfAsync(InsertAccount(Guid.NewGuid(), SourceKind.WhatsApp, SourceProcessingMode.NotifyOnly, ownId)))
            .ShouldBe(OwnIdRefused);
    }

    [TestCase("chat_backlog_taken = 1")]
    [TestCase("chat_backlog_boundary_utc = now()")]
    [TestCase("chat_backlog_closed_utc = now()")]
    public async Task A_backlog_value_on_a_linked_device_row_is_refused(string assignment)
    {
        var id = Guid.NewGuid();
        await ExecuteAsync(InsertAccount(id, SourceKind.Signal, SourceProcessingMode.NotifyOnly, LinkedDeviceTestData.SelfKey));

        (await FailureOfAsync($"UPDATE source_account SET {assignment} WHERE id = '{id}'")).ShouldBe(BacklogRefused);
    }

    [Test]
    public async Task Two_accounts_of_one_kind_with_the_same_own_key_are_refused_but_one_per_kind_is_allowed()
    {
        await ExecuteAsync(InsertAccount(Guid.NewGuid(), SourceKind.WhatsApp, SourceProcessingMode.NotifyOnly, LinkedDeviceTestData.SelfKey));
        await ExecuteAsync(InsertAccount(Guid.NewGuid(), SourceKind.Signal, SourceProcessingMode.NotifyOnly, LinkedDeviceTestData.SelfKey));

        (await FailureOfAsync(InsertAccount(Guid.NewGuid(), SourceKind.WhatsApp, SourceProcessingMode.NotifyOnly, LinkedDeviceTestData.SelfKey)))
            .ShouldBe(SameKeyRefused);
    }

    [TestCase(SourceKind.WhatsApp, MessagePlatform.WhatsApp)]
    [TestCase(SourceKind.Signal, MessagePlatform.Signal)]
    public async Task A_linked_device_reference_that_is_not_excluded_from_ai_is_refused(SourceKind kind, MessagePlatform platform)
    {
        var account = Guid.NewGuid();
        await ExecuteAsync(InsertAccount(account, kind, SourceProcessingMode.NotifyOnly, LinkedDeviceTestData.SelfKey));

        (await FailureOfAsync(InsertRef(account, platform, excludedFromAi: false))).ShouldBe(NotExcludedRefused);
        await ExecuteAsync(InsertRef(account, platform, excludedFromAi: true));
    }

    [Test]
    public async Task The_id_key_table_holds_one_row_at_most()
    {
        await ExecuteAsync("INSERT INTO linked_device_key (id, protected_key, created_utc) VALUES (1, 'p', now())");

        (await FailureOfAsync("INSERT INTO linked_device_key (id, protected_key, created_utc) VALUES (2, 'p', now())")).ShouldBe(SecondKeyRowRefused);
        (await FailureOfAsync("INSERT INTO linked_device_key (id, protected_key, created_utc) VALUES (1, 'q', now())")).ShouldBe(SameKeyRowRefused);
    }

    [Test]
    public async Task A_note_without_a_notice_gets_none()
    {
        var account = Guid.NewGuid();
        await ExecuteAsync(InsertAccount(account, SourceKind.WhatsApp, SourceProcessingMode.NotifyOnly, LinkedDeviceTestData.SelfKey));
        var reference = await InsertRefReturningIdAsync(account);
        await ExecuteAsync(
            "INSERT INTO message_note (id, message_ref_id, topic, gist, importance, reason, language, created_utc, expires_utc, without_ai, gist_kind) " +
            $"VALUES (gen_random_uuid(), '{reference}', 'T', 'G', 4, 'R', 'und', now(), now(), true, {(int)NoteGistKind.Template})");

        (await CountAsync("SELECT notice AS \"Value\" FROM message_note")).ShouldBe((int)NoteNotice.None);
    }

    private static string InsertAccount(Guid id, SourceKind kind, SourceProcessingMode mode, string ownId) =>
        "INSERT INTO source_account (id, kind, auth_kind, display_name, host, port, use_ssl, user_name, protected_secret, folder, is_enabled, created_utc, external_user_id, processing_mode) " +
        $"VALUES ('{id}', {(int)kind}, {(int)SourceAuthKind.LinkedDevice}, 'L', '', 0, false, 'Owner (…42)', 'p', '', true, now(), '{ownId}', {(int)mode})";

    private static string InsertRef(Guid account, MessagePlatform platform, bool excludedFromAi) =>
        "INSERT INTO message_ref (id, source_account_id, external_id, platform, sender_name, sender_address, subject, received_utc, state, attempts, created_utc, chat_context, excluded_from_ai) " +
        $"VALUES (gen_random_uuid(), '{account}', '{LinkedDeviceTestData.AnnaKey}:{Guid.NewGuid():N}', {(int)platform}, 'A', '{LinkedDeviceTestData.AnnaKey}', 'A', now(), 1, 0, now(), {(int)ChatContext.DirectMessage}, {(excludedFromAi ? "true" : "false")})";

    private static async Task<Guid> InsertRefReturningIdAsync(Guid account)
    {
        var id = Guid.NewGuid();
        await ExecuteAsync(
            "INSERT INTO message_ref (id, source_account_id, external_id, platform, sender_name, sender_address, subject, received_utc, state, attempts, created_utc, chat_context, excluded_from_ai) " +
            $"VALUES ('{id}', '{account}', '{LinkedDeviceTestData.AnnaKey}:A1', {(int)MessagePlatform.WhatsApp}, 'A', '{LinkedDeviceTestData.AnnaKey}', 'A', now(), 1, 0, now(), {(int)ChatContext.DirectMessage}, true)");
        return id;
    }

    private static async Task ExecuteAsync(string sql)
    {
        await using var context = TestDatabase.CreateContext();
        await context.Database.ExecuteSqlRawAsync(sql);
    }

    private static async Task<int> CountAsync(string sql)
    {
        await using var context = TestDatabase.CreateContext();
        return await context.Database.SqlQueryRaw<int>(sql).SingleAsync();
    }

    private static async Task<string?> FailureOfAsync(string sql)
    {
        try
        {
            await ExecuteAsync(sql);
            return null;
        }
        catch (PostgresException exception)
        {
            return $"{exception.SqlState}/{exception.ConstraintName}";
        }
    }
}
