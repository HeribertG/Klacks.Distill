// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Shouldly;

namespace Klacks.Distill.Tests.Domain;

/// <summary>
/// Which counters a way counts on, and the address key: IPv4 as it is, an IPv4-mapped IPv6 address as IPv4, IPv6 cut to its /64
/// network (the anonymous cancel to its /48 network), and an unknown or unreadable address in one shared bucket. The password way counts on the whole way and the address
/// and escalates only in the internet mode; the password change counts on its session alone.
/// </summary>
[TestFixture]
public class AuthThrottleCountersTests
{
    private static readonly DateTime Moment = new(2026, 12, 11, 9, 0, 0, DateTimeKind.Utc);

    [TestCase("203.0.113.7", "pw:ip:203.0.113.7")]
    [TestCase("::ffff:203.0.113.7", "pw:ip:203.0.113.7")]
    [TestCase("2001:db8:1:2:aaaa:bbbb:cccc:dddd", "pw:ip:2001:db8:1:2::/64")]
    [TestCase("2001:db8:1:2::1", "pw:ip:2001:db8:1:2::/64")]
    [TestCase("fe80::1%3", "pw:ip:fe80::/64")]
    [TestCase(null, "pw:ip:unknown")]
    [TestCase("", "pw:ip:unknown")]
    [TestCase("not-an-address", "pw:ip:unknown")]
    public void The_address_key_names_the_address_or_its_network(string? ip, string expected)
    {
        var key = AuthThrottleCounters.AddressKey(ip);

        key.ShouldBe(expected);
        key.Length.ShouldBeLessThanOrEqualTo(AuthThrottleDefaults.KeyLength);
    }

    [Test]
    public void Two_addresses_of_one_ipv6_network_share_a_counter_and_two_networks_do_not()
    {
        AuthThrottleCounters.AddressKey("2001:db8:0:1::5").ShouldBe(AuthThrottleCounters.AddressKey("2001:db8:0:1:ffff::9"));
        AuthThrottleCounters.AddressKey("2001:db8:0:1::5").ShouldNotBe(AuthThrottleCounters.AddressKey("2001:db8:0:2::5"));
    }

    [Test]
    public void The_password_way_counts_on_the_whole_way_and_the_address_and_escalates_only_in_the_internet_mode()
    {
        var internet = AuthThrottleCounters.ForPassword("203.0.113.7", DeploymentMode.Internet);
        var local = AuthThrottleCounters.ForPassword("203.0.113.7", DeploymentMode.Local);

        internet.Select(counter => counter.Scope).ShouldBe([AuthThrottleScope.PasswordPath, AuthThrottleScope.Address]);
        local.Select(counter => counter.Key).ShouldBe(internet.Select(counter => counter.Key));
        internet[0].Key.ShouldBe(AuthThrottleCounters.PasswordPathKey);
        internet[0].Policy.Escalates.ShouldBeTrue();
        local[0].Policy.Escalates.ShouldBeFalse();
        local[0].Policy.MaxLock.ShouldBe(TimeSpan.FromMinutes(AuthThrottleDefaults.PasswordPathFirstLockMinutes));
        local[0].Policy.MaxFailures.ShouldBe(internet[0].Policy.MaxFailures);
        local[0].Policy.Window.ShouldBe(internet[0].Policy.Window);
    }

    [Test]
    public void The_password_change_counts_on_its_session_alone()
    {
        var session = Guid.NewGuid();

        var counter = AuthThrottleCounters.ForPasswordChange(session).ShouldHaveSingleItem();

        counter.Scope.ShouldBe(AuthThrottleScope.PasswordChange);
        counter.Key.ShouldBe(AuthThrottleCounters.PasswordChangeKeyPrefix + session.ToString("N"));
        counter.Key.Length.ShouldBeLessThanOrEqualTo(AuthThrottleDefaults.KeyLength);
        AuthThrottleCounters.ForPasswordChange(Guid.NewGuid())[0].Key.ShouldNotBe(counter.Key);
    }

    [Test]
    public void The_recovery_way_has_its_own_address_counter_and_whole_way_counter()
    {
        var address = AuthThrottleCounters.ForRecoveryAddress("203.0.113.7");

        address.Key.ShouldBe("rc:ip:203.0.113.7");
        address.Key.ShouldNotBe(AuthThrottleCounters.AddressKey("203.0.113.7"));
        address.Scope.ShouldBe(AuthThrottleScope.RecoveryAddress);
        AuthThrottleCounters.ForRecoveryAddress("2001:db8:1:2::9").Key.ShouldBe("rc:ip:2001:db8:1:2::/64");
        AuthThrottleCounters.ForRecoveryAddress(null).Key.ShouldBe("rc:ip:unknown");
        AuthThrottleCounters.RecoveryPath.Key.ShouldBe("rc:global");
        AuthThrottleCounters.RecoveryPath.Scope.ShouldBe(AuthThrottleScope.RecoveryPath);
        AuthThrottleCounters.RecoveryPath.Policy.Escalates.ShouldBeFalse();
        AuthThrottleCounters.RecoveryPath.Policy.Lock.ShouldBe(TimeSpan.FromHours(AuthThrottleDefaults.RecoveryPathLockHours));
        AuthThrottleCounters.RecoveryPath.Policy.MaxFailures.ShouldBe(AuthThrottleDefaults.RecoveryPathMaxFailures);
    }

    [Test]
    public void The_shadow_of_the_recovery_way_has_its_own_key_never_locks_and_is_swept_like_the_recovery_way()
    {
        var shadow = AuthThrottleCounters.RecoveryPathShadow;
        var entry = new AuthThrottleEntry { Key = shadow.Key, WindowStartUtc = Moment };

        shadow.Key.ShouldBe("rc:shadow");
        shadow.Key.ShouldNotBe(AuthThrottleCounters.RecoveryPath.Key);
        shadow.Policy.Escalates.ShouldBeFalse();
        shadow.Policy.Window.ShouldBe(AuthThrottleCounters.RecoveryPath.Policy.Window);
        for (var attempt = 0; attempt < AuthThrottleDefaults.RecoveryPathMaxFailures * 100; attempt++)
        {
            AuthThrottleRules.CountFailure(entry, shadow.Policy, Moment).ShouldBeFalse();
        }

        entry.LockedUntilUtc.ShouldBeNull();
        entry.LockLevel.ShouldBe(0);
        AuthThrottleRules.RemainingLock(entry, Moment).ShouldBeNull();
    }

    [Test]
    public void The_step_up_counts_on_its_session_alone()
    {
        var session = Guid.NewGuid();

        var counter = AuthThrottleCounters.ForStepUp(session).ShouldHaveSingleItem();

        counter.Key.ShouldBe("stepup:session:" + session.ToString("N"));
        counter.Scope.ShouldBe(AuthThrottleScope.StepUp);
        counter.Key.Length.ShouldBeLessThanOrEqualTo(AuthThrottleDefaults.KeyLength);
        counter.Policy.MaxFailures.ShouldBe(AuthThrottleDefaults.StepUpMaxFailures);
    }

    [TestCase("203.0.113.7", "cx:ip:203.0.113.7")]
    [TestCase("::ffff:203.0.113.7", "cx:ip:203.0.113.7")]
    [TestCase("2001:db8:1:2:aaaa:bbbb:cccc:dddd", "cx:ip:2001:db8:1::/48")]
    [TestCase(null, "cx:ip:unknown")]
    public void The_anonymous_cancel_counts_ipv6_by_its_48_bit_network(string? ip, string expected)
    {
        var counter = AuthThrottleCounters.ForCancel(ip).ShouldHaveSingleItem();

        counter.Key.ShouldBe(expected);
        counter.Scope.ShouldBe(AuthThrottleScope.CancelAddress);
        counter.Key.Length.ShouldBeLessThanOrEqualTo(AuthThrottleDefaults.KeyLength);
    }

    [Test]
    public void Every_64_bit_network_of_one_48_bit_prefix_shares_the_cancel_counter_but_not_the_sign_in_counter()
    {
        string Cancel(string ip) => AuthThrottleCounters.ForCancel(ip).Single().Key;

        Cancel("2001:db8:7:1::5").ShouldBe(Cancel("2001:db8:7:ffff::9"));
        Cancel("2001:db8:7:1::5").ShouldNotBe(Cancel("2001:db8:8:1::5"));
        AuthThrottleCounters.AddressKey("2001:db8:7:1::5").ShouldNotBe(AuthThrottleCounters.AddressKey("2001:db8:7:ffff::9"));
        AuthThrottleCounters.ForPasskey("2001:db8:7:1::5").Single().Key.ShouldEndWith("/64");
        AuthThrottleCounters.ForRecoveryAddress("2001:db8:7:1::5").Key.ShouldEndWith("/64");
    }

    [Test]
    public void The_longest_window_is_the_one_of_the_whole_way_counters()
    {
        AuthThrottleCounters.LongestWindow.ShouldBe(TimeSpan.FromHours(AuthThrottleDefaults.PasswordPathWindowHours));
    }
}
