// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Presentation.Hosting;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// The command <c>--reset-owner</c> and the setup code file: <c>--confirm</c> deletes the file, so the next start makes a new code;
/// without <c>--confirm</c> the file stays; a file that cannot be deleted stops the reset before the database is touched.
/// </summary>
[TestFixture]
[NonParallelizable]
public class OwnerResetCommandLineCodeFileTests
{
    private const string SetupCodePathKey = "Distill:Deployment:SetupCodePath";
    private const string KeptCode = "ABCD-EFGH-JKMN-PQRS";

    private string _folder = null!;
    private string _codeFile = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        await TestDatabase.RemoveOwnerAsync();
        _folder = Directory.CreateTempSubdirectory("distill-reset-cli-").FullName;
        _codeFile = Path.Combine(_folder, SetupCodeRules.FileName);
        File.WriteAllText(_codeFile, KeptCode);
    }

    [TearDown]
    public async Task TearDown()
    {
        await TestDatabase.RemoveOwnerAsync();
        Directory.Delete(_folder, recursive: true);
    }

    [Test]
    public async Task The_confirmed_reset_deletes_the_setup_code_file()
    {
        var exit = await OwnerResetCommandLine.RunAsync(Args(OwnerResetCommandLine.ConfirmSwitch));

        exit.ShouldBe(OwnerResetCommandLine.SucceededExitCode);
        File.Exists(_codeFile).ShouldBeFalse();
    }

    [Test]
    public async Task The_reset_without_confirmation_keeps_the_setup_code_file()
    {
        var exit = await OwnerResetCommandLine.RunAsync(Args());

        exit.ShouldBe(OwnerResetCommandLine.SucceededExitCode);
        File.ReadAllText(_codeFile).ShouldBe(KeptCode);
    }

    [Test]
    public async Task A_code_file_that_cannot_be_deleted_stops_the_reset_before_the_database()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Ignore("An open file blocks its deletion only on Windows.");
        }

        await using (var context = TestDatabase.CreateContext())
        {
            (await context.SignInEvents.CountAsync()).ShouldBe(0);
        }

        int exit;
        using (new FileStream(_codeFile, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            exit = await OwnerResetCommandLine.RunAsync(Args(OwnerResetCommandLine.ConfirmSwitch));
        }

        exit.ShouldBe(OwnerResetCommandLine.FailedExitCode);
        File.Exists(_codeFile).ShouldBeTrue();
        await using var after = TestDatabase.CreateContext();
        (await after.SignInEvents.CountAsync()).ShouldBe(0);
    }

    private string[] Args(params string[] switches) =>
    [
        OwnerResetCommandLine.ResetSwitch,
        .. switches,
        TestDatabase.ConnectionArgument,
        $"--{SetupCodePathKey}={_codeFile}",
    ];
}
