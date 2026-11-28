// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Text;
using System.Text;
using Klacks.Distill.Tests.Infrastructure;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// The leak scan finds a secret not only as typed but also percent-encoded, as base64url and as hex of its UTF-8 bytes, and in upper
/// case, in a response and in a log line, and it never names the secret in its finding.
/// </summary>
[TestFixture]
public class SecretLeakScanTests
{
    private const string Kind = "test secret";
    private const string Secret = "+41 79/secret marker?a&b";

    [TestCaseSource(nameof(Forms))]
    public void A_secret_in_an_encoded_form_is_found_in_a_response(string form)
    {
        var finding = SecretLeakScan.FindLeak([(Kind, Secret)], [], [$"before {form} after"], []);

        finding.ShouldNotBeNull();
        finding.ShouldNotContain(Secret);
    }

    [TestCaseSource(nameof(Forms))]
    public void A_secret_in_an_encoded_form_is_found_in_a_log_line(string form)
    {
        var entry = new LogEntry("Category", "value {Value}", $"value {form}", null, false);

        SecretLeakScan.FindLeak([], [(Kind, Secret)], [], [entry]).ShouldNotBeNull();
    }

    [Test]
    public void A_text_without_the_secret_is_clean() =>
        SecretLeakScan.FindLeak([(Kind, Secret)], [], ["nothing to see"], []).ShouldBeNull();

    private static IEnumerable<string> Forms()
    {
        var bytes = Encoding.UTF8.GetBytes(Secret);
        yield return Secret;
        yield return Uri.EscapeDataString(Secret);
        yield return Base64Url.EncodeToString(bytes);
        yield return Convert.ToHexString(bytes);
        yield return Convert.ToHexString(bytes).ToLowerInvariant();
        yield return Secret.ToUpperInvariant();
    }
}
