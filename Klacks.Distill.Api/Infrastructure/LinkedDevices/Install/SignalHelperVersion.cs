// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.RegularExpressions;

namespace Klacks.Distill.Api.Infrastructure.LinkedDevices.Install;

/// <summary>
/// The version in a Signal helper release tag <c>distill-sm-vYYYY.MM.N</c>, ordered by year, month and number.
/// </summary>
/// <param name="Year">YYYY</param>
/// <param name="Month">MM</param>
/// <param name="Number">N, counting within the month</param>
public sealed partial record SignalHelperVersion(int Year, int Month, int Number) : IComparable<SignalHelperVersion>
{
    private const string YearGroup = "year";
    private const string MonthGroup = "month";
    private const string NumberGroup = "number";

    public static SignalHelperVersion? FromTag(string? tag)
    {
        var match = tag is null ? Match.Empty : TagPattern().Match(tag);
        return match.Success
            && int.TryParse(match.Groups[YearGroup].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var year)
            && int.TryParse(match.Groups[MonthGroup].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var month)
            && int.TryParse(match.Groups[NumberGroup].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var number)
                ? new SignalHelperVersion(year, month, number)
                : null;
    }

    public int CompareTo(SignalHelperVersion? other) =>
        other is null ? 1 : (Year, Month, Number).CompareTo((other.Year, other.Month, other.Number));

    public static bool operator >(SignalHelperVersion left, SignalHelperVersion right) => left.CompareTo(right) > 0;

    public static bool operator <(SignalHelperVersion left, SignalHelperVersion right) => left.CompareTo(right) < 0;

    public static bool operator >=(SignalHelperVersion left, SignalHelperVersion right) => left.CompareTo(right) >= 0;

    public static bool operator <=(SignalHelperVersion left, SignalHelperVersion right) => left.CompareTo(right) <= 0;

    [GeneratedRegex(@"^distill-sm-v(?<year>\d{4})\.(?<month>\d{2})\.(?<number>\d{1,6})$")]
    private static partial Regex TagPattern();
}
