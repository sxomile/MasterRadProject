namespace MasterRad.Api.Testing;

/// <summary>Lets only one measurement or data generation run at a time, so that they do not disturb each other.</summary>
public class MeasurementLock
{
    private readonly SemaphoreSlim _semaphore = new(1, 1);

    public async Task<T> RunAsync<T>(Func<Task<T>> action, CancellationToken cancellationToken)
    {
        await _semaphore.WaitAsync(cancellationToken);
        try
        {
            return await action();
        }
        finally
        {
            _semaphore.Release();
        }
    }
}
