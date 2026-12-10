// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Security;
using Klacks.Distill.Tests.Api;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// The one-time setup code of the internet mode: the code is written to its file (0600 outside Windows) and never to the log (the log
/// names the command that shows the setup link once per issue), it is
/// accepted in any letter case and with or without separators, it is never replaced while the setup is open (a new gate, as after a
/// restart, keeps the code still in the file; a damaged file gets a new code), six wrong codes block every
/// check for fifteen minutes (also the right code), a failed write keeps the previous code, retiring deletes the file and never throws,
/// and the local mode never issues, writes, accepts or deletes anything.
/// </summary>
[TestFixture]
public class SetupCodeGateTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 4, 20, 0, 0, TimeSpan.Zero);

    private string _folder = null!;
    private string _file = null!;
    private LogCapture _logs = null!;
    private AdjustableTimeProvider _time = null!;

    [SetUp]
    public void SetUp()
    {
        _folder = Path.Combine(Path.GetTempPath(), $"distill-setup-code-{Guid.NewGuid():N}");
        _file = Path.Combine(_folder, SetupCodeRules.FileName);
        _logs = new LogCapture();
        _time = new AdjustableTimeProvider(Start);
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
    public void An_issued_code_is_in_the_file_and_is_accepted()
    {
        var gate = InternetGate();

        gate.Issue();

        var shown = ReadCode();
        shown.Length.ShouldBe(SetupCodeRules.Length + (SetupCodeRules.Length / SetupCodeRules.GroupLength) - 1);
        shown.Replace(SetupCodeRules.GroupSeparator.ToString(), string.Empty).ShouldAllBe(character => SetupCodeRules.Alphabet.Contains(character));
        gate.Verify(shown).Result.ShouldBe(SetupCodeCheck.Accepted);
        gate.Verify(shown.ToLowerInvariant()).Result.ShouldBe(SetupCodeCheck.Accepted);
        gate.Verify(" " + shown.Replace(SetupCodeRules.GroupSeparator, ' ') + " ").Result.ShouldBe(SetupCodeCheck.Accepted);
    }

    [Test]
    public void The_log_never_holds_the_code_and_names_the_setup_link_command_once_per_issue()
    {
        var gate = InternetGate();

        gate.Issue();

        var shown = ReadCode();
        var compact = shown.Replace(SetupCodeRules.GroupSeparator.ToString(), string.Empty);
        _logs.AllText.ShouldNotContain(text => text.Contains(shown, StringComparison.OrdinalIgnoreCase)
            || text.Contains(compact, StringComparison.OrdinalIgnoreCase));
        _logs.Messages.Count(message => message.Contains($"sudo {SetupCodeRules.LinkCommand}", StringComparison.Ordinal)).ShouldBe(1);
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

        gate.Verify(candidate).Result.ShouldBe(SetupCodeCheck.Refused);
    }

    [Test]
    public void A_code_longer_than_the_input_limit_is_refused()
    {
        var gate = InternetGate();
        gate.Issue();

        gate.Verify(ReadCode() + new string(' ', SetupCodeRules.MaxInputLength)).Result.ShouldBe(SetupCodeCheck.Refused);
    }

    [Test]
    public void Six_wrong_codes_block_every_check_for_fifteen_minutes_and_the_code_stays_the_same()
    {
        var gate = InternetGate();
        gate.Issue();
        var code = ReadCode();

        for (var attempt = 0; attempt < SetupCodeRules.MaxFailedAttempts; attempt++)
        {
            gate.Verify(WrongCode(code)).Result.ShouldBe(SetupCodeCheck.Refused);
        }

        var blocked = gate.Verify(code);
        blocked.Result.ShouldBe(SetupCodeCheck.Blocked);
        blocked.RetryAfter.ShouldBe(TimeSpan.FromMinutes(SetupCodeRules.BlockMinutes));
        ReadCode().ShouldBe(code);

        _time.Advance(TimeSpan.FromMinutes(SetupCodeRules.BlockMinutes) - TimeSpan.FromSeconds(1));
        gate.Verify(code).Result.ShouldBe(SetupCodeCheck.Blocked);

        _time.Advance(TimeSpan.FromSeconds(1));
        gate.Verify(code).Result.ShouldBe(SetupCodeCheck.Accepted);
    }

    [Test]
    public void After_a_block_the_count_starts_again()
    {
        var gate = InternetGate();
        gate.Issue();
        var code = ReadCode();
        for (var attempt = 0; attempt < SetupCodeRules.MaxFailedAttempts; attempt++)
        {
            gate.Verify(WrongCode(code));
        }

        _time.Advance(TimeSpan.FromMinutes(SetupCodeRules.BlockMinutes));
        for (var attempt = 1; attempt < SetupCodeRules.MaxFailedAttempts; attempt++)
        {
            gate.Verify(WrongCode(code)).Result.ShouldBe(SetupCodeCheck.Refused);
        }

        gate.Verify(code).Result.ShouldBe(SetupCodeCheck.Accepted);
    }

    [Test]
    public void A_failed_write_throws_and_keeps_the_previous_code()
    {
        var gate = InternetGate();
        gate.Issue();
        var code = ReadCode();
        File.Delete(_file);
        Directory.CreateDirectory(_file);

        Should.Throw<Exception>(gate.Issue);

        gate.Verify(code).Result.ShouldBe(SetupCodeCheck.Accepted);
    }

    [Test]
    public void Retiring_deletes_the_file_and_refuses_the_old_code()
    {
        var gate = InternetGate();
        gate.Issue();
        var code = ReadCode();

        gate.Retire();

        File.Exists(_file).ShouldBeFalse();
        gate.Verify(code).Result.ShouldBe(SetupCodeCheck.Refused);
    }

    [Test]
    public void Retiring_never_throws_when_the_file_cannot_be_deleted_and_still_forgets_the_code()
    {
        var gate = InternetGate();
        gate.Issue();
        var code = ReadCode();
        using (new FileStream(_file, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            Should.NotThrow(gate.Retire);
        }

        gate.Verify(code).Result.ShouldBe(SetupCodeCheck.Refused);
        if (OperatingSystem.IsWindows())
        {
            File.Exists(_file).ShouldBeTrue();
            _logs.Messages.ShouldContain(message => message.Contains("could not be deleted", StringComparison.Ordinal));
        }
    }

    [Test]
    public void Without_an_issued_code_every_candidate_is_refused()
    {
        InternetGate().Verify("AAAA-AAAA-AAAA-AAAA").Result.ShouldBe(SetupCodeCheck.Refused);
    }

    [Test]
    public void The_local_mode_issues_writes_logs_accepts_and_deletes_nothing()
    {
        var gate = new SetupCodeGate(false, _file, _time, new CapturingLogger<SetupCodeGate>(_logs));

        gate.Issue();

        gate.IsRequired.ShouldBeFalse();
        File.Exists(_file).ShouldBeFalse();
        Directory.Exists(_folder).ShouldBeFalse();
        _logs.Messages.ShouldBeEmpty();
        gate.Verify("AAAA-AAAA-AAAA-AAAA").Result.ShouldBe(SetupCodeCheck.Refused);

        Directory.CreateDirectory(_folder);
        File.WriteAllText(_file, "not the gate's file");
        gate.Retire();
        File.Exists(_file).ShouldBeTrue();
    }

    [Test]
    public void A_new_gate_keeps_the_code_still_in_the_file_so_a_restart_keeps_the_setup_link()
    {
        InternetGate().Issue();
        var code = ReadCode();

        var restarted = InternetGate();
        restarted.Issue();

        ReadCode().ShouldBe(code);
        restarted.Verify(code).Result.ShouldBe(SetupCodeCheck.Accepted);
        _logs.AllText.ShouldNotContain(text => text.Contains(code, StringComparison.OrdinalIgnoreCase));
    }

    [TestCase("damaged")]
    [TestCase("IIII-IIII-IIII-IIII")]
    [TestCase("")]
    public void A_damaged_code_file_gets_a_new_code_at_the_start(string content)
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(_file, content);
        var gate = InternetGate();

        gate.Issue();

        var code = ReadCode();
        code.ShouldNotBe(content);
        SetupCodeGate.Normalize(code).ShouldNotBeNull().ShouldAllBe(character => SetupCodeRules.Alphabet.Contains(character));
        gate.Verify(code).Result.ShouldBe(SetupCodeCheck.Accepted);
        gate.Verify(content).Result.ShouldBe(SetupCodeCheck.Refused);
    }

    [Test]
    public void A_code_file_longer_than_the_input_limit_gets_a_new_code()
    {
        Directory.CreateDirectory(_folder);
        var padded = "ABCD-EFGH-JKMN-PQRS" + new string(' ', SetupCodeRules.MaxInputLength);
        File.WriteAllText(_file, padded);

        InternetGate().Issue();

        ReadCode().ShouldNotBe("ABCD-EFGH-JKMN-PQRS");
    }

    [Test]
    public void A_kept_code_file_is_readable_by_the_owner_only_again_outside_windows()
    {
        if (OperatingSystem.IsWindows())
        {
            Assert.Ignore("File modes are a Unix feature; on Windows the file inherits the folder's rights.");
        }

        InternetGate().Issue();
        File.SetUnixFileMode(_file, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead | UnixFileMode.OtherRead);

        InternetGate().Issue();

        File.GetUnixFileMode(_file).ShouldBe(UnixFileMode.UserRead | UnixFileMode.UserWrite);
    }

    [Test]
    public void After_retiring_the_next_start_makes_a_new_code()
    {
        var gate = InternetGate();
        gate.Issue();
        var code = ReadCode();
        gate.Retire();

        var restarted = InternetGate();
        restarted.Issue();

        ReadCode().ShouldNotBe(code);
        restarted.Verify(code).Result.ShouldBe(SetupCodeCheck.Refused);
    }

    [Test]
    public void The_write_leaves_no_temporary_file_behind()
    {
        InternetGate().Issue();

        File.Exists(_file + SetupCodeRules.TemporaryFileSuffix).ShouldBeFalse();
        Directory.GetFiles(_folder).ShouldBe([_file]);
    }

    private SetupCodeGate InternetGate() => new(true, _file, _time, new CapturingLogger<SetupCodeGate>(_logs));

    private string ReadCode() => File.ReadAllText(_file).Trim();

    private static string WrongCode(string code) =>
        string.Concat(code.Select(character => character == SetupCodeRules.GroupSeparator
            ? character
            : SetupCodeRules.Alphabet[(SetupCodeRules.Alphabet.IndexOf(character) + 1) % SetupCodeRules.Alphabet.Length]));
}
