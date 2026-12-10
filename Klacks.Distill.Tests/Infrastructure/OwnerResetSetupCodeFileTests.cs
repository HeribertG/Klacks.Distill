// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Security;
using Klacks.Distill.Tests.Api;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// SetupCodeFile, used by the gate after the setup and by the confirmed owner reset (before the database is touched): it deletes the
/// setup code file and its temporary file, so the next start of the internet mode makes a new code and an older setup link stops
/// working; a file that cannot be deleted is reported, a missing one is no failure.
/// </summary>
[TestFixture]
public class OwnerResetSetupCodeFileTests
{
    private string _folder = null!;
    private string _file = null!;

    [SetUp]
    public void SetUp()
    {
        _folder = Path.Combine(Path.GetTempPath(), $"distill-reset-code-{Guid.NewGuid():N}");
        _file = Path.Combine(_folder, SetupCodeRules.FileName);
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
    public void The_reset_deletes_the_code_file_so_the_next_start_makes_a_new_code()
    {
        var logs = new LogCapture();
        var time = new AdjustableTimeProvider(DateTimeOffset.UnixEpoch);
        new SetupCodeGate(true, _file, time, new CapturingLogger<SetupCodeGate>(logs)).Issue();
        var code = File.ReadAllText(_file).Trim();
        File.WriteAllText(_file + SetupCodeRules.TemporaryFileSuffix, code);

        SetupCodeFile.TryDelete(_file).ShouldBeTrue();

        File.Exists(_file).ShouldBeFalse();
        File.Exists(_file + SetupCodeRules.TemporaryFileSuffix).ShouldBeFalse();
        var restarted = new SetupCodeGate(true, _file, time, new CapturingLogger<SetupCodeGate>(logs));
        restarted.Issue();
        File.ReadAllText(_file).Trim().ShouldNotBe(code);
        restarted.Verify(code).Result.ShouldBe(SetupCodeCheck.Refused);
    }

    [Test]
    public void A_code_made_after_a_reset_starts_a_new_age()
    {
        var logs = new LogCapture();
        var time = new AdjustableTimeProvider(DateTimeOffset.UnixEpoch);
        new SetupCodeGate(true, _file, time, new CapturingLogger<SetupCodeGate>(logs)).Issue();
        time.Advance(TimeSpan.FromDays(SetupCodeRules.MaxAgeDays - 1));
        SetupCodeFile.TryDelete(_file).ShouldBeTrue();
        new SetupCodeGate(true, _file, time, new CapturingLogger<SetupCodeGate>(logs)).Issue();
        var code = File.ReadAllText(_file).Trim();
        time.Advance(TimeSpan.FromDays(SetupCodeRules.MaxAgeDays - 1));

        var restarted = new SetupCodeGate(true, _file, time, new CapturingLogger<SetupCodeGate>(logs));
        restarted.Issue();

        File.ReadAllText(_file).Trim().ShouldBe(code);
        restarted.Verify(code).Result.ShouldBe(SetupCodeCheck.Accepted);
    }

    [Test]
    public void A_code_file_that_cannot_be_deleted_is_reported()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Ignore("An open file blocks its deletion only on Windows.");
        }

        Directory.CreateDirectory(_folder);
        File.WriteAllText(_file, "ABCD-EFGH-JKMN-PQRS");
        using (new FileStream(_file, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            SetupCodeFile.TryDelete(_file).ShouldBeFalse();
        }
    }

    [Test]
    public void A_missing_code_file_or_folder_is_no_failure()
    {
        SetupCodeFile.TryDelete(_file).ShouldBeTrue();
    }
}
