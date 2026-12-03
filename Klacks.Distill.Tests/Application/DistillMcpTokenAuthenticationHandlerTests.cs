// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Claims;
using System.Text.Encodings.Web;
using Klacks.Distill.Api.Application.Mcp;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Security;
using Klacks.Distill.Api.Presentation.Mcp;
using Klacks.Distill.Tests.Api;
using Klacks.Distill.Tests.Infrastructure;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The header rules of the MCP token sign-in, called directly: one header with the scheme <c>Bearer</c> in any letter case and spaces
/// around the token signs in; no header is no result; two headers, another scheme, a second word, a wrong prefix or length fail with the
/// one fixed text. A signed-in principal carries the token id, the access mode and the masking and nothing else, and no log line
/// carries the header value.
/// </summary>
[TestFixture]
public class DistillMcpTokenAuthenticationHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 3, 9, 0, 0, TimeSpan.Zero);

    private InMemoryMcpTokenRepository _tokens = null!;
    private LogCapture _logs = null!;
    private string _plainKey = null!;
    private Guid _tokenId;

    [SetUp]
    public void SetUp()
    {
        _tokens = new InMemoryMcpTokenRepository();
        _logs = new LogCapture();
        var (plainKey, token) = _tokens.Add(Now.UtcDateTime.AddDays(-1), McpMasking.Unmasked);
        _plainKey = plainKey;
        _tokenId = token.Id;
    }

    [TestCase("Bearer {0}")]
    [TestCase("bearer {0}")]
    [TestCase("BEARER {0}")]
    [TestCase("  Bearer    {0}   ")]
    public async Task One_bearer_header_with_the_token_signs_in(string format)
    {
        var result = await AuthenticateAsync(string.Format(format, _plainKey));

        result.Succeeded.ShouldBeTrue();
    }

    [Test]
    public async Task No_header_is_no_result()
    {
        var result = await AuthenticateAsync();

        result.None.ShouldBeTrue();
    }

    [TestCase("Bearer Bearer {0}")]
    [TestCase("Basic {0}")]
    [TestCase("{0}")]
    [TestCase("Bearer")]
    [TestCase("Bearer ")]
    [TestCase("Bearer {0}x")]
    [TestCase("Bearer x{0}")]
    [TestCase("Bearer {0} {0}")]
    public async Task Any_other_shape_fails_with_the_fixed_text(string format)
    {
        var result = await AuthenticateAsync(string.Format(format, _plainKey));

        result.Succeeded.ShouldBeFalse();
        result.None.ShouldBeFalse();
        result.Failure.ShouldNotBeNull().Message.ShouldBe(DistillMcpTokenAuthenticationHandler.FailureMessage);
    }

    [Test]
    public async Task Two_headers_fail_even_when_both_hold_the_token()
    {
        var result = await AuthenticateAsync($"Bearer {_plainKey}", $"Bearer {_plainKey}");

        result.Failure.ShouldNotBeNull().Message.ShouldBe(DistillMcpTokenAuthenticationHandler.FailureMessage);
    }

    [Test]
    public async Task A_wrong_prefix_of_the_right_length_fails()
    {
        var foreign = "distill_mcX_" + _plainKey[Klacks.Distill.Api.Domain.Constants.McpDefaults.TokenPrefix.Length..];

        var result = await AuthenticateAsync($"Bearer {foreign}");

        result.Succeeded.ShouldBeFalse();
    }

    [Test]
    public async Task The_principal_carries_the_token_id_the_access_mode_and_the_masking_and_nothing_else()
    {
        var result = await AuthenticateAsync($"Bearer {_plainKey}");

        var principal = result.Principal.ShouldNotBeNull();
        principal.Claims.Select(claim => claim.Type).ShouldBe(
            [McpClaimTypes.TokenId, McpClaimTypes.AccessMode, McpClaimTypes.Masking], ignoreOrder: true);
        principal.Identity!.Name.ShouldBeNull();
        principal.FindFirstValue(ClaimTypes.Name).ShouldBeNull();
        McpPrincipalReader.Read(principal).ShouldBe(new McpTokenClaims(_tokenId, McpAccessMode.Read, McpMasking.Unmasked));
    }

    [Test]
    public void The_reader_refuses_a_principal_of_another_scheme_or_with_an_unknown_value()
    {
        var other = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(McpClaimTypes.TokenId, _tokenId.ToString()), new Claim(McpClaimTypes.AccessMode, "Read"), new Claim(McpClaimTypes.Masking, "Masked")],
            "Cookies"));
        var odd = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(McpClaimTypes.TokenId, _tokenId.ToString()), new Claim(McpClaimTypes.AccessMode, "Read,ReadAndPropose"), new Claim(McpClaimTypes.Masking, "Masked")],
            McpClaimTypes.Scheme));

        McpPrincipalReader.Read(other).ShouldBeNull();
        McpPrincipalReader.Read(odd).ShouldBeNull();
    }

    [Test]
    public async Task No_log_line_carries_the_header_value()
    {
        await AuthenticateAsync($"Bearer {_plainKey}");
        await AuthenticateAsync($"Bearer {_plainKey}x");
        await AuthenticateAsync($"Bearer {McpTokenGenerator.Generate().PlainKey}");

        _logs.Entries.ShouldNotBeEmpty();
        var text = string.Join('\n', _logs.AllText);
        text.ShouldNotContain(_plainKey);
        text.ShouldNotContain(McpTokenGenerator.Hash(_plainKey));
        text.ShouldNotContain("distill_mcp_");
    }

    private async Task<AuthenticateResult> AuthenticateAsync(params string[] authorizationValues)
    {
        var options = Substitute.For<IOptionsMonitor<DistillMcpTokenSchemeOptions>>();
        options.Get(Arg.Any<string>()).Returns(new DistillMcpTokenSchemeOptions());
        using var loggerFactory = LoggerFactory.Create(builder => builder
            .SetMinimumLevel(LogLevel.Trace)
            .AddProvider(new CapturingLoggerProvider(_logs)));
        var clock = new AdjustableTimeProvider(Now);
        var handler = new DistillMcpTokenAuthenticationHandler(
            options, loggerFactory, UrlEncoder.Default, _tokens, new McpUnauthorizedThrottle(clock), clock);
        var context = new DefaultHttpContext();
        if (authorizationValues.Length > 0)
        {
            context.Request.Headers[HeaderNames.Authorization] = authorizationValues;
        }

        await handler.InitializeAsync(
            new AuthenticationScheme(McpClaimTypes.Scheme, displayName: null, typeof(DistillMcpTokenAuthenticationHandler)), context);
        return await handler.AuthenticateAsync();
    }
}
