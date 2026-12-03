// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// Counts the action transactions of a test: how many were begun, committed and rolled back (disposed without a commit). A rollback
/// also drops the audit rows added in it; the in-memory world cannot undo a command, so a test proves the rollback of a change by
/// these counts, and the real rollback is proven against the database.
/// </summary>
/// <param name="audit">The audit whose rows a rollback drops</param>
internal sealed class FakeAssistantActionTransactions(FakeAssistantActionLog audit) : IAssistantActionTransactions
{
    internal FakeAssistantActionLog Audit => audit;

    internal int Begun { get; private set; }

    internal int Committed { get; private set; }

    internal int RolledBack { get; private set; }

    public Task<IAssistantActionTransaction> BeginAsync(CancellationToken cancellationToken)
    {
        Begun++;
        return Task.FromResult<IAssistantActionTransaction>(new Transaction(this, audit.Entries.Count));
    }

    private sealed class Transaction(FakeAssistantActionTransactions owner, int auditRowsBefore) : IAssistantActionTransaction
    {
        private bool _committed;

        public Task CommitAsync(CancellationToken cancellationToken)
        {
            _committed = true;
            owner.Committed++;
            return Task.CompletedTask;
        }

        public ValueTask DisposeAsync()
        {
            if (!_committed)
            {
                owner.RolledBack++;
                owner.Audit.Entries.RemoveRange(auditRowsBefore, owner.Audit.Entries.Count - auditRowsBefore);
            }

            return ValueTask.CompletedTask;
        }
    }
}
