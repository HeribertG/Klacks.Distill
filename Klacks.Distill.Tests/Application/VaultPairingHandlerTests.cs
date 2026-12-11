// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Handlers;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Vault;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Tests.Infrastructure;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The two pairing handlers against fake repositories and a fixed clock: the created code is stored only as the hash of its normalised
/// form with the lifetime, and an exchange refuses a foreign origin or a bad name before it touches the code, refuses a malformed or
/// unknown code, refuses at the device limit before it touches the code (the atomic addition still refuses past it), and otherwise
/// stores a device with the hash of the issued token. No string form of an answer shows a secret.
/// </summary>
[TestFixture]
public sealed class VaultPairingHandlerTests
{
    private const string ValidOrigin = "chrome-extension://abcdefghijklmnopabcdefghijklmnop";
    private const string ValidCode = "ABCD-EFGH";
    private const string DeviceName = "Work laptop";
    private const string PaddedDeviceName = "  Work laptop  ";

    private static readonly DateTime Now = new(2026, 12, 8, 9, 0, 0, DateTimeKind.Utc);

    private IChannelVaultRepository _vaults = null!;
    private IVaultDeviceRepository _devices = null!;
    private TimeProvider _time = null!;

    [SetUp]
    public void SetUp()
    {
        _vaults = Substitute.For<IChannelVaultRepository>();
        _devices = Substitute.For<IVaultDeviceRepository>();
        _time = new ManualTimeProvider(new DateTimeOffset(Now));
        _vaults.ConsumePairingCodeAsync(Arg.Any<string>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>()).Returns(true);
        _devices.AddWithinLimitAsync(Arg.Any<VaultDevice>(), Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(true);
    }

    [Test]
    public async Task Create_stores_the_hash_of_the_normalised_code_with_the_lifetime_and_answers_the_formatted_code()
    {
        var created = await new CreateVaultPairingCodeCommandHandler(_vaults, _time)
            .Handle(new CreateVaultPairingCodeCommand(), CancellationToken.None);

        var expectedExpiry = Now.AddMinutes(VaultDefaults.PairingCodeLifetimeMinutes);
        created.ExpiresUtc.ShouldBe(expectedExpiry);
        created.Code.Length.ShouldBe(VaultDefaults.PairingCodeLength + 1);
        created.Code[VaultDefaults.PairingCodeGroupLength].ShouldBe(VaultDefaults.PairingCodeSeparator);
        var normalised = VaultSecretGenerator.NormalizePairingCode(created.Code);
        normalised.ShouldNotBeNull();
        await _vaults.Received(1).SetPairingCodeAsync(
            VaultSecretGenerator.HashPairingCode(normalised), expectedExpiry, Now, Arg.Any<CancellationToken>());
        await _vaults.DidNotReceive().SetPairingCodeAsync(
            VaultSecretGenerator.Hash(normalised), Arg.Any<DateTime>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Create_never_stores_the_code_itself()
    {
        string? storedHash = null;
        await _vaults.SetPairingCodeAsync(
            Arg.Do<string>(hash => storedHash = hash), Arg.Any<DateTime>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>());

        var created = await new CreateVaultPairingCodeCommandHandler(_vaults, _time)
            .Handle(new CreateVaultPairingCodeCommand(), CancellationToken.None);

        storedHash.ShouldNotBeNull();
        storedHash.Length.ShouldBe(VaultDefaults.TokenHashLength);
        storedHash.ShouldNotContain(VaultSecretGenerator.NormalizePairingCode(created.Code)!);
    }

    [Test]
    public async Task A_foreign_origin_is_refused_and_the_code_is_not_consumed()
    {
        var outcome = await Exchange(ValidCode, DeviceName, "https://evil.example");

        outcome.Result.ShouldBe(ExchangeVaultPairingCodeResult.OriginInvalid);
        outcome.Issued.ShouldBeNull();
        await _vaults.DidNotReceiveWithAnyArgs().ConsumePairingCodeAsync(default!, default, default);
    }

    [Test]
    public async Task A_missing_origin_is_refused_and_the_code_is_not_consumed()
    {
        var outcome = await Exchange(ValidCode, DeviceName, null);

        outcome.Result.ShouldBe(ExchangeVaultPairingCodeResult.OriginInvalid);
        await _vaults.DidNotReceiveWithAnyArgs().ConsumePairingCodeAsync(default!, default, default);
    }

    [Test]
    public async Task An_empty_name_or_a_name_that_is_too_long_or_has_a_control_character_is_refused_and_the_code_is_not_consumed()
    {
        var names = new[] { string.Empty, "   ", new string('n', VaultDefaults.DeviceNameLength + 1), "bad\u0007name", "bad\nname" };

        foreach (var name in names)
        {
            var outcome = await Exchange(ValidCode, name, ValidOrigin);

            outcome.Result.ShouldBe(ExchangeVaultPairingCodeResult.NameInvalid);
        }

        await _vaults.DidNotReceiveWithAnyArgs().ConsumePairingCodeAsync(default!, default, default);
    }

    [Test]
    public async Task A_name_of_exactly_the_limit_is_accepted()
    {
        var outcome = await Exchange(ValidCode, new string('n', VaultDefaults.DeviceNameLength), ValidOrigin);

        outcome.Result.ShouldBe(ExchangeVaultPairingCodeResult.Paired);
    }

    [Test]
    public async Task A_malformed_code_is_refused_without_a_repository_call()
    {
        var outcome = await Exchange("ABC", DeviceName, ValidOrigin);

        outcome.Result.ShouldBe(ExchangeVaultPairingCodeResult.CodeInvalid);
        await _vaults.DidNotReceiveWithAnyArgs().ConsumePairingCodeAsync(default!, default, default);
        await _devices.DidNotReceiveWithAnyArgs().AddWithinLimitAsync(default!, default, default);
    }

    [Test]
    public async Task An_unknown_code_is_refused_and_no_device_is_stored()
    {
        _vaults.ConsumePairingCodeAsync(Arg.Any<string>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>()).Returns(false);

        var outcome = await Exchange(ValidCode, DeviceName, ValidOrigin);

        outcome.Result.ShouldBe(ExchangeVaultPairingCodeResult.CodeInvalid);
        outcome.Issued.ShouldBeNull();
        await _devices.DidNotReceiveWithAnyArgs().AddWithinLimitAsync(default!, default, default);
    }

    [Test]
    public async Task A_consumed_code_with_the_device_limit_reached_is_too_many_devices()
    {
        _devices.AddWithinLimitAsync(Arg.Any<VaultDevice>(), Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(false);

        var outcome = await Exchange(ValidCode, DeviceName, ValidOrigin);

        outcome.Result.ShouldBe(ExchangeVaultPairingCodeResult.TooManyDevices);
        outcome.Issued.ShouldBeNull();
        await _devices.Received(1).AddWithinLimitAsync(Arg.Any<VaultDevice>(), VaultDefaults.MaxActiveDevices, Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task At_the_device_limit_a_valid_code_is_too_many_devices_and_is_not_consumed()
    {
        _devices.CountActiveAsync(Arg.Any<CancellationToken>()).Returns(VaultDefaults.MaxActiveDevices);

        var outcome = await Exchange(ValidCode, DeviceName, ValidOrigin);

        outcome.Result.ShouldBe(ExchangeVaultPairingCodeResult.TooManyDevices);
        outcome.Issued.ShouldBeNull();
        await _vaults.DidNotReceiveWithAnyArgs().ConsumePairingCodeAsync(default!, default, default);
        await _devices.DidNotReceiveWithAnyArgs().AddWithinLimitAsync(default!, default, default);
    }

    [Test]
    public async Task Below_the_device_limit_the_code_is_consumed()
    {
        _devices.CountActiveAsync(Arg.Any<CancellationToken>()).Returns(VaultDefaults.MaxActiveDevices - 1);

        var outcome = await Exchange(ValidCode, DeviceName, ValidOrigin);

        outcome.Result.ShouldBe(ExchangeVaultPairingCodeResult.Paired);
        await _vaults.ReceivedWithAnyArgs(1).ConsumePairingCodeAsync(default!, default, default);
    }

    [Test]
    public async Task A_malformed_code_at_the_device_limit_is_code_invalid_without_a_repository_call()
    {
        _devices.CountActiveAsync(Arg.Any<CancellationToken>()).Returns(VaultDefaults.MaxActiveDevices);

        var outcome = await Exchange("ABC", DeviceName, ValidOrigin);

        outcome.Result.ShouldBe(ExchangeVaultPairingCodeResult.CodeInvalid);
        await _devices.DidNotReceiveWithAnyArgs().CountActiveAsync(default);
        await _vaults.DidNotReceiveWithAnyArgs().ConsumePairingCodeAsync(default!, default, default);
    }

    [Test]
    public async Task The_code_is_consumed_by_the_hash_of_its_normalised_form_at_the_current_time()
    {
        await Exchange("abcd efgh", DeviceName, ValidOrigin);

        await _vaults.Received(1).ConsumePairingCodeAsync(VaultSecretGenerator.HashPairingCode("ABCDEFGH"), Now, Arg.Any<CancellationToken>());
        await _vaults.DidNotReceive().ConsumePairingCodeAsync(VaultSecretGenerator.Hash("ABCDEFGH"), Arg.Any<DateTime>(), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task A_successful_exchange_stores_the_device_with_the_hash_of_the_issued_token()
    {
        VaultDevice? stored = null;
        await _devices.AddWithinLimitAsync(Arg.Do<VaultDevice>(device => stored = device), Arg.Any<int>(), Arg.Any<CancellationToken>());

        var outcome = await Exchange(ValidCode, PaddedDeviceName, ValidOrigin);

        outcome.Result.ShouldBe(ExchangeVaultPairingCodeResult.Paired);
        outcome.Issued.ShouldNotBeNull();
        VaultSecretGenerator.IsWellFormedToken(outcome.Issued.PlainKey).ShouldBeTrue();
        stored.ShouldNotBeNull();
        stored.Id.ShouldBe(outcome.Issued.DeviceId);
        stored.Id.ShouldNotBe(Guid.Empty);
        stored.Name.ShouldBe(DeviceName);
        stored.Origin.ShouldBe(ValidOrigin);
        stored.TokenHash.ShouldBe(VaultSecretGenerator.Hash(outcome.Issued.PlainKey));
        stored.CreatedUtc.ShouldBe(Now);
        stored.LastUsedUtc.ShouldBeNull();
        stored.RevokedUtc.ShouldBeNull();
    }

    [Test]
    public async Task Two_exchanges_issue_different_tokens()
    {
        var first = await Exchange(ValidCode, DeviceName, ValidOrigin);
        var second = await Exchange(ValidCode, DeviceName, ValidOrigin);

        first.Issued!.PlainKey.ShouldNotBe(second.Issued!.PlainKey);
        first.Issued.DeviceId.ShouldNotBe(second.Issued.DeviceId);
    }

    [Test]
    public async Task No_string_form_of_an_answer_shows_the_code_or_the_token()
    {
        var created = await new CreateVaultPairingCodeCommandHandler(_vaults, _time)
            .Handle(new CreateVaultPairingCodeCommand(), CancellationToken.None);
        var paired = await Exchange(ValidCode, DeviceName, ValidOrigin);

        created.ToString().ShouldNotContain(created.Code);
        created.ToString().ShouldNotContain(VaultSecretGenerator.NormalizePairingCode(created.Code)!);
        paired.Issued!.ToString().ShouldNotContain(paired.Issued.PlainKey);
        paired.ToString().ShouldNotContain(paired.Issued.PlainKey);
    }

    private Task<ExchangeVaultPairingCodeOutcome> Exchange(string code, string deviceName, string? origin) =>
        new ExchangeVaultPairingCodeCommandHandler(_vaults, _devices, _time).Handle(
            new ExchangeVaultPairingCodeCommand(new VaultPairInput { Code = code, DeviceName = deviceName }, origin),
            CancellationToken.None);
}
