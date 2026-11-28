// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.ExceptionServices;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Exceptions;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// Awaits a Telegram call that can authorize the new session of a sign-in (code request, resend, code, password). The call itself is
/// started without a token, so the task awaited here is the library's own request, which cannot be cancelled. After
/// <see cref="TelegramSignInRules.CallTimeoutSeconds"/> the wait gives up; it then waits up to
/// <see cref="TelegramSignInRules.InFlightSettleSeconds"/> more for the request to settle (whatever its result), so that a log-out sent
/// next is not sent ahead of a sign-in still under way. A request that succeeded within that wait is taken as its real result (the
/// sign-in goes on); one that failed within it with a <see cref="TelegramCallException"/> rethrows that exception, so that the caller's
/// flood and refusal branches run as for an answer inside the first bound; any other failure within it is reported as the timeout,
/// <see cref="OperationCanceledException"/>. A request
/// that has not settled by then is reported as <see cref="TelegramCallUnsettledException"/>: it may still authorize the session after
/// the log-out, so the caller must answer that a session may remain whatever the log-out returns; its later failure is observed.
/// </summary>
public static class TelegramAuthorizingCall
{
    /// <param name="call">The started request</param>
    /// <param name="timeProvider">Drives both bounds</param>
    public static async Task<T> AwaitAsync<T>(Task<T> call, TimeProvider timeProvider)
    {
        try
        {
            return await call.WaitAsync(TimeSpan.FromSeconds(TelegramSignInRules.CallTimeoutSeconds), timeProvider);
        }
        catch (TimeoutException)
        {
            await ((Task)call).WaitAsync(TimeSpan.FromSeconds(TelegramSignInRules.InFlightSettleSeconds), timeProvider)
                .ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            if (!call.IsCompleted)
            {
                _ = call.ContinueWith(
                    static abandoned => abandoned.Exception, CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted, TaskScheduler.Default);
                throw new TelegramCallUnsettledException();
            }

            if (call.IsCompletedSuccessfully)
            {
                return call.Result;
            }

            if (call.Exception?.InnerException is TelegramCallException telegramFailure)
            {
                ExceptionDispatchInfo.Throw(telegramFailure);
            }

            throw new OperationCanceledException();
        }
    }
}
