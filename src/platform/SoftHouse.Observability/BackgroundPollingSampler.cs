using System.Diagnostics;
using OpenTelemetry.Trace;

namespace SoftHouse.Observability;

/// <summary>
/// Drops a client call that belongs to nothing: the async daemon and Wolverine's durability agent query PostgreSQL
/// all the time, and each query would be a trace of its own, several a second on an idle host. The same query inside a
/// request or a message handler has a parent and is kept.
/// </summary>
internal sealed class BackgroundPollingSampler : Sampler
{
    public override SamplingResult ShouldSample(in SamplingParameters samplingParameters) =>
        new(
            samplingParameters.Kind == ActivityKind.Client
                ? SamplingDecision.Drop
                : SamplingDecision.RecordAndSample
        );
}
