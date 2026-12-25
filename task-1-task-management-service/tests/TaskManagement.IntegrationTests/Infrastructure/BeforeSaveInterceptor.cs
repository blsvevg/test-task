using Microsoft.EntityFrameworkCore.Diagnostics;

namespace TaskManagement.IntegrationTests.Infrastructure;

/// <summary>
/// Runs an action once, right before the first save. This makes races and failures happen every time.
/// </summary>
internal sealed class BeforeSaveInterceptor(Func<Task> action) : SaveChangesInterceptor
{
    private int _calls;

    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        if (Interlocked.Increment(ref _calls) == 1)
        {
            await action();
        }

        return result;
    }
}
