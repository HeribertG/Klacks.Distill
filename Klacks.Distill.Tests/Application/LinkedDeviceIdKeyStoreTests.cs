// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Infrastructure.LinkedDevices;
using Klacks.Distill.Api.Infrastructure.Security;
using Klacks.Distill.Tests.Integration;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// One random id key per installation: created on first use, protected, the same for every later caller, also for callers that race.
/// </summary>
[TestFixture]
public class LinkedDeviceIdKeyStoreTests
{
    private static readonly DateTime Now = new(2026, 11, 28, 9, 0, 0, DateTimeKind.Utc);

    private DataProtectionSecretProtector _protector = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _protector = new DataProtectionSecretProtector(new EphemeralDataProtectionProvider());
    }

    [Test]
    public async Task The_first_call_creates_a_32_byte_key_and_every_later_call_returns_it()
    {
        var first = await StoreAsync().GetAsync(CancellationToken.None);
        var second = await StoreAsync().GetAsync(CancellationToken.None);

        first.Length.ShouldBe(32);
        second.ShouldBe(first);
    }

    [Test]
    public async Task The_stored_value_is_protected()
    {
        var key = await StoreAsync().GetAsync(CancellationToken.None);

        await using var context = TestDatabase.CreateContext();
        var stored = await context.Database.SqlQueryRaw<string>("SELECT protected_key AS \"Value\" FROM linked_device_key").SingleAsync();
        stored.ShouldNotContain(Convert.ToBase64String(key));
        Convert.FromBase64String(_protector.Unprotect(stored)).ShouldBe(key);
    }

    [Test]
    public async Task Eight_racing_first_calls_all_get_the_same_key()
    {
        var keys = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => StoreAsync().GetAsync(CancellationToken.None)));

        keys.Select(Convert.ToBase64String).Distinct().Count().ShouldBe(1);
    }

    [Test]
    public async Task An_unreadable_stored_key_throws_without_its_value_in_the_message()
    {
        await using (var context = TestDatabase.CreateContext())
        {
            await context.Database.ExecuteSqlRawAsync("INSERT INTO linked_device_key (id, protected_key, created_utc) VALUES (1, 'garbage-7b1', now())");
        }

        var exception = await Should.ThrowAsync<InvalidOperationException>(() => StoreAsync().GetAsync(CancellationToken.None));
        exception.Message.ShouldNotContain("garbage-7b1");
    }

    private LinkedDeviceIdKeyStore StoreAsync() =>
        new(new LinkedDeviceKeyRepository(TestDatabase.CreateContext()), _protector, new FixedClock(Now));
}
