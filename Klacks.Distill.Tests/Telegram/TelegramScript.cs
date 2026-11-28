// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Reflection;
using TL;

namespace Klacks.Distill.Tests.Telegram;

/// <summary>
/// Canned answers of <see cref="ScriptedTelegramClient"/> by request type: each request type has a queue of answers (an object or an
/// exception to throw); the last answer of a queue repeats. A request without an answer fails the test, and so does, when
/// <see cref="RefusesLibraryDefaults"/> is set, a request with an int field left at the helpers' default <c>int.MaxValue</c>.
/// </summary>
internal sealed class TelegramScript
{
    private readonly Dictionary<Type, Queue<Func<object, object>>> _answers = [];

    internal List<object> Sent { get; } = [];

    internal int Connects { get; set; }

    internal TaskCompletionSource? Hold { get; set; }

    internal bool RefusesLibraryDefaults { get; init; }

    internal async Task<T> ReplyAsync<T>(IMethod<T> query)
    {
        if (Hold is { } hold)
        {
            await hold.Task;
        }

        return Reply(query);
    }

    internal TelegramScript Answer<TRequest>(Func<TRequest, object> answer)
    {
        QueueOf(typeof(TRequest)).Enqueue(request => answer((TRequest)request));
        return this;
    }

    internal TelegramScript Fail<TRequest>(Exception exception) => Answer<TRequest>(_ => throw exception);

    internal T Reply<T>(IMethod<T> query)
    {
        Sent.Add(query);
        if (RefusesLibraryDefaults && LibraryDefaultFields(query).FirstOrDefault() is { } field)
        {
            throw new InvalidOperationException($"{query.GetType().Name}.{field} carries the library default int.MaxValue.");
        }

        if (!_answers.TryGetValue(query.GetType(), out var queue) || queue.Count == 0)
        {
            throw new InvalidOperationException($"No scripted Telegram answer for {query.GetType().Name}.");
        }

        var answer = queue.Count > 1 ? queue.Dequeue() : queue.Peek();
        return (T)answer(query);
    }

    internal static IEnumerable<string> LibraryDefaultFields(object query) =>
        query.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance)
            .Where(field => field.FieldType == typeof(int) && (int)field.GetValue(query)! == int.MaxValue)
            .Select(field => field.Name);

    private Queue<Func<object, object>> QueueOf(Type type)
    {
        if (!_answers.TryGetValue(type, out var queue))
        {
            queue = new Queue<Func<object, object>>();
            _answers[type] = queue;
        }

        return queue;
    }
}
