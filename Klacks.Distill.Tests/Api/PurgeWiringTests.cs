// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Tests.Integration;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// The pipeline the application's own composition hands out really purges: a pass over a source that reads nothing (the only account
/// is switched off) deletes a note whose 90 days are over from the database. The note list alone could not show this, because it hides
/// such a note whether or not the purge ran.
/// </summary>
[TestFixture]
public class PurgeWiringTests
{
    private const int ExpiredAgeDays = 100;

    private static readonly Guid Account = Guid.Parse("11111111-1111-1111-1111-111111111111");

    [SetUp]
    public async Task SetUp() => await TestDatabase.ResetAsync();

    [Test]
    public async Task A_pass_of_the_composed_pipeline_deletes_an_expired_note()
    {
        await PurgeSeed.AddMailAccountAsync(Account, 7, 1000, isEnabled: false);
        await PurgeSeed.AddNoteAsync(Account, "7:1", DateTime.UtcNow.AddDays(-ExpiredAgeDays));
        await using var factory = new DistillApiFactory();
        await using var scope = factory.Services.CreateAsyncScope();

        var result = await scope.ServiceProvider.GetRequiredService<IDistillPipeline>().RunOnceAsync(CancellationToken.None);

        (await PurgeSeed.NoteCountAsync()).ShouldBe(0);
        (await PurgeSeed.RefsAsync()).ShouldBeEmpty();
        result.NotesPurged.ShouldBe(1);
    }
}
