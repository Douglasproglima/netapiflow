namespace NetApiFlow;

/// <summary>Persists and queries deploy annotations. Sibling of <see cref="ITraceStore"/>, implemented by the in-memory default store and by the optional storage packages.</summary>
public interface IDeployAnnotationStore
{
    /// <summary>Saves a deploy annotation.</summary>
    ValueTask SaveAsync(DeployAnnotation annotation, CancellationToken cancellationToken);

    /// <summary>Lists annotations with a <see cref="DeployAnnotation.Timestamp"/> within <paramref name="from"/> and <paramref name="until"/>, both UTC, inclusive. The stores of NetApiFlow
    /// convert a <see cref="DateTimeKind.Local"/> value to UTC and read an <see cref="DateTimeKind.Unspecified"/> one as UTC.</summary>
    ValueTask<IReadOnlyList<DeployAnnotation>> QueryAsync(DateTime from, DateTime until, CancellationToken cancellationToken);
}
