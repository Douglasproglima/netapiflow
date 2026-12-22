using Microsoft.Extensions.Options;
using NetApiFlow.Sanitization;

namespace NetApiFlow.Configuration;

internal sealed class NetApiFlowOptionsValidator : IValidateOptions<NetApiFlowOptions>
{
    public ValidateOptionsResult Validate(string? name, NetApiFlowOptions options)
    {
        if (options.Retention.MaxTraces <= 0)
        {
            return ValidateOptionsResult.Fail(
                $"NetApiFlow: Retention.MaxTraces must be greater than zero (was {options.Retention.MaxTraces}).");
        }

        if (options.Retention.MaxAge <= TimeSpan.Zero)
        {
            return ValidateOptionsResult.Fail(
                $"NetApiFlow: Retention.MaxAge must be greater than zero (was {options.Retention.MaxAge}).");
        }

        if (options.Limits.MaxSpansPerTrace <= 0)
        {
            return ValidateOptionsResult.Fail(
                $"NetApiFlow: Limits.MaxSpansPerTrace must be greater than zero (was {options.Limits.MaxSpansPerTrace}).");
        }

        if (options.SlowThreshold <= TimeSpan.Zero)
        {
            return ValidateOptionsResult.Fail(
                $"NetApiFlow: SlowThreshold must be greater than zero (was {options.SlowThreshold}).");
        }

        if (options.TailSampling.SuccessSampleRate is < 0.0 or > 1.0)
        {
            return ValidateOptionsResult.Fail(
                $"NetApiFlow: TailSampling.SuccessSampleRate must be between 0.0 and 1.0 (was {options.TailSampling.SuccessSampleRate}).");
        }

        if (options.Limits.MaxLogEntriesPerSpan <= 0)
        {
            return ValidateOptionsResult.Fail(
                $"NetApiFlow: Limits.MaxLogEntriesPerSpan must be greater than zero (was {options.Limits.MaxLogEntriesPerSpan}).");
        }

        if (options.Limits.MaxTagsPerSpan <= 0)
        {
            return ValidateOptionsResult.Fail(
                $"NetApiFlow: Limits.MaxTagsPerSpan must be greater than zero (was {options.Limits.MaxTagsPerSpan}).");
        }

        if (options.Limits.MaxTagValueLength <= 0)
        {
            return ValidateOptionsResult.Fail(
                $"NetApiFlow: Limits.MaxTagValueLength must be greater than zero (was {options.Limits.MaxTagValueLength}).");
        }

        if (options.Limits.MaxActiveTraces <= 0)
        {
            return ValidateOptionsResult.Fail(
                $"NetApiFlow: Limits.MaxActiveTraces must be greater than zero (was {options.Limits.MaxActiveTraces}).");
        }

        if (options.Limits.MaxRecentlyCompletedTraces <= 0)
        {
            return ValidateOptionsResult.Fail(
                $"NetApiFlow: Limits.MaxRecentlyCompletedTraces must be greater than zero (was {options.Limits.MaxRecentlyCompletedTraces}).");
        }

        if (options.Limits.PersistenceQueueCapacity <= 0)
        {
            return ValidateOptionsResult.Fail(
                $"NetApiFlow: Limits.PersistenceQueueCapacity must be greater than zero (was {options.Limits.PersistenceQueueCapacity}).");
        }

        if (options.Limits.EventQueueCapacity <= 0)
        {
            return ValidateOptionsResult.Fail(
                $"NetApiFlow: Limits.EventQueueCapacity must be greater than zero (was {options.Limits.EventQueueCapacity}).");
        }

        if (options.Limits.MaxSseClients <= 0)
        {
            return ValidateOptionsResult.Fail(
                $"NetApiFlow: Limits.MaxSseClients must be greater than zero (was {options.Limits.MaxSseClients}).");
        }

        if (options.Limits.SseReplayBufferCapacity <= 0)
        {
            return ValidateOptionsResult.Fail(
                $"NetApiFlow: Limits.SseReplayBufferCapacity must be greater than zero (was {options.Limits.SseReplayBufferCapacity}).");
        }

        if (options.Limits.SseClientQueueCapacity <= 0)
        {
            return ValidateOptionsResult.Fail(
                $"NetApiFlow: Limits.SseClientQueueCapacity must be greater than zero (was {options.Limits.SseClientQueueCapacity}).");
        }

        if (options.Limits.MaxErrorMessageLength is <= 0 or > ErrorMessageSanitizer.LongestConfigurableLength)
        {
            return ValidateOptionsResult.Fail(
                $"NetApiFlow: Limits.MaxErrorMessageLength must be between 1 and {ErrorMessageSanitizer.LongestConfigurableLength} (was {options.Limits.MaxErrorMessageLength}).");
        }

        if (string.IsNullOrEmpty(options.OpenApiDocumentPath) || !options.OpenApiDocumentPath.StartsWith('/'))
        {
            return ValidateOptionsResult.Fail(
                $"NetApiFlow: OpenApiDocumentPath must be root-relative and start with '/' (was '{options.OpenApiDocumentPath}').");
        }

        return FailOnBlankPattern("IncludePaths", options.IncludedPaths)
            ?? FailOnBlankPattern("ExcludePaths", options.ExcludedPaths)
            ?? ValidateOptionsResult.Success;
    }

    private static ValidateOptionsResult? FailOnBlankPattern(string optionName, IReadOnlyList<string> patterns)
    {
        for (var position = 0; position < patterns.Count; position++)
        {
            if (string.IsNullOrWhiteSpace(patterns[position]))
            {
                return ValidateOptionsResult.Fail(
                    $"NetApiFlow: {optionName} has a null, empty or blank pattern at position {position}. " +
                    "Remove it, or write a route pattern such as '/api/**'.");
            }
        }

        return null;
    }
}
