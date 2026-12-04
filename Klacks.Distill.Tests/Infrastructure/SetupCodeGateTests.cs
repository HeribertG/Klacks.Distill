// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Infrastructure.Security;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// The one-time setup code of the internet mode: the code is written to its file (0600 outside Windows) and once to the log, it is
/// accepted in any letter case and with or without separators, a wrong one is counted and the sixth replaces the code, retiring deletes
/// the file, and the local mode never issues, writes or accepts anything.
/// </summary>
[TestFixture]
public class SetupCodeGateTests
{
    private string _folder = null!;
    private string _file = null!;
    private LogCapture _logs = null!;

    [SetUp]
    public void SetUp()
    {
        _folder = Path.Combine(Path.GetTempPath(), $"distill-setup-code-{Guid.NewGuid():N}");
        _file = Path.Combine(_folder, SetupCodeRules.FileName);
        _logs = new LogCapture();
    }

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Test]
    public void An_issued_code_is_in_the_file_and_once_in_the_log_and_is_accepted()
    {
        var gate = InternetGate();

        gate.Issue();

        var shown = ReadCode();
        shown.Length.ShouldBe(SetupCodeRules.Length + (SetupCodeRules.Length / SetupCodeRules.GroupLength) - 1);
        shown.Replace(SetupCodeRules.GroupSeparator.ToString(), string.Empty).ShouldAllBe(character => SetupCodeRules.Alphabet.Contains(character));
        _logs.AllText.Count(text => text.Contains(shown, StringComparison.Ordinal)).ShouldBe(1);
        gate.Verify(shown).ShouldBeTrue();
        gate.Verify(shown.ToLowerInvariant()).ShouldBeTrue();
        gate.Verify(" " + shown.Replace(SetupCodeRules.GroupSeparator, ' ') + " ").ShouldBeTrue();
    }

    [Test]
    public void The_file_is_readable_by_the_owner_only_outside_windows()
    {
        if (OperatingSystem.IsWindows())
        {
            Assert.Ignore("File modes are a Unix feature; on Windows the file inherits the folder's rights.");
        }

        InternetGate().Issue();

        File.GetUnixFileMode(_file).ShouldBe(UnixFileMode.UserRead | UnixFileMode.UserWrite);
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("AAAA-AAAA-AAAA-AAA")]
    public void A_missing_or_malformed_code_is_refused(string? candidate)
    {
        var gate = InternetGate();
        gate.Issue();

        gate.Verify(candidate).ShouldBeFalse();
    }

    [Test]
    public void A_code_longer_than_the_input_limit_is_refused()
    {
        var gate = InternetGate();
        gate.Issue();
        var padded = ReadCode() + new string(' ', SetupCodeRules.MaxInputLength);

        gate.Verify(padded).ShouldBeFalse();
    }

    [Test]
    public void The_sixth_wrong_code_replaces_the_code_and_the_old_one_no_longer_works()
    {
        var gate = InternetGate();
        gate.Issue();
        var first = ReadCode();

        for (var attempt = 1; attempt < SetupCodeRules.MaxFailedAttempts; attempt++)
        {
            gate.Verify(WrongCode(first)).ShouldBeFalse();
            ReadCode().ShouldBe(first);
        }

        gate.Verify(WrongCode(first)).ShouldBeFalse();

        var second = ReadCode();
        second.ShouldNotBe(first);
        gate.Verify(first).ShouldBeFalse();
        gate.Verify(second).ShouldBeTrue();
    }

    [Test]
    public void A_right_code_is_accepted_after_a_wrong_one()
    {
        var gate = InternetGate();
        gate.Issue();
        var code = ReadCode();

        gate.Verify(WrongCode(code)).ShouldBeFalse();
        gate.Verify(code).ShouldBeTrue();
    }

    [Test]
    public void Retiring_deletes_the_file_and_refuses_the_old_code()
    {
        var gate = InternetGate();
        gate.Issue();
        var code = ReadCode();

        gate.Retire();

        File.Exists(_file).ShouldBeFalse();
        gate.Verify(code).ShouldBeFalse();
    }

    [Test]
    public void Without_an_issued_code_every_candidate_is_refused()
    {
        InternetGate().Verify("AAAA-AAAA-AAAA-AAAA").ShouldBeFalse();
    }

    [Test]
    public void The_local_mode_issues_writes_logs_and_accepts_nothing()
    {
        var gate = new SetupCodeGate(false, _file, new CapturingLogger<SetupCodeGate>(_logs));

        gate.Issue();

        gate.IsRequired.ShouldBeFalse();
        File.Exists(_file).ShouldBeFalse();
        Directory.Exists(_folder).ShouldBeFalse();
        _logs.Messages.ShouldBeEmpty();
        gate.Verify("AAAA-AAAA-AAAA-AAAA").ShouldBeFalse();
    }

    private SetupCodeGate InternetGate() => new(true, _file, new CapturingLogger<SetupCodeGate>(_logs));

    private string ReadCode() => File.ReadAllText(_file).Trim();

    private static string WrongCode(string code) =>
        string.Concat(code.Select(character => character == SetupCodeRules.GroupSeparator
            ? character
            : SetupCodeRules.Alphabet[(SetupCodeRules.Alphabet.IndexOf(character) + 1) % SetupCodeRules.Alphabet.Length]));
}
