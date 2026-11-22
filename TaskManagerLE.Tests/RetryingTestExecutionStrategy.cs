using Microsoft.EntityFrameworkCore.Storage;

namespace TaskManagerLE.Tests;

// The app runs on SQL Server with EnableRetryOnFailure (see Program.cs). SQLite has no retry
// strategy of its own, so without this the tests would allow code the real app rejects, such as a
// BeginTransactionAsync that isn't wrapped in CreateExecutionStrategy().ExecuteAsync(...).
//
// Any strategy with MaxRetryCount > 0 counts as "retries on failure", which turns on EF's
// "no transactions you opened yourself" check. ShouldRetryOn returns false, so it never actually
// retries: a test failure shows up once, instead of being hidden by a retry.
public sealed class RetryingTestExecutionStrategy(ExecutionStrategyDependencies dependencies)
    : ExecutionStrategy(dependencies, maxRetryCount: 1, maxRetryDelay: TimeSpan.Zero)
{
    protected override bool ShouldRetryOn(Exception exception) => false;
}
