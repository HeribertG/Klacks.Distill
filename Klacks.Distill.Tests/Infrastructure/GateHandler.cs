// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// A test handler that holds every request for one path until <see cref="Release"/> is called and passes everything else through.
/// </summary>
/// <param name="inner">The handler the requests are forwarded to</param>
/// <param name="path">The path whose requests are held</param>
internal sealed class GateHandler(HttpMessageHandler inner, string path) : DelegatingHandler(inner)
{
    private readonly TaskCompletionSource _open = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int _held;

    internal async Task WaitUntilHeldAsync(int count)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        while (Volatile.Read(ref _held) < count)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(10), timeout.Token);
        }
    }

    internal void Release() => _open.TrySetResult();

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (request.RequestUri!.AbsolutePath.TrimStart('/') == path)
        {
            Interlocked.Increment(ref _held);
            await _open.Task.WaitAsync(cancellationToken);
        }

        return await base.SendAsync(request, cancellationToken);
    }
}
