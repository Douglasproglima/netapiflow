namespace NetApiFlow.Storage;

internal sealed class SchemaMissingDeployAnnotationStore(IDeployAnnotationStore inner, Func<Exception, bool> isMissingTable)
    : IDeployAnnotationStore, IDisposable
{
    public IDeployAnnotationStore Inner => inner;

    public async ValueTask SaveAsync(DeployAnnotation annotation, CancellationToken cancellationToken)
    {
        try
        {
            await inner.SaveAsync(annotation, cancellationToken);
        }
        catch (Exception exception) when (isMissingTable(exception))
        {
            throw new TraceStoreSchemaMissingException(exception);
        }
    }

    public async ValueTask<IReadOnlyList<DeployAnnotation>> QueryAsync(DateTime from, DateTime until, CancellationToken cancellationToken)
    {
        try
        {
            return await inner.QueryAsync(from, until, cancellationToken);
        }
        catch (Exception exception) when (isMissingTable(exception))
        {
            throw new TraceStoreSchemaMissingException(exception);
        }
    }

    public void Dispose() => (inner as IDisposable)?.Dispose();
}
