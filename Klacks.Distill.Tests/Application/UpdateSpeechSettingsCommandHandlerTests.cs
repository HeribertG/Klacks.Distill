// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Handlers;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Security;
using Klacks.Distill.Tests.Infrastructure;
using Microsoft.AspNetCore.DataProtection;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The speech settings change: the address goes through the one endpoint rule (https; plain http to this machine only, whether a key
/// is stored or not), is stored normalised; the key is stored encrypted, kept when nothing says otherwise, removed by the clear flag
/// (which wins over a new key), and dropped when the address moves to another scheme, host or port unless a new key comes along.
/// Nothing is stored for a refused change.
/// </summary>
[TestFixture]
public class UpdateSpeechSettingsCommandHandlerTests
{
    private const string Address = "https://stt.example.org/";
    private const string OtherHostAddress = "https://other.example.org/";
    private const string LocalAddress = "http://127.0.0.1:5200/";
    private const string ApiKey = "stt-test-key";
    private const string NewApiKey = "stt-new-key";
    private const char WidestSecretCharacter = '€';

    private static readonly DateTimeOffset Now = new(2026, 11, 29, 12, 0, 0, TimeSpan.Zero);

    private FakeSpeechSettingsRepository _repository = null!;
    private DataProtectionSecretProtector _protector = null!;
    private UpdateSpeechSettingsCommandHandler _handler = null!;

    [SetUp]
    public void SetUp()
    {
        _repository = new FakeSpeechSettingsRepository();
        _protector = new DataProtectionSecretProtector(new EphemeralDataProtectionProvider());
        _handler = new UpdateSpeechSettingsCommandHandler(_repository, _protector, new ManualTimeProvider(Now));
    }

    [Test]
    public async Task Switching_the_engine_off_without_an_address_stores_none_and_the_time()
    {
        var result = await UpdateAsync(new SpeechSettingsInput { Engine = SpeechEngine.None });

        result.ShouldBe(UpdateSpeechSettingsResult.Updated);
        _repository.Stored.ShouldNotBeNull();
        _repository.Stored.Engine.ShouldBe(SpeechEngine.None);
        _repository.Stored.LocalSttUrl.ShouldBeNull();
        _repository.Stored.ProtectedApiKey.ShouldBeNull();
        _repository.Stored.UpdatedUtc.ShouldBe(Now.UtcDateTime);
    }

    [Test]
    public async Task The_local_engine_with_an_address_stores_it_trimmed_with_a_trailing_slash()
    {
        var result = await UpdateAsync(new SpeechSettingsInput { Engine = SpeechEngine.LocalStt, LocalSttUrl = "  https://stt.example.org:8443/api  " });

        result.ShouldBe(UpdateSpeechSettingsResult.Updated);
        _repository.Stored!.Engine.ShouldBe(SpeechEngine.LocalStt);
        _repository.Stored.LocalSttUrl.ShouldBe("https://stt.example.org:8443/api/");
    }

    [Test]
    public async Task The_local_engine_without_any_address_is_refused_and_nothing_is_stored()
    {
        var result = await UpdateAsync(new SpeechSettingsInput { Engine = SpeechEngine.LocalStt });

        result.ShouldBe(UpdateSpeechSettingsResult.AddressRequired);
        _repository.SaveCount.ShouldBe(0);
    }

    [Test]
    public async Task The_local_engine_without_a_new_address_uses_the_stored_one()
    {
        Store(SpeechEngine.None, Address, null);

        var result = await UpdateAsync(new SpeechSettingsInput { Engine = SpeechEngine.LocalStt });

        result.ShouldBe(UpdateSpeechSettingsResult.Updated);
        _repository.Stored!.Engine.ShouldBe(SpeechEngine.LocalStt);
        _repository.Stored.LocalSttUrl.ShouldBe(Address);
    }

    [TestCase("")]
    [TestCase("   ")]
    public async Task The_local_engine_with_a_blank_address_is_refused_even_when_one_is_stored(string blank)
    {
        Store(SpeechEngine.LocalStt, Address, null);

        var result = await UpdateAsync(new SpeechSettingsInput { Engine = SpeechEngine.LocalStt, LocalSttUrl = blank });

        result.ShouldBe(UpdateSpeechSettingsResult.AddressRequired);
        _repository.SaveCount.ShouldBe(0);
    }

    [Test]
    public async Task A_blank_address_with_the_engine_off_removes_the_address_and_the_key()
    {
        Store(SpeechEngine.LocalStt, Address, ApiKey);

        var result = await UpdateAsync(new SpeechSettingsInput { Engine = SpeechEngine.None, LocalSttUrl = "" });

        result.ShouldBe(UpdateSpeechSettingsResult.Updated);
        _repository.Stored!.LocalSttUrl.ShouldBeNull();
        _repository.Stored.ProtectedApiKey.ShouldBeNull();
    }

    [Test]
    public async Task Switching_the_engine_off_keeps_the_stored_address_and_key()
    {
        Store(SpeechEngine.LocalStt, Address, ApiKey);

        await UpdateAsync(new SpeechSettingsInput { Engine = SpeechEngine.None });

        _repository.Stored!.Engine.ShouldBe(SpeechEngine.None);
        _repository.Stored.LocalSttUrl.ShouldBe(Address);
        _protector.Unprotect(_repository.Stored.ProtectedApiKey!).ShouldBe(ApiKey);
    }

    [TestCase("https://stt.example.org/")]
    [TestCase("https://stt.example.org")]
    [TestCase("https://STT.example.org:8443/v1")]
    [TestCase("http://localhost:5200")]
    [TestCase("http://127.0.0.1:5200/")]
    [TestCase("http://[::1]:5200/")]
    [TestCase("HTTP://LOCALHOST:5200")]
    public async Task An_allowed_address_is_accepted(string address)
    {
        var result = await UpdateAsync(new SpeechSettingsInput { Engine = SpeechEngine.LocalStt, LocalSttUrl = address });

        result.ShouldBe(UpdateSpeechSettingsResult.Updated);
        _repository.Stored!.LocalSttUrl!.ShouldEndWith("/");
    }

    [TestCase("http://stt.example.org/")]
    [TestCase("http://192.168.1.20:5200/")]
    [TestCase("http://10.0.0.5:5200/")]
    [TestCase("http://localhost.example.org/")]
    [TestCase("http://127.0.0.1.example.org/")]
    [TestCase("https://user@stt.example.org/")]
    [TestCase("https://user:secret@stt.example.org/")]
    [TestCase("http://user:secret@localhost:5200/")]
    [TestCase("https://stt.example.org/?key=1")]
    [TestCase("https://stt.example.org/#part")]
    [TestCase("ftp://stt.example.org/")]
    [TestCase("file:///c:/stt")]
    [TestCase("javascript:alert(1)")]
    [TestCase("stt.example.org")]
    [TestCase("/relative/path")]
    [TestCase("not a url")]
    public async Task A_refused_address_changes_nothing(string address)
    {
        Store(SpeechEngine.LocalStt, Address, ApiKey);
        var before = _repository.Stored!.ProtectedApiKey;

        var result = await UpdateAsync(new SpeechSettingsInput { Engine = SpeechEngine.None, LocalSttUrl = address, ApiKey = NewApiKey });

        result.ShouldBe(UpdateSpeechSettingsResult.InvalidAddress);
        _repository.SaveCount.ShouldBe(0);
        _repository.Stored.LocalSttUrl.ShouldBe(Address);
        _repository.Stored.ProtectedApiKey.ShouldBe(before);
    }

    [Test]
    public async Task An_address_that_does_not_fit_the_column_after_normalising_is_refused()
    {
        var tooLong = "https://stt.example.org/" + new string('a', FieldLimits.UrlLength);

        var result = await UpdateAsync(new SpeechSettingsInput { Engine = SpeechEngine.LocalStt, LocalSttUrl = tooLong });

        result.ShouldBe(UpdateSpeechSettingsResult.InvalidAddress);
        _repository.SaveCount.ShouldBe(0);
    }

    [Test]
    public async Task A_plain_http_address_to_another_machine_is_refused_also_without_any_key()
    {
        var result = await UpdateAsync(new SpeechSettingsInput { Engine = SpeechEngine.LocalStt, LocalSttUrl = "http://192.168.1.20:5200/" });

        result.ShouldBe(UpdateSpeechSettingsResult.InvalidAddress);
    }

    [Test]
    public async Task The_key_is_stored_encrypted_trimmed_and_round_trips()
    {
        await UpdateAsync(new SpeechSettingsInput { Engine = SpeechEngine.LocalStt, LocalSttUrl = Address, ApiKey = $"  {ApiKey}  " });

        _repository.Stored!.ProtectedApiKey.ShouldNotBeNull();
        _repository.Stored.ProtectedApiKey.ShouldNotContain(ApiKey);
        _protector.Unprotect(_repository.Stored.ProtectedApiKey).ShouldBe(ApiKey);
    }

    [Test]
    public async Task The_longest_key_of_the_widest_characters_fits_the_column()
    {
        var longest = new string(WidestSecretCharacter, FieldLimits.SecretInputLength);

        await UpdateAsync(new SpeechSettingsInput { Engine = SpeechEngine.LocalStt, LocalSttUrl = Address, ApiKey = longest });

        _repository.Stored!.ProtectedApiKey!.Length.ShouldBeLessThanOrEqualTo(FieldLimits.SecretLength);
        _protector.Unprotect(_repository.Stored.ProtectedApiKey).ShouldBe(longest);
    }

    [Test]
    public async Task Without_a_new_key_the_stored_key_stays_when_the_address_stays()
    {
        Store(SpeechEngine.LocalStt, Address, ApiKey);

        await UpdateAsync(new SpeechSettingsInput { Engine = SpeechEngine.LocalStt });

        _protector.Unprotect(_repository.Stored!.ProtectedApiKey!).ShouldBe(ApiKey);
    }

    [TestCase("https://STT.example.org")]
    [TestCase("https://stt.example.org/other/path")]
    public async Task The_stored_key_stays_when_the_same_scheme_host_and_port_come_back_in_another_form(string sameEndpoint)
    {
        Store(SpeechEngine.LocalStt, Address, ApiKey);

        await UpdateAsync(new SpeechSettingsInput { Engine = SpeechEngine.LocalStt, LocalSttUrl = sameEndpoint });

        _protector.Unprotect(_repository.Stored!.ProtectedApiKey!).ShouldBe(ApiKey);
    }

    [TestCase(OtherHostAddress)]
    [TestCase("https://stt.example.org:8443/")]
    [TestCase("http://localhost:5200/")]
    public async Task A_new_address_on_another_scheme_host_or_port_drops_the_stored_key(string newAddress)
    {
        Store(SpeechEngine.LocalStt, Address, ApiKey);

        await UpdateAsync(new SpeechSettingsInput { Engine = SpeechEngine.LocalStt, LocalSttUrl = newAddress });

        _repository.Stored!.LocalSttUrl.ShouldBe(newAddress);
        _repository.Stored.ProtectedApiKey.ShouldBeNull();
    }

    [Test]
    public async Task A_key_that_comes_with_the_new_address_is_kept()
    {
        Store(SpeechEngine.LocalStt, Address, ApiKey);

        await UpdateAsync(new SpeechSettingsInput { Engine = SpeechEngine.LocalStt, LocalSttUrl = OtherHostAddress, ApiKey = NewApiKey });

        _protector.Unprotect(_repository.Stored!.ProtectedApiKey!).ShouldBe(NewApiKey);
    }

    [Test]
    public async Task The_local_address_scheme_change_to_https_on_the_same_host_and_port_drops_the_key()
    {
        Store(SpeechEngine.LocalStt, LocalAddress, ApiKey);

        await UpdateAsync(new SpeechSettingsInput { Engine = SpeechEngine.LocalStt, LocalSttUrl = "https://127.0.0.1:5200/" });

        _repository.Stored!.ProtectedApiKey.ShouldBeNull();
    }

    [Test]
    public async Task A_new_key_replaces_the_stored_one()
    {
        Store(SpeechEngine.LocalStt, Address, ApiKey);

        await UpdateAsync(new SpeechSettingsInput { Engine = SpeechEngine.LocalStt, ApiKey = NewApiKey });

        _protector.Unprotect(_repository.Stored!.ProtectedApiKey!).ShouldBe(NewApiKey);
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public async Task A_missing_or_blank_key_keeps_the_stored_key(string? blank)
    {
        Store(SpeechEngine.LocalStt, Address, ApiKey);

        await UpdateAsync(new SpeechSettingsInput { Engine = SpeechEngine.LocalStt, ApiKey = blank });

        _protector.Unprotect(_repository.Stored!.ProtectedApiKey!).ShouldBe(ApiKey);
    }

    [Test]
    public async Task Clearing_removes_the_key_and_wins_over_a_key_sent_with_it()
    {
        Store(SpeechEngine.LocalStt, Address, ApiKey);

        await UpdateAsync(new SpeechSettingsInput { Engine = SpeechEngine.LocalStt, ClearApiKey = true, ApiKey = NewApiKey });

        _repository.Stored!.ProtectedApiKey.ShouldBeNull();
        _repository.Stored.LocalSttUrl.ShouldBe(Address);
    }

    [Test]
    public async Task Without_a_stored_row_spoken_replies_are_on_and_the_voice_is_f1_when_the_input_names_neither()
    {
        await UpdateAsync(new SpeechSettingsInput { Engine = SpeechEngine.None });

        _repository.Stored!.SpokenReplies.ShouldBeTrue();
        _repository.Stored.ReplyVoice.ShouldBe(SpeechVoiceIds.Default);
    }

    [Test]
    public async Task The_switch_and_a_known_voice_are_stored()
    {
        var result = await UpdateAsync(new SpeechSettingsInput { Engine = SpeechEngine.None, SpokenReplies = false, ReplyVoice = "supertonic:M3" });

        result.ShouldBe(UpdateSpeechSettingsResult.Updated);
        _repository.Stored!.SpokenReplies.ShouldBeFalse();
        _repository.Stored.ReplyVoice.ShouldBe("supertonic:M3");
    }

    [Test]
    public async Task A_null_switch_or_voice_keeps_the_stored_value()
    {
        Store(SpeechEngine.LocalStt, Address, null);
        _repository.Stored!.SpokenReplies = false;
        _repository.Stored.ReplyVoice = "supertonic:F4";

        await UpdateAsync(new SpeechSettingsInput { Engine = SpeechEngine.LocalStt });

        _repository.Stored!.SpokenReplies.ShouldBeFalse();
        _repository.Stored.ReplyVoice.ShouldBe("supertonic:F4");
    }

    [TestCase("")]
    [TestCase("supertonic:Z9")]
    [TestCase("SUPERTONIC:F1")]
    [TestCase("supertonic:F1 ")]
    public async Task An_unknown_voice_is_refused_and_nothing_is_stored(string voice)
    {
        var result = await UpdateAsync(new SpeechSettingsInput { Engine = SpeechEngine.None, ReplyVoice = voice });

        result.ShouldBe(UpdateSpeechSettingsResult.ReplyVoiceNotAllowed);
        _repository.SaveCount.ShouldBe(0);
    }

    private Task<UpdateSpeechSettingsResult> UpdateAsync(SpeechSettingsInput input) =>
        _handler.Handle(new UpdateSpeechSettingsCommand(input), CancellationToken.None);

    private void Store(SpeechEngine engine, string address, string? plainKey) =>
        _repository.Stored = new SpeechSetting
        {
            Id = SingleRowIds.SpeechSetting,
            Engine = engine,
            LocalSttUrl = address,
            ProtectedApiKey = plainKey is null ? null : _protector.Protect(plainKey),
        };
}
