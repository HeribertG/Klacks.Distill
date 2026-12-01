// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Assistant.Skills;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

[TestFixture]
public class SkillResultTests
{
    private const string Marker = "LEAKMARKER-0e6b7a";

    [Test]
    public void The_string_form_of_a_result_shows_neither_its_data_nor_its_error_code()
    {
        var text = SkillResult.Ok(new { Topic = Marker }, containsExternalContent: true).ToString();
        var failure = SkillResult.Failure(Marker).ToString();

        text.ShouldNotContain(Marker);
        failure.ShouldNotContain(Marker);
        text.ShouldContain(nameof(SkillResult.Success));
    }

    [Test]
    public void Ok_and_failure_set_the_flags_they_name()
    {
        var ok = SkillResult.Ok(1, containsExternalContent: true, isDistillAuthored: true);
        var failure = SkillResult.Failure("invalid_parameters");

        ok.Success.ShouldBeTrue();
        ok.ContainsExternalContent.ShouldBeTrue();
        ok.IsDistillAuthored.ShouldBeTrue();
        failure.Success.ShouldBeFalse();
        failure.ErrorCode.ShouldBe("invalid_parameters");
        failure.Data.ShouldBeNull();
    }
}
