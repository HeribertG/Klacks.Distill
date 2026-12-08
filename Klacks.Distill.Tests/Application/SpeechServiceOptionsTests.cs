// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Domain.Constants;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The configured address of the local speech service: the default is where the start script starts Klacks.Stt; an allowed address
/// is normalised with a trailing slash; plain http to another machine, user info, a query, a fragment, other schemes and anything
/// that is no absolute address are refused (the API then does not start).
/// </summary>
[TestFixture]
public class SpeechServiceOptionsTests
{
    [Test]
    public void The_default_is_the_address_the_start_script_starts_klacks_stt_at() =>
        new SpeechServiceOptions().NormalizedLocalSttUrl.ShouldBe("http://127.0.0.1:5095/");

    [TestCase("http://127.0.0.1:5095", "http://127.0.0.1:5095/")]
    [TestCase(" http://localhost:5200 ", "http://localhost:5200/")]
    [TestCase("http://[::1]:5200/", "http://[::1]:5200/")]
    [TestCase("https://stt.example.org/base", "https://stt.example.org/base/")]
    public void An_allowed_address_is_normalised(string configured, string expected) =>
        new SpeechServiceOptions { LocalSttUrl = configured }.NormalizedLocalSttUrl.ShouldBe(expected);

    [TestCase("")]
    [TestCase("   ")]
    [TestCase("http://stt.example.org/")]
    [TestCase("http://192.168.1.20:5095/")]
    [TestCase("http://localhost.example.org/")]
    [TestCase("https://user:secret@stt.example.org/")]
    [TestCase("https://stt.example.org/?key=1")]
    [TestCase("https://stt.example.org/#part")]
    [TestCase("ftp://stt.example.org/")]
    [TestCase("stt.example.org")]
    [TestCase("not a url")]
    public void A_refused_address_has_no_normalised_form(string configured) =>
        new SpeechServiceOptions { LocalSttUrl = configured }.NormalizedLocalSttUrl.ShouldBeNull();

    [Test]
    public void The_internal_service_host_is_allowed_over_http_when_a_key_is_set() =>
        new SpeechServiceOptions { LocalSttUrl = "http://distill-stt:8000", InternalServiceHost = "distill-stt", ApiKey = "k" }
            .NormalizedLocalSttUrl.ShouldBe("http://distill-stt:8000/");

    [TestCase("http://distill-stt:8000", "distill-stt", null)]
    [TestCase("http://other:8000", "distill-stt", "k")]
    [TestCase("http://distill-stt.example.org:8000", "distill-stt.example.org", "k")]
    [TestCase("http://10.213.0.34:8000", "10.213.0.34", "k")]
    [TestCase("http://user:pw@distill-stt:8000", "distill-stt", "k")]
    [TestCase("http://distill-stt:8000/?a=1", "distill-stt", "k")]
    [TestCase("http://distill-stt:8000", "", "k")]
    [TestCase("http://distill-stt.:8000", "distill-stt", "k")]
    [TestCase("http://distill-stt:8000", "distill-stt\n", "k")]
    [TestCase("http://Distill-Stt:8000", "Distill-Stt", "k")]
    [TestCase("http://distill-stt:8000", "Distill-Stt", "k")]
    [TestCase("http://xn--stt-5qa:8000", "xn--stt-5qa", "k")]
    [TestCase("http://distill-stt:8000/#x", "distill-stt", "k")]
    public void Anything_else_stays_refused(string url, string host, string? key) =>
        new SpeechServiceOptions { LocalSttUrl = url, InternalServiceHost = host, ApiKey = key }.NormalizedLocalSttUrl.ShouldBeNull();

    [Test]
    public void An_internal_address_longer_than_the_column_is_refused() =>
        new SpeechServiceOptions
        {
            LocalSttUrl = "http://distill-stt:8000/" + new string('a', FieldLimits.UrlLength), InternalServiceHost = "distill-stt", ApiKey = "k",
        }.NormalizedLocalSttUrl.ShouldBeNull();
}
