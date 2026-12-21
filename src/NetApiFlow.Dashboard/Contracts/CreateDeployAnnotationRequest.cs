namespace NetApiFlow.Dashboard.Contracts;

/// <summary>Wire shape of the <c>POST /deploys</c> request body.</summary>
internal sealed record CreateDeployAnnotationRequest
{
    public string? Label { get; init; }
}
