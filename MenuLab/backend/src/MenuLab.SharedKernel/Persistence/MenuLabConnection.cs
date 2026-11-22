using System.Data;
using System.Data.Common;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace MenuLab.SharedKernel.Persistence;

/// <summary>
/// One SQL connection per request scope, shared by every module DbContext, so an operation spanning modules
/// (e.g. organization sign-up) can run in one local transaction without a distributed transaction.
/// </summary>
public sealed class MenuLabConnection(string connectionString) : IAsyncDisposable, IDisposable
{
    private readonly List<DbContext> _contexts = [];

    public SqlConnection Connection { get; } = new(connectionString);

    public DbTransaction? Transaction { get; private set; }

    internal void Attach(DbContext context)
    {
        _contexts.Add(context);
        if (Transaction is not null)
            context.Database.UseTransaction(Transaction);
    }

    /// <summary>Begins a transaction on the shared connection and enlists every module DbContext of this scope (current and future).</summary>
    public async Task<SharedTransaction> BeginTransactionAsync(CancellationToken cancellationToken = default)
    {
        if (Transaction is not null)
            throw new InvalidOperationException("A shared transaction is already active.");

        if (Connection.State != ConnectionState.Open)
            await Connection.OpenAsync(cancellationToken);

        Transaction = await Connection.BeginTransactionAsync(cancellationToken);
        foreach (var context in _contexts)
            await context.Database.UseTransactionAsync(Transaction, cancellationToken);

        return new SharedTransaction(this);
    }

    internal async Task EndTransactionAsync(bool commit, CancellationToken cancellationToken)
    {
        if (Transaction is null)
            return;

        try
        {
            if (commit)
                await Transaction.CommitAsync(cancellationToken);
            else
                await Transaction.RollbackAsync(cancellationToken);
        }
        finally
        {
            await Transaction.DisposeAsync();
            Transaction = null;
            foreach (var context in _contexts)
            {
                await context.Database.UseTransactionAsync(null, cancellationToken);
                if (!commit)
                    context.ChangeTracker.Clear();
            }
        }
    }

    public ValueTask DisposeAsync() => Connection.DisposeAsync();

    public void Dispose() => Connection.Dispose();
}

/// <summary>Commit explicitly; disposing without <see cref="CommitAsync"/> rolls back.</summary>
public sealed class SharedTransaction(MenuLabConnection connection) : IAsyncDisposable
{
    private bool _completed;

    public async Task CommitAsync(CancellationToken cancellationToken = default)
    {
        _completed = true;
        await connection.EndTransactionAsync(commit: true, cancellationToken);
    }

    public async ValueTask DisposeAsync()
    {
        if (!_completed)
        {
            _completed = true;
            await connection.EndTransactionAsync(commit: false, CancellationToken.None);
        }
    }
}
