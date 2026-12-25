using System.Diagnostics;
using OpenTelemetry.Trace;

namespace TaskManagement.ServiceDefaults;

/// <summary>
/// Drops client spans that do not belong to any trace.
/// </summary>
/// <remarks>
/// Such spans come from background polling, for example the outbox checking the database every second. They would
/// bury the traces that matter. Use it as the root sampler of a <see cref="ParentBasedSampler"/>.
/// </remarks>
internal sealed class IdleDatabaseSpanSampler : Sampler
{
    /// <inheritdoc />
    public override SamplingResult ShouldSample(in SamplingParameters samplingParameters) =>
        new(samplingParameters.Kind == ActivityKind.Client ? SamplingDecision.Drop : SamplingDecision.RecordAndSample);
}
