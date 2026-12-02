// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Options;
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
}
