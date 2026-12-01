// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Text;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Services.Assistant.Pseudonymization;
using Shouldly;

namespace Klacks.Distill.Tests.Domain.Pseudonymization;

/// <summary>
/// The measurement behind <see cref="PseudonymDefaults.MaxPassMilliseconds"/>: a dictionary of 5000 names and a text of 100,000
/// characters with names, mail addresses, phone numbers and dates. The measured times are written to the test output. They come
/// from the unoptimised AgentBuild configuration, so a release build is faster; the limit is a ceiling for a slow runner.
/// </summary>
[TestFixture]
public class PseudonymPerformanceTests
{
    private const int NameCount = 5000;
    private const int TextLength = 100_000;
    private const int RandomSeed = 7;
    private const int FirstNameRotation = 10;
    private const int LastNameLetters = 26;

    private static readonly string[] FirstNames = ["Anna", "Beat", "Claudia", "Daniel", "Erika", "Fritz", "Gabriela", "Hans", "Irene", "Jürg"];

    [Test]
    public void Five_thousand_names_over_100k_characters_stay_under_the_limit()
    {
        var names = Enumerable.Range(1, NameCount).Select(index => $"{FirstNames[index % FirstNameRotation]} {LastName(index)}").ToList();
        var build = Stopwatch.StartNew();
        var dictionary = PseudonymDictionary.Build(names, [], []);
        build.Stop();

        var text = BuildText();
        var pass = Stopwatch.StartNew();
        var result = PseudonymTextPseudonymizer.Pseudonymize(text, dictionary, new PseudonymMap());
        pass.Stop();

        TestContext.WriteLine($"Dictionary build {build.ElapsedMilliseconds} ms, phrases {dictionary.PhraseCount}");
        TestContext.WriteLine($"Pass over {text.Length} characters {pass.ElapsedMilliseconds} ms");
        dictionary.PhraseCount.ShouldBeGreaterThan(NameCount);
        result.ShouldContain("NAME-");
        result.ShouldContain("MAIL-");
        result.ShouldNotContain(LastName(NameCount / 2));
        pass.ElapsedMilliseconds.ShouldBeLessThan(PseudonymDefaults.MaxPassMilliseconds);
        build.ElapsedMilliseconds.ShouldBeLessThan(PseudonymDefaults.MaxPassMilliseconds);
    }

    private static string BuildText()
    {
        var builder = new StringBuilder(TextLength);
        var random = new Random(RandomSeed);
        while (builder.Length < TextLength)
        {
            var index = random.Next(1, NameCount);
            builder.Append("Note from ").Append(FirstNames[index % FirstNameRotation]).Append(' ').Append(LastName(index))
                .Append(" (a").Append(index).Append("@example.ch, +41 79 123 45 67): meeting on 2026-11-20 from 08:00 to 17:00, ")
                .Append("please ask ").Append(LastName(index)).Append("s office about invoice 4711. ");
        }

        return builder.ToString();
    }

    private static string LastName(int number)
    {
        var letters = new StringBuilder("Zett");
        for (var rest = number; rest > 0; rest /= LastNameLetters)
        {
            letters.Append((char)('a' + rest % LastNameLetters));
        }

        return letters.ToString();
    }
}
