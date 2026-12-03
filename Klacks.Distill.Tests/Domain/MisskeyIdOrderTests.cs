// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Klacks.Distill.Api.Domain.Services;
using Shouldly;

namespace Klacks.Distill.Tests.Domain;

/// <summary>
/// The cursor compares ids with <see cref="NotificationCursorRule.CompareIds"/> (shorter is smaller, equal length ordinal). That is
/// right for Misskey only because a server uses one id format of fixed length whose leading characters are the creation time. Each
/// format is rebuilt here from its rule (fixed length, zero-padded time prefix in the format's own alphabet), and ids made the smallest
/// step the format resolves apart, and one year apart, must order by creation time.
/// </summary>
[TestFixture]
public class MisskeyIdOrderTests
{
    private const string Base36Digits = "0123456789abcdefghijklmnopqrstuvwxyz";
    private const string CrockfordDigits = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";
    private const string Suffix = "0000000000000000";
    private const long MillisecondsPerSecond = 1000;
    private const long MillisecondsPerYear = 365L * 24 * 60 * 60 * 1000;
    private const int AidTimeLength = 8;
    private const int AidLength = 10;
    private const int AidxLength = 16;
    private const int MeidTimeLength = 12;
    private const int MeidLength = 24;
    private const int MeidgTimeLength = 11;
    private const int MeidgLength = 24;
    private const int ObjectIdLength = 24;
    private const int ObjectIdTimeLength = 8;
    private const int UlidTimeLength = 10;
    private const int UlidLength = 26;
    private const int HexRadix = 16;
    private const int Base36Radix = 36;
    private const int CrockfordRadix = 32;

    private static readonly DateTime AidEpoch = new(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    private static readonly long BaseMillisecondsSinceEpoch = (long)(new DateTime(2026, 12, 3, 8, 0, 0, DateTimeKind.Utc) - DateTime.UnixEpoch).TotalMilliseconds;

    private static readonly Format[] Formats =
    [
        new("aid", AidLength, 1, Aid),
        new("aidx", AidxLength, 1, Aidx),
        new("meid", MeidLength, 1, Meid),
        new("meidg", MeidgLength, 1, Meidg),
        new("objectid", ObjectIdLength, MillisecondsPerSecond, ObjectId),
        new("ulid", UlidLength, 1, Ulid),
    ];

    private sealed record Format(string Name, int Length, long ResolutionMilliseconds, Func<long, string> Build);

    [Test]
    public void Within_each_format_compare_ids_follows_creation_time()
    {
        foreach (var format in Formats)
        {
            var first = format.Build(BaseMillisecondsSinceEpoch);
            var nextStep = format.Build(BaseMillisecondsSinceEpoch + format.ResolutionMilliseconds);
            var nextYear = format.Build(BaseMillisecondsSinceEpoch + MillisecondsPerYear);

            MisskeyId.IsId(first).ShouldBeTrue(format.Name);
            MisskeyId.IsId(nextStep).ShouldBeTrue(format.Name);
            MisskeyId.IsId(nextYear).ShouldBeTrue(format.Name);
            NotificationCursorRule.CompareIds(first, nextStep).ShouldBeLessThan(0, format.Name);
            NotificationCursorRule.CompareIds(nextStep, first).ShouldBeGreaterThan(0, format.Name);
            NotificationCursorRule.CompareIds(first, nextYear).ShouldBeLessThan(0, format.Name);
            NotificationCursorRule.CompareIds(nextStep, nextYear).ShouldBeLessThan(0, format.Name);
            NotificationCursorRule.CompareIds(first, first).ShouldBe(0, format.Name);
        }
    }

    [Test]
    public void Every_format_has_one_fixed_length_whatever_the_time()
    {
        var times = new[] { BaseMillisecondsSinceEpoch, BaseMillisecondsSinceEpoch + 1, BaseMillisecondsSinceEpoch + MillisecondsPerYear };

        foreach (var format in Formats)
        {
            times.Select(time => format.Build(time).Length).Distinct().ShouldBe([format.Length], format.Name);
        }
    }

    [Test]
    public void The_longest_and_the_shortest_format_are_the_bounds_of_the_id_rule()
    {
        Formats.Min(format => format.Length).ShouldBe(MisskeyId.MinLength);
        Formats.Max(format => format.Length).ShouldBe(MisskeyId.MaxLength);
    }

    [Test]
    public void A_variable_length_encoding_would_break_the_rule_which_is_why_the_formats_are_fixed()
    {
        const string earlierButLonger = "00000001aaaaaaaa";
        const string laterButShorter = "00000002aa";

        NotificationCursorRule.CompareIds(earlierButLonger, laterButShorter).ShouldBeGreaterThan(0);
    }

    private static string Aid(long unixMilliseconds) =>
        Pad(ToRadix(unixMilliseconds - AidEpochMilliseconds(), Base36Digits, Base36Radix), AidTimeLength) + Suffix[..(AidLength - AidTimeLength)];

    private static string Aidx(long unixMilliseconds) =>
        Pad(ToRadix(unixMilliseconds - AidEpochMilliseconds(), Base36Digits, Base36Radix), AidTimeLength) + Suffix[..(AidxLength - AidTimeLength)];

    private static string Meid(long unixMilliseconds) =>
        Pad(ToRadix(unixMilliseconds, Base36Digits[..HexRadix], HexRadix), MeidTimeLength) + Suffix[..(MeidLength - MeidTimeLength)];

    private static string Meidg(long unixMilliseconds) =>
        "g" + Pad(ToRadix(unixMilliseconds, Base36Digits[..HexRadix], HexRadix), MeidgTimeLength) + Suffix[..(MeidgLength - 1 - MeidgTimeLength)];

    private static string ObjectId(long unixMilliseconds) =>
        Pad(ToRadix(unixMilliseconds / MillisecondsPerSecond, Base36Digits[..HexRadix], HexRadix), ObjectIdTimeLength)
        + Suffix[..(ObjectIdLength - ObjectIdTimeLength)];

    private static string Ulid(long unixMilliseconds) =>
        Pad(ToRadix(unixMilliseconds, CrockfordDigits, CrockfordRadix), UlidTimeLength) + Suffix[..(UlidLength - UlidTimeLength)];

    private static long AidEpochMilliseconds() => (long)(AidEpoch - DateTime.UnixEpoch).TotalMilliseconds;

    private static string Pad(string value, int length) => value.PadLeft(length, '0');

    private static string ToRadix(long value, string digits, int radix)
    {
        value.ShouldBeGreaterThanOrEqualTo(0, value.ToString(CultureInfo.InvariantCulture));
        if (value == 0)
        {
            return digits[0].ToString();
        }

        var characters = new Stack<char>();
        for (var rest = value; rest > 0; rest /= radix)
        {
            characters.Push(digits[(int)(rest % radix)]);
        }

        return new string(characters.ToArray());
    }
}
