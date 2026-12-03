// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// Builds the request of the start greeting: a fixed system text written by Distill and a message of lines that carry the language,
/// the day part, the numbers that are not zero and two yes/no hints, and nothing else. Never a name (not the owner's), an account,
/// a sender, a subject or a note text; so the request holds nothing the pseudonymisation would have to mask. The thinking of the model
/// is switched off. Also names the numbers a request carried, which the answer may repeat as digits.
/// @param apiModelId - The provider-side model id
/// @param language - The language of the interface (de, en, fr or it)
/// @param daypart - The day part in the installation's time zone
/// @param facts - The numbers of the greeting
/// </summary>

using System.Globalization;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Services.Assistant.Providers;

namespace Klacks.Distill.Api.Application.Assistant.Greeting;

internal static class StartGreetingPrompt
{
    internal const string SystemText =
        "You write the start greeting of Distill, an assistant that keeps the owner's notes. Write ONE short, friendly greeting of at "
        + "most two sentences in the language named in the facts. Tone: sober and warm, no humour, no emojis. Address the owner "
        + "informally in German and Italian and formally (vous) in French, and keep that form throughout. Use only the facts given and "
        + "invent nothing. Write numbers as digits. Mention at most the two most important facts; when nothing is urgent, say so "
        + "kindly. Do not list anything, ask no question, add no links, no markup and no preface, and never use a name.";

    private const string LanguageKey = "language";
    private const string DaypartKey = "daypart";
    private const string NewNotesKey = "new_notes";
    private const string OpenNotesKey = "open_notes";
    private const string DueTodayKey = "due_today";
    private const string DueTomorrowKey = "due_tomorrow";
    private const string OverdueKey = "overdue";
    private const string UrgentKey = "urgent";
    private const string FailingAccountsKey = "accounts_failing_to_fetch";
    private const string SignInLostKey = "account_needs_new_sign_in";
    private const string NothingUrgentKey = "nothing_urgent";
    private const string Separator = ": ";
    private const string Yes = "yes";
    private const string LineBreak = "\n";

    internal static LLMProviderRequest Build(string apiModelId, string language, StartGreetingDaypart daypart, StartGreetingFacts facts) => new()
    {
        ModelId = apiModelId,
        SystemPrompt = SystemText,
        Message = Message(language, daypart, facts),
        Temperature = StartGreetingDefaults.Temperature,
        MaxTokens = StartGreetingDefaults.MaxOutputTokens,
        ThinkingBudgetTokens = ThinkingBudgetConstants.Disabled,
        Stream = false,
    };

    internal static string Message(string language, StartGreetingDaypart daypart, StartGreetingFacts facts)
    {
        var lines = new List<string>
        {
            LanguageKey + Separator + StartGreetingDefaults.LanguageNames[language],
            DaypartKey + Separator + daypart.ToString().ToLowerInvariant(),
        };
        AddNumber(lines, NewNotesKey, facts.NewNotes);
        AddNumber(lines, OpenNotesKey, facts.OpenNotes);
        AddNumber(lines, DueTodayKey, facts.DueToday);
        AddNumber(lines, DueTomorrowKey, facts.DueTomorrow);
        AddNumber(lines, OverdueKey, facts.Overdue);
        AddNumber(lines, UrgentKey, facts.Urgent);
        AddNumber(lines, FailingAccountsKey, facts.FailingAccounts);
        if (facts.SignInLost)
        {
            lines.Add(SignInLostKey + Separator + Yes);
        }

        if (IsNothingUrgent(facts))
        {
            lines.Add(NothingUrgentKey + Separator + Yes);
        }

        return string.Join(LineBreak, lines);
    }

    internal static IReadOnlySet<string> SentNumbers(StartGreetingFacts facts) =>
        new[]
        {
            facts.NewNotes, facts.OpenNotes, facts.DueToday, facts.DueTomorrow, facts.Overdue, facts.Urgent, facts.FailingAccounts,
        }
        .Where(number => number > 0)
        .Select(number => number.ToString(CultureInfo.InvariantCulture))
        .ToHashSet(StringComparer.Ordinal);

    internal static int CountChars(LLMProviderRequest request) => request.SystemPrompt.Length + request.Message.Length;

    private static void AddNumber(List<string> lines, string key, int number)
    {
        if (number > 0)
        {
            lines.Add(key + Separator + number.ToString(CultureInfo.InvariantCulture));
        }
    }

    private static bool IsNothingUrgent(StartGreetingFacts facts) =>
        facts.DueToday == 0 && facts.Overdue == 0 && facts.Urgent == 0 && facts.FailingAccounts == 0 && !facts.SignInLost;
}
