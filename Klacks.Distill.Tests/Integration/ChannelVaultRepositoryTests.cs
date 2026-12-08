// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// The channel vault against the test database: the single row is created once with a vault id, a pairing code is consumed once and is
/// burnt by an expiry or by five wrong attempts (each wrong attempt is counted before any comparison of another attempt can pass it, also
/// under concurrency), the wrapped key is stored only over the expected key version, an entry is reserved once
/// per service key and within the limit, a stored entry moves only to the next version, a reset starts a new vault, and the database
/// itself refuses a service key that is not listed, a nonce of the wrong length, weak key-derivation iterations and more wrong attempts
/// than allowed.
/// </summary>
[TestFixture]
public sealed class ChannelVaultRepositoryTests
{
    private const string HashA = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
    private const string HashB = "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb";
    private const string Instagram = "instagram";
    private const string Discord = "discord";
    private const int KdfIterations = 1_000_000;
    private const int CiphertextBytes = 32;
    private const int SmallLimit = 1;
    private const int RaceRounds = 10;
    private const int ParallelAttempts = 20;
    private const int OneMinute = 1;
    private const int ElevenMinutes = VaultDefaults.PairingCodeLifetimeMinutes + 1;
    private const int SecondRowId = 2;

    private static readonly DateTime First = new(2026, 12, 7, 10, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Later = First.AddHours(1);
    private static readonly DateTime CodeExpiry = First.AddMinutes(VaultDefaults.PairingCodeLifetimeMinutes);
    private static readonly byte[] Salt = new byte[VaultDefaults.SaltBytes];
    private static readonly byte[] WrapIv = new byte[VaultDefaults.IvBytes];
    private static readonly byte[] WrappedKey = new byte[VaultDefaults.WrappedKeyBytes];
    private static readonly byte[] EntryIv = new byte[VaultDefaults.IvBytes];
    private static readonly byte[] Ciphertext = new byte[CiphertextBytes];

    [SetUp]
    public Task SetUp() => TestDatabase.ResetAsync();

    [Test]
    public async Task Ensure_creates_the_single_row_once_with_a_vault_id()
    {
        await using var context = TestDatabase.CreateContext();
        var repository = new ChannelVaultRepository(context);

        var first = await repository.EnsureAsync(First, CancellationToken.None);
        var second = await repository.EnsureAsync(Later, CancellationToken.None);

        first.VaultId.ShouldNotBe(Guid.Empty);
        second.VaultId.ShouldBe(first.VaultId);
        first.KeyVersion.ShouldBe(0);
        first.IsInitialized.ShouldBeFalse();
        (await context.ChannelVaults.CountAsync()).ShouldBe(1);
    }

    [Test]
    public async Task Two_first_uses_at_the_same_moment_end_with_one_row_and_one_vault_id()
    {
        for (var round = 0; round < RaceRounds; round++)
        {
            await TestDatabase.ResetAsync();
            await using var firstContext = TestDatabase.CreateContext();
            await using var secondContext = TestDatabase.CreateContext();

            var vaults = await Task.WhenAll(
                new ChannelVaultRepository(firstContext).EnsureAsync(First, CancellationToken.None),
                new ChannelVaultRepository(secondContext).EnsureAsync(First, CancellationToken.None));

            vaults[0].VaultId.ShouldBe(vaults[1].VaultId);
            await using var check = TestDatabase.CreateContext();
            (await check.ChannelVaults.CountAsync()).ShouldBe(1);
        }
    }

    [Test]
    public async Task A_pairing_code_is_consumed_once()
    {
        await using var context = TestDatabase.CreateContext();
        var repository = new ChannelVaultRepository(context);
        await repository.SetPairingCodeAsync(HashA, CodeExpiry, First, CancellationToken.None);

        (await repository.ConsumePairingCodeAsync(HashA, First.AddMinutes(OneMinute), CancellationToken.None)).ShouldBeTrue();
        (await repository.ConsumePairingCodeAsync(HashA, First.AddMinutes(OneMinute), CancellationToken.None)).ShouldBeFalse();
    }

    [Test]
    public async Task An_expired_code_is_never_consumed_and_is_cleared()
    {
        await using var context = TestDatabase.CreateContext();
        var repository = new ChannelVaultRepository(context);
        await repository.SetPairingCodeAsync(HashA, CodeExpiry, First, CancellationToken.None);

        (await repository.ConsumePairingCodeAsync(HashA, First.AddMinutes(ElevenMinutes), CancellationToken.None)).ShouldBeFalse();

        (await repository.FindAsync(CancellationToken.None))!.PairingCodeHash.ShouldBeNull();
    }

    [Test]
    public async Task A_code_whose_expiry_equals_the_moment_is_expired()
    {
        await using var context = TestDatabase.CreateContext();
        var repository = new ChannelVaultRepository(context);
        await repository.SetPairingCodeAsync(HashA, CodeExpiry, First, CancellationToken.None);

        (await repository.ConsumePairingCodeAsync(HashA, CodeExpiry, CancellationToken.None)).ShouldBeFalse();
    }

    [Test]
    public async Task Five_wrong_attempts_burn_the_code()
    {
        await using var context = TestDatabase.CreateContext();
        var repository = new ChannelVaultRepository(context);
        await repository.SetPairingCodeAsync(HashA, CodeExpiry, First, CancellationToken.None);
        var now = First.AddMinutes(OneMinute);

        for (var attempt = 0; attempt < VaultDefaults.MaxPairingFailures; attempt++)
        {
            (await repository.ConsumePairingCodeAsync(HashB, now, CancellationToken.None)).ShouldBeFalse();
        }

        (await repository.ConsumePairingCodeAsync(HashA, now, CancellationToken.None)).ShouldBeFalse();
        var vault = await repository.FindAsync(CancellationToken.None);
        vault!.PairingCodeFailures.ShouldBe(0);
        vault.PairingCodeHash.ShouldBeNull();
        vault.PairingCodeExpiresUtc.ShouldBeNull();
    }

    [Test]
    public async Task Four_wrong_attempts_leave_the_code_usable()
    {
        await using var context = TestDatabase.CreateContext();
        var repository = new ChannelVaultRepository(context);
        await repository.SetPairingCodeAsync(HashA, CodeExpiry, First, CancellationToken.None);
        var now = First.AddMinutes(OneMinute);

        for (var attempt = 0; attempt < VaultDefaults.MaxPairingFailures - 1; attempt++)
        {
            (await repository.ConsumePairingCodeAsync(HashB, now, CancellationToken.None)).ShouldBeFalse();
        }

        (await repository.ConsumePairingCodeAsync(HashA, now, CancellationToken.None)).ShouldBeTrue();
    }

    [Test]
    public async Task A_right_guess_sent_while_the_fifth_wrong_attempt_runs_is_refused()
    {
        await using (var seedContext = TestDatabase.CreateContext())
        {
            var seed = new ChannelVaultRepository(seedContext);
            await seed.SetPairingCodeAsync(HashA, CodeExpiry, First, CancellationToken.None);
            for (var attempt = 0; attempt < VaultDefaults.MaxPairingFailures - 1; attempt++)
            {
                (await seed.ConsumePairingCodeAsync(HashB, First.AddMinutes(OneMinute), CancellationToken.None)).ShouldBeFalse();
            }
        }

        bool? rightGuess = null;
        var interceptor = new AfterFirstUpdateInterceptor(async () =>
        {
            await using var otherContext = TestDatabase.CreateContext();
            rightGuess = await new ChannelVaultRepository(otherContext)
                .ConsumePairingCodeAsync(HashA, First.AddMinutes(OneMinute), CancellationToken.None);
        });
        await using var fifthContext = new DistillDbContext(TestDatabase.CreateOptionsBuilder().AddInterceptors(interceptor).Options);

        (await new ChannelVaultRepository(fifthContext).ConsumePairingCodeAsync(HashB, First.AddMinutes(OneMinute), CancellationToken.None))
            .ShouldBeFalse();

        interceptor.Fired.ShouldBeTrue();
        rightGuess.ShouldBe(false);
        (await new ChannelVaultRepository(fifthContext).FindAsync(CancellationToken.None))!.PairingCodeHash.ShouldBeNull();
    }

    [Test]
    public async Task Twenty_wrong_attempts_at_the_same_moment_burn_the_code_and_a_right_guess_afterwards_fails()
    {
        for (var round = 0; round < RaceRounds; round++)
        {
            await TestDatabase.ResetAsync();
            await using (var seedContext = TestDatabase.CreateContext())
            {
                await new ChannelVaultRepository(seedContext).SetPairingCodeAsync(HashA, CodeExpiry, First, CancellationToken.None);
            }

            var contexts = Enumerable.Range(0, ParallelAttempts).Select(_ => TestDatabase.CreateContext()).ToList();
            try
            {
                var results = await Task.WhenAll(contexts.Select(context =>
                    new ChannelVaultRepository(context).ConsumePairingCodeAsync(HashB, First.AddMinutes(OneMinute), CancellationToken.None)));

                results.ShouldAllBe(result => !result);
            }
            finally
            {
                foreach (var context in contexts)
                {
                    await context.DisposeAsync();
                }
            }

            await using var check = TestDatabase.CreateContext();
            var repository = new ChannelVaultRepository(check);
            var vault = await repository.FindAsync(CancellationToken.None);
            vault!.PairingCodeHash.ShouldBeNull();
            vault.PairingCodeFailures.ShouldBe(0);
            (await repository.ConsumePairingCodeAsync(HashA, First.AddMinutes(OneMinute), CancellationToken.None)).ShouldBeFalse();
        }
    }

    [Test]
    public async Task A_code_that_already_has_the_allowed_wrong_attempts_is_never_consumed_even_with_the_right_hash()
    {
        await using var context = TestDatabase.CreateContext();
        var repository = new ChannelVaultRepository(context);
        await repository.SetPairingCodeAsync(HashA, CodeExpiry, First, CancellationToken.None);
        await context.Database.ExecuteSqlRawAsync($"UPDATE channel_vault SET pairing_code_failures = {VaultDefaults.MaxPairingFailures}");

        (await repository.ConsumePairingCodeAsync(HashA, First.AddMinutes(OneMinute), CancellationToken.None)).ShouldBeFalse();
    }

    [Test]
    public async Task A_wrong_attempt_without_a_waiting_code_counts_nothing()
    {
        await using var context = TestDatabase.CreateContext();
        var repository = new ChannelVaultRepository(context);
        await repository.EnsureAsync(First, CancellationToken.None);

        (await repository.ConsumePairingCodeAsync(HashB, First, CancellationToken.None)).ShouldBeFalse();

        (await repository.FindAsync(CancellationToken.None))!.PairingCodeFailures.ShouldBe(0);
    }

    [Test]
    public async Task A_new_code_replaces_the_old_one_and_resets_the_failures()
    {
        await using var context = TestDatabase.CreateContext();
        var repository = new ChannelVaultRepository(context);
        await repository.SetPairingCodeAsync(HashA, CodeExpiry, First, CancellationToken.None);
        await repository.ConsumePairingCodeAsync(HashB, First.AddMinutes(OneMinute), CancellationToken.None);
        (await repository.FindAsync(CancellationToken.None))!.PairingCodeFailures.ShouldBe(1);

        await repository.SetPairingCodeAsync(HashB, CodeExpiry.AddHours(1), Later, CancellationToken.None);

        var vault = await repository.FindAsync(CancellationToken.None);
        vault!.PairingCodeFailures.ShouldBe(0);
        vault.PairingCodeHash.ShouldBe(HashB);
        (await repository.ConsumePairingCodeAsync(HashA, Later, CancellationToken.None)).ShouldBeFalse();
    }

    [Test]
    public async Task The_key_is_stored_only_with_the_expected_version()
    {
        await using var context = TestDatabase.CreateContext();
        var repository = new ChannelVaultRepository(context);
        await repository.EnsureAsync(First, CancellationToken.None);

        (await repository.SetKeyAsync(0, KdfIterations, Salt, WrapIv, WrappedKey, First, CancellationToken.None)).ShouldBeTrue();
        var afterFirst = await repository.FindAsync(CancellationToken.None);
        afterFirst!.KeyVersion.ShouldBe(1);
        afterFirst.IsInitialized.ShouldBeTrue();
        afterFirst.KdfIterations.ShouldBe(KdfIterations);

        (await repository.SetKeyAsync(0, KdfIterations, Salt, WrapIv, WrappedKey, Later, CancellationToken.None)).ShouldBeFalse();
        (await repository.SetKeyAsync(1, KdfIterations, Salt, WrapIv, WrappedKey, Later, CancellationToken.None)).ShouldBeTrue();
        (await repository.FindAsync(CancellationToken.None))!.KeyVersion.ShouldBe(2);
    }

    [Test]
    public async Task A_reservation_is_refused_for_a_taken_key()
    {
        await using var context = TestDatabase.CreateContext();
        var repository = new ChannelVaultRepository(context);

        (await repository.ReserveEntryAsync(NewEntry(Instagram), VaultDefaults.MaxEntries, CancellationToken.None))
            .ShouldBe(ReserveVaultEntryResult.Reserved);
        (await repository.ReserveEntryAsync(NewEntry(Instagram), VaultDefaults.MaxEntries, CancellationToken.None))
            .ShouldBe(ReserveVaultEntryResult.ServiceKeyTaken);

        var entries = await repository.ListEntriesAsync(CancellationToken.None);
        entries.Count.ShouldBe(1);
        entries[0].Version.ShouldBe(0);
        entries[0].Iv.ShouldBeNull();
        entries[0].Ciphertext.ShouldBeNull();
    }

    [Test]
    public async Task A_reservation_beyond_the_limit_is_refused()
    {
        await using var context = TestDatabase.CreateContext();
        var repository = new ChannelVaultRepository(context);
        await repository.ReserveEntryAsync(NewEntry(Instagram), SmallLimit, CancellationToken.None);

        (await repository.ReserveEntryAsync(NewEntry(Discord), SmallLimit, CancellationToken.None))
            .ShouldBe(ReserveVaultEntryResult.TooManyEntries);

        (await repository.ListEntriesAsync(CancellationToken.None)).Count.ShouldBe(1);
    }

    [Test]
    public async Task Two_reservations_of_one_key_at_the_same_moment_end_with_one_entry()
    {
        for (var round = 0; round < RaceRounds; round++)
        {
            await TestDatabase.ResetAsync();
            await using var firstContext = TestDatabase.CreateContext();
            await using var secondContext = TestDatabase.CreateContext();

            var results = await Task.WhenAll(
                new ChannelVaultRepository(firstContext).ReserveEntryAsync(NewEntry(Instagram), VaultDefaults.MaxEntries, CancellationToken.None),
                new ChannelVaultRepository(secondContext).ReserveEntryAsync(NewEntry(Instagram), VaultDefaults.MaxEntries, CancellationToken.None));

            results.Count(result => result == ReserveVaultEntryResult.Reserved).ShouldBe(1);
            results.Count(result => result == ReserveVaultEntryResult.ServiceKeyTaken).ShouldBe(1);
            await using var check = TestDatabase.CreateContext();
            (await check.VaultEntries.CountAsync()).ShouldBe(1);
        }
    }

    [Test]
    public async Task Every_listed_service_key_can_be_reserved()
    {
        await using var context = TestDatabase.CreateContext();
        var repository = new ChannelVaultRepository(context);

        foreach (var key in VaultServiceKeys.All)
        {
            (await repository.ReserveEntryAsync(NewEntry(key), VaultDefaults.MaxEntries, CancellationToken.None))
                .ShouldBe(ReserveVaultEntryResult.Reserved);
        }

        (await repository.ListEntriesAsync(CancellationToken.None)).Count.ShouldBe(VaultServiceKeys.All.Count);
    }

    [Test]
    public async Task An_entry_is_stored_only_as_the_next_version()
    {
        await using var context = TestDatabase.CreateContext();
        var repository = new ChannelVaultRepository(context);
        var entry = NewEntry(Instagram);
        await repository.ReserveEntryAsync(entry, VaultDefaults.MaxEntries, CancellationToken.None);

        (await repository.StoreEntryAsync(entry.Id, 1, EntryIv, Ciphertext, Later, CancellationToken.None)).ShouldBe(StoreVaultEntryResult.Stored);
        (await repository.StoreEntryAsync(entry.Id, 1, EntryIv, Ciphertext, Later, CancellationToken.None)).ShouldBe(StoreVaultEntryResult.VersionConflict);
        (await repository.StoreEntryAsync(entry.Id, 3, EntryIv, Ciphertext, Later, CancellationToken.None)).ShouldBe(StoreVaultEntryResult.VersionConflict);
        (await repository.StoreEntryAsync(Guid.NewGuid(), 1, EntryIv, Ciphertext, Later, CancellationToken.None)).ShouldBe(StoreVaultEntryResult.NotFound);
        (await repository.StoreEntryAsync(entry.Id, 2, EntryIv, Ciphertext, Later, CancellationToken.None)).ShouldBe(StoreVaultEntryResult.Stored);

        var stored = (await repository.ListEntriesAsync(CancellationToken.None)).Single();
        stored.Version.ShouldBe(2);
        stored.Iv.ShouldBe(EntryIv);
        stored.Ciphertext.ShouldBe(Ciphertext);
        stored.UpdatedUtc.ShouldBe(Later);
    }

    [Test]
    public async Task An_entry_is_deleted_by_its_id_only()
    {
        await using var context = TestDatabase.CreateContext();
        var repository = new ChannelVaultRepository(context);
        var entry = NewEntry(Instagram);
        await repository.ReserveEntryAsync(entry, VaultDefaults.MaxEntries, CancellationToken.None);

        (await repository.DeleteEntryAsync(Guid.NewGuid(), CancellationToken.None)).ShouldBeFalse();
        (await repository.DeleteEntryAsync(entry.Id, CancellationToken.None)).ShouldBeTrue();

        (await repository.ListEntriesAsync(CancellationToken.None)).ShouldBeEmpty();
    }

    [Test]
    public async Task The_entries_are_listed_oldest_first()
    {
        await using var context = TestDatabase.CreateContext();
        var repository = new ChannelVaultRepository(context);
        await repository.ReserveEntryAsync(NewEntry(Discord, Later), VaultDefaults.MaxEntries, CancellationToken.None);
        await repository.ReserveEntryAsync(NewEntry(Instagram, First), VaultDefaults.MaxEntries, CancellationToken.None);

        (await repository.ListEntriesAsync(CancellationToken.None)).Select(entry => entry.ServiceKey).ShouldBe([Instagram, Discord]);
    }

    [Test]
    public async Task Reset_removes_the_vault_and_every_entry_and_the_next_use_has_a_new_vault_id()
    {
        await using var context = TestDatabase.CreateContext();
        var repository = new ChannelVaultRepository(context);
        var before = await repository.EnsureAsync(First, CancellationToken.None);
        await repository.SetKeyAsync(0, KdfIterations, Salt, WrapIv, WrappedKey, First, CancellationToken.None);
        await repository.ReserveEntryAsync(NewEntry(Instagram), VaultDefaults.MaxEntries, CancellationToken.None);

        await repository.ResetAsync(CancellationToken.None);

        (await repository.FindAsync(CancellationToken.None)).ShouldBeNull();
        (await repository.ListEntriesAsync(CancellationToken.None)).ShouldBeEmpty();
        var after = await repository.EnsureAsync(Later, CancellationToken.None);
        after.VaultId.ShouldNotBe(before.VaultId);
        after.KeyVersion.ShouldBe(0);
        after.IsInitialized.ShouldBeFalse();
    }

    [Test]
    public async Task The_database_refuses_an_entry_with_a_service_key_that_is_not_listed()
    {
        await using var context = TestDatabase.CreateContext();

        await ShouldViolateAsync(
            context,
            "INSERT INTO vault_entry (id, service_key, version, created_utc, updated_utc) VALUES (gen_random_uuid(), 'telegram', 0, now(), now())",
            VaultCheckConstraints.EntryServiceKeyName);
    }

    [Test]
    public async Task The_database_refuses_a_stored_entry_with_a_nonce_of_the_wrong_length()
    {
        await using var context = TestDatabase.CreateContext();

        await ShouldViolateAsync(
            context,
            "INSERT INTO vault_entry (id, service_key, version, iv, ciphertext, created_utc, updated_utc) VALUES "
            + "(gen_random_uuid(), 'github', 1, decode(repeat('00', 11), 'hex'), decode(repeat('00', 32), 'hex'), now(), now())",
            VaultCheckConstraints.EntryCiphertextName);
    }

    [Test]
    public async Task The_database_refuses_a_stored_entry_without_a_nonce_or_without_ciphertext()
    {
        await using var context = TestDatabase.CreateContext();

        await ShouldViolateAsync(
            context,
            "INSERT INTO vault_entry (id, service_key, version, created_utc, updated_utc) VALUES (gen_random_uuid(), 'github', 1, now(), now())",
            VaultCheckConstraints.EntryCiphertextName);
        await ShouldViolateAsync(
            context,
            "INSERT INTO vault_entry (id, service_key, version, iv, created_utc, updated_utc) VALUES "
            + "(gen_random_uuid(), 'github', 1, decode(repeat('00', 12), 'hex'), now(), now())",
            VaultCheckConstraints.EntryCiphertextName);
    }

    [Test]
    public async Task The_database_refuses_a_reserved_entry_that_carries_ciphertext()
    {
        await using var context = TestDatabase.CreateContext();

        await ShouldViolateAsync(
            context,
            "INSERT INTO vault_entry (id, service_key, version, iv, ciphertext, created_utc, updated_utc) VALUES "
            + "(gen_random_uuid(), 'github', 0, decode(repeat('00', 12), 'hex'), decode(repeat('00', 32), 'hex'), now(), now())",
            VaultCheckConstraints.EntryCiphertextName);
    }

    [Test]
    public async Task The_database_refuses_a_ciphertext_beyond_the_size_range()
    {
        await using var context = TestDatabase.CreateContext();

        await ShouldViolateAsync(
            context,
            "INSERT INTO vault_entry (id, service_key, version, iv, ciphertext, created_utc, updated_utc) VALUES "
            + $"(gen_random_uuid(), 'github', 1, decode(repeat('00', {VaultDefaults.IvBytes}), 'hex'), "
            + $"decode(repeat('00', {VaultDefaults.MaxEntryCiphertextBytes + 1}), 'hex'), now(), now())",
            VaultCheckConstraints.EntryCiphertextName);
    }

    [Test]
    public async Task The_database_refuses_weak_key_derivation_iterations()
    {
        await using var context = TestDatabase.CreateContext();

        await ShouldViolateAsync(
            context,
            "INSERT INTO channel_vault (id, vault_id, key_version, kdf_iterations, kdf_salt, wrap_iv, wrapped_key, pairing_code_failures, created_utc, updated_utc) "
            + $"VALUES ({SingleRowIds.ChannelVault}, gen_random_uuid(), 1, {VaultDefaults.MinKdfIterations - 1}, decode(repeat('00', {VaultDefaults.SaltBytes}), 'hex'), "
            + $"decode(repeat('00', {VaultDefaults.IvBytes}), 'hex'), decode(repeat('00', {VaultDefaults.WrappedKeyBytes}), 'hex'), 0, now(), now())",
            VaultCheckConstraints.VaultKeyMaterialName);
    }

    [Test]
    public async Task The_database_refuses_a_key_version_without_key_material()
    {
        await using var context = TestDatabase.CreateContext();

        await ShouldViolateAsync(
            context,
            "INSERT INTO channel_vault (id, vault_id, key_version, pairing_code_failures, created_utc, updated_utc) "
            + $"VALUES ({SingleRowIds.ChannelVault}, gen_random_uuid(), 1, 0, now(), now())",
            VaultCheckConstraints.VaultKeyMaterialName);
    }

    [Test]
    public async Task The_database_refuses_a_second_vault_row()
    {
        await using var context = TestDatabase.CreateContext();

        await ShouldViolateAsync(
            context,
            "INSERT INTO channel_vault (id, vault_id, key_version, pairing_code_failures, created_utc, updated_utc) "
            + $"VALUES ({SecondRowId}, gen_random_uuid(), 0, 0, now(), now())",
            VaultCheckConstraints.VaultSingleRowName);
    }

    [Test]
    public async Task The_database_refuses_more_wrong_attempts_than_allowed()
    {
        await using var context = TestDatabase.CreateContext();

        await ShouldViolateAsync(
            context,
            "INSERT INTO channel_vault (id, vault_id, key_version, pairing_code_failures, created_utc, updated_utc) "
            + $"VALUES ({SingleRowIds.ChannelVault}, gen_random_uuid(), 0, {VaultDefaults.MaxPairingFailures + 1}, now(), now())",
            VaultCheckConstraints.VaultPairingCodeName);
    }

    [Test]
    public async Task The_database_refuses_a_pairing_code_hash_without_an_expiry()
    {
        await using var context = TestDatabase.CreateContext();

        await ShouldViolateAsync(
            context,
            "INSERT INTO channel_vault (id, vault_id, key_version, pairing_code_hash, pairing_code_failures, created_utc, updated_utc) "
            + $"VALUES ({SingleRowIds.ChannelVault}, gen_random_uuid(), 0, '{HashA}', 0, now(), now())",
            VaultCheckConstraints.VaultPairingCodeName);
    }

    [Test]
    public async Task A_second_entry_for_one_service_key_is_refused_by_the_unique_index()
    {
        const string insert =
            "INSERT INTO vault_entry (id, service_key, version, created_utc, updated_utc) VALUES (gen_random_uuid(), 'github', 0, now(), now())";
        await using var context = TestDatabase.CreateContext();
        await context.Database.ExecuteSqlRawAsync(insert);

        var failure = await Should.ThrowAsync<PostgresException>(() => context.Database.ExecuteSqlRawAsync(insert));

        failure.SqlState.ShouldBe(PostgresErrorCodes.UniqueViolation);
        failure.ConstraintName.ShouldBe(VaultCheckConstraints.EntryServiceKeyIndexName);
    }

    private static VaultEntry NewEntry(string serviceKey, DateTime? createdUtc = null) =>
        new() { Id = Guid.NewGuid(), ServiceKey = serviceKey, Version = 0, CreatedUtc = createdUtc ?? First, UpdatedUtc = createdUtc ?? First };

    private static async Task ShouldViolateAsync(DistillDbContext context, string sql, string constraintName)
    {
        var failure = await Should.ThrowAsync<PostgresException>(() => context.Database.ExecuteSqlRawAsync(sql));

        failure.SqlState.ShouldBe(PostgresErrorCodes.CheckViolation);
        failure.ConstraintName.ShouldBe(constraintName);
    }
}
