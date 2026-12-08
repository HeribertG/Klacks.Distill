// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Claims;
using System.Text.Encodings.Web;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Vault;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Presentation.Vault;
using Klacks.Distill.Tests.Infrastructure;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Primitives;
using Microsoft.Net.Http.Headers;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The header rules of the vault device sign-in, called directly against a fake device store and a fixed clock: one header with the
/// scheme <c>Bearer</c> in any letter case signs in; no header is no result; two headers or any other shape fail with the one fixed
/// text before the store is asked. A request with an <c>Origin</c> header signs in only with exactly the origin the device was paired
/// from; one without passes. The principal carries the device id and nothing else, the last use is written with the write interval
/// and only for a sign-in, a fault of the store leaves the handler as an exception (never as a failed sign-in), the challenge is 401
/// with <c>Bearer</c>, and no log line carries the header value.
/// </summary>
[TestFixture]
public class VaultDeviceAuthenticationHandlerTests
{
    private const string BoundOrigin = "chrome-extension://abcdefghijklmnopabcdefghijklmnop";
    private const string BoundOriginInUpperCase = "CHROME-EXTENSION://ABCDEFGHIJKLMNOPABCDEFGHIJKLMNOP";
    private const string OtherExtensionOrigin = "chrome-extension://bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb";
    private const string WebOrigin = "https://evil.example";
    private const string DeviceName = "Work laptop";
    private const string BearerFormat = "Bearer {0}";
    private const string ChallengeValue = "Bearer";
    private const string StoreFault = "The device store is not reachable in this test.";

    private static readonly DateTimeOffset Now = new(2026, 12, 8, 9, 0, 0, TimeSpan.Zero);

    private IVaultDeviceRepository _devices = null!;
    private LogCapture _logs = null!;
    private ILoggerFactory _loggerFactory = null!;
    private VaultDevice _device = null!;
    private string _plainKey = null!;

    [SetUp]
    public void SetUp()
    {
        _devices = Substitute.For<IVaultDeviceRepository>();
        _logs = new LogCapture();
        _loggerFactory = LoggerFactory.Create(builder => builder
            .SetMinimumLevel(LogLevel.Trace)
            .AddProvider(new CapturingLoggerProvider(_logs)));
        var token = VaultSecretGenerator.NewDeviceToken();
        _plainKey = token.PlainKey;
        _device = new VaultDevice
        {
            Id = Guid.NewGuid(),
            Name = DeviceName,
            TokenHash = token.Hash,
            Origin = BoundOrigin,
            CreatedUtc = Now.UtcDateTime.AddDays(-1),
        };
        _devices.FindActiveByHashAsync(token.Hash, Arg.Any<CancellationToken>()).Returns(_device);
    }

    [TearDown]
    public void TearDown() => _loggerFactory.Dispose();

    [TestCase("Bearer {0}")]
    [TestCase("bearer {0}")]
    [TestCase("BEARER {0}")]
    [TestCase("  Bearer    {0}   ")]
    public async Task One_bearer_header_with_the_token_signs_in(string format)
    {
        var result = await AuthenticateAsync([string.Format(format, _plainKey)]);

        result.Succeeded.ShouldBeTrue();
    }

    [Test]
    public async Task No_header_is_no_result_and_the_store_is_not_asked()
    {
        var result = await AuthenticateAsync([]);

        result.None.ShouldBeTrue();
        await _devices.DidNotReceiveWithAnyArgs().FindActiveByHashAsync(default!, default);
    }

    [TestCase("Bearer Bearer {0}")]
    [TestCase("Basic {0}")]
    [TestCase("{0}")]
    [TestCase("Bearer")]
    [TestCase("Bearer ")]
    [TestCase("Bearer {0}x")]
    [TestCase("Bearer x{0}")]
    [TestCase("Bearer {0} {0}")]
    public async Task Any_other_shape_fails_with_the_fixed_text_before_the_store_is_asked(string format)
    {
        var result = await AuthenticateAsync([string.Format(format, _plainKey)]);

        result.None.ShouldBeFalse();
        result.Failure.ShouldNotBeNull().Message.ShouldBe(VaultDeviceAuthenticationHandler.FailureMessage);
        await _devices.DidNotReceiveWithAnyArgs().FindActiveByHashAsync(default!, default);
    }

    [Test]
    public async Task Two_headers_fail_even_when_both_hold_the_token()
    {
        var header = string.Format(BearerFormat, _plainKey);

        var result = await AuthenticateAsync([header, header]);

        result.Failure.ShouldNotBeNull().Message.ShouldBe(VaultDeviceAuthenticationHandler.FailureMessage);
        await _devices.DidNotReceiveWithAnyArgs().FindActiveByHashAsync(default!, default);
    }

    [Test]
    public async Task A_well_formed_token_no_active_device_has_fails_and_writes_no_last_use()
    {
        var result = await AuthenticateAsync([string.Format(BearerFormat, VaultSecretGenerator.NewDeviceToken().PlainKey)]);

        result.Failure.ShouldNotBeNull().Message.ShouldBe(VaultDeviceAuthenticationHandler.FailureMessage);
        await _devices.DidNotReceiveWithAnyArgs().TouchLastUsedAsync(default, default, default, default);
    }

    [Test]
    public async Task A_request_without_an_origin_or_with_the_bound_origin_signs_in()
    {
        var without = await AuthenticateAsync([string.Format(BearerFormat, _plainKey)]);
        var bound = await AuthenticateAsync([string.Format(BearerFormat, _plainKey)], [BoundOrigin]);

        without.Succeeded.ShouldBeTrue();
        bound.Succeeded.ShouldBeTrue();
    }

    [TestCase(OtherExtensionOrigin)]
    [TestCase(WebOrigin)]
    [TestCase(BoundOriginInUpperCase)]
    [TestCase("")]
    [TestCase("null")]
    public async Task A_request_with_another_origin_fails_and_writes_no_last_use(string origin)
    {
        var result = await AuthenticateAsync([string.Format(BearerFormat, _plainKey)], [origin]);

        result.Failure.ShouldNotBeNull().Message.ShouldBe(VaultDeviceAuthenticationHandler.FailureMessage);
        await _devices.DidNotReceiveWithAnyArgs().TouchLastUsedAsync(default, default, default, default);
    }

    [Test]
    public async Task Two_origin_headers_fail_even_when_both_are_the_bound_origin()
    {
        var result = await AuthenticateAsync([string.Format(BearerFormat, _plainKey)], [BoundOrigin, BoundOrigin]);

        result.Failure.ShouldNotBeNull().Message.ShouldBe(VaultDeviceAuthenticationHandler.FailureMessage);
    }

    [Test]
    public async Task The_principal_carries_the_device_id_and_nothing_else()
    {
        var result = await AuthenticateAsync([string.Format(BearerFormat, _plainKey)]);

        var principal = result.Principal.ShouldNotBeNull();
        principal.Claims.Select(claim => claim.Type).ShouldBe([VaultClaimTypes.DeviceId]);
        Guid.ParseExact(principal.FindFirstValue(VaultClaimTypes.DeviceId)!, VaultDefaults.DeviceIdGuidFormat).ShouldBe(_device.Id);
        principal.Identity!.AuthenticationType.ShouldBe(VaultClaimTypes.Scheme);
        principal.Identity.Name.ShouldBeNull();
        result.Ticket!.AuthenticationScheme.ShouldBe(VaultClaimTypes.Scheme);
    }

    [Test]
    public async Task A_sign_in_writes_the_last_use_with_the_write_interval()
    {
        await AuthenticateAsync([string.Format(BearerFormat, _plainKey)]);

        await _devices.Received(1).TouchLastUsedAsync(
            _device.Id,
            Now.UtcDateTime,
            Now.UtcDateTime.AddSeconds(-VaultDefaults.LastUsedWriteIntervalSeconds),
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task A_fault_of_the_store_leaves_the_handler_as_an_exception_and_not_as_a_failed_sign_in()
    {
        _devices.FindActiveByHashAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).ThrowsAsync(new InvalidOperationException(StoreFault));

        var fault = await Should.ThrowAsync<InvalidOperationException>(() => AuthenticateAsync([string.Format(BearerFormat, _plainKey)]));

        fault.Message.ShouldBe(StoreFault);
    }

    [Test]
    public async Task The_challenge_is_401_with_bearer()
    {
        var context = new DefaultHttpContext();
        var handler = await CreateHandlerAsync(context);

        await handler.ChallengeAsync(properties: null);

        context.Response.StatusCode.ShouldBe(StatusCodes.Status401Unauthorized);
        context.Response.Headers[HeaderNames.WWWAuthenticate].ToString().ShouldBe(ChallengeValue);
    }

    [Test]
    public async Task No_log_line_carries_the_header_value()
    {
        await AuthenticateAsync([string.Format(BearerFormat, _plainKey)]);
        await AuthenticateAsync([string.Format(BearerFormat, _plainKey + "x")]);
        await AuthenticateAsync([string.Format(BearerFormat, VaultSecretGenerator.NewDeviceToken().PlainKey)]);
        await AuthenticateAsync([string.Format(BearerFormat, _plainKey)], [OtherExtensionOrigin]);

        _logs.Entries.ShouldNotBeEmpty();
        var text = string.Join('\n', _logs.AllText);
        text.ShouldNotContain(_plainKey);
        text.ShouldNotContain(_device.TokenHash);
        text.ShouldNotContain(VaultDefaults.DeviceTokenPrefix);
    }

    private async Task<AuthenticateResult> AuthenticateAsync(string[] authorizationValues, string[]? originValues = null)
    {
        var context = new DefaultHttpContext();
        if (authorizationValues.Length > 0)
        {
            context.Request.Headers[HeaderNames.Authorization] = new StringValues(authorizationValues);
        }

        if (originValues is not null)
        {
            context.Request.Headers[HeaderNames.Origin] = new StringValues(originValues);
        }

        var handler = await CreateHandlerAsync(context);
        return await handler.AuthenticateAsync();
    }

    private async Task<VaultDeviceAuthenticationHandler> CreateHandlerAsync(HttpContext context)
    {
        var options = Substitute.For<IOptionsMonitor<VaultDeviceSchemeOptions>>();
        options.Get(Arg.Any<string>()).Returns(new VaultDeviceSchemeOptions());
        var handler = new VaultDeviceAuthenticationHandler(options, _loggerFactory, UrlEncoder.Default, _devices, new ManualTimeProvider(Now));
        await handler.InitializeAsync(
            new AuthenticationScheme(VaultClaimTypes.Scheme, displayName: null, typeof(VaultDeviceAuthenticationHandler)), context);
        return handler;
    }
}
