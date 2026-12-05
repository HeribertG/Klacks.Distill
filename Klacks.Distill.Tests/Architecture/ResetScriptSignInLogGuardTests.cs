// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Shouldly;

namespace Klacks.Distill.Tests.Architecture;

/// <summary>
/// The server script <c>reset-password.ps1</c> writes its row of the sign-in log in SQL, with the numbers of the closed lists spelled
/// out; they must stay the numbers of the enums, and the script must lift every lock of the brake in the same statement that removes
/// the owner. Removing the owner row takes every way in with it: the authenticator lives in that row, and the recovery codes, passkeys and
/// sessions belong to it with a cascading foreign key (proven on the database by <c>OwnerSecondFactorRepositoryTests</c>). The
/// command line reset (<c>OwnerReset</c>, Linux server) must run the same statement.
/// </summary>
[TestFixture]
public class ResetScriptSignInLogGuardTests
{
    private const string ScriptsFolder = "scripts";
    private const string ScriptName = "reset-password.ps1";
    private const string OwnerResetFolder = "Infrastructure/Persistence";
    private const string OwnerResetFile = "OwnerReset.cs";

    [Test]
    public void The_reset_script_writes_the_enum_numbers_and_lifts_the_locks_with_the_owner()
    {
        var script = File.ReadAllText(Path.Combine(Path.GetDirectoryName(RepositoryPaths.ApiRoot())!, ScriptsFolder, ScriptName));

        script.ShouldContain($"$signInResetKind = {(short)SignInEventKind.SignInReset}");
        script.ShouldContain($"$succeededOutcome = {(short)SignInEventOutcome.Succeeded}");
        script.ShouldContain($"$unknownPlatform = {(short)DevicePlatform.Unknown}");
        script.ShouldContain($"$otherBrowser = {(short)DeviceBrowser.Other}");
        script.ShouldContain("WITH removed AS (DELETE FROM owner_account RETURNING 1), unlocked AS (DELETE FROM auth_throttle RETURNING 1)");
        script.ShouldContain("INSERT INTO sign_in_event (id, occurred_utc, kind, outcome, device_platform, device_browser)");
    }

    [Test]
    public void The_command_line_reset_runs_the_same_statement_as_the_script()
    {
        var source = File.ReadAllText(Path.Combine(RepositoryPaths.ApiRoot(), OwnerResetFolder, OwnerResetFile));

        source.ShouldContain("WITH removed AS (DELETE FROM owner_account RETURNING 1), unlocked AS (DELETE FROM auth_throttle RETURNING 1)");
        source.ShouldContain("INSERT INTO sign_in_event (id, occurred_utc, kind, outcome, device_platform, device_browser)");
        source.ShouldContain("(short)SignInEventKind.SignInReset");
        source.ShouldContain("(short)SignInEventOutcome.Succeeded");
        source.ShouldContain("(short)DevicePlatform.Unknown");
        source.ShouldContain("(short)DeviceBrowser.Other");
    }
}
