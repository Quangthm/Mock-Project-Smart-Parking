using SmartParking.IoTService.Application.Assistant.Management;

namespace SmartParking.IoTService.Application.Assistant.Knowledge;

// Counts provider calls the generator really dispatches and remembers how the last one failed.
// SPARK-273 TM: extracted from FaqRequestTrace (was the private nested class Counting; TM-b rename); created only by FaqRequestTrace.Count.
internal sealed class CountingAnswerProvider(IManagedAnswerProvider inner, FaqRequestTrace trace) : IManagedAnswerProvider
{
    public async Task<GroundedReply> GenerateAsync(string provider, string model, string secret, string message, CancellationToken ct)
    {
        trace.CountProviderCall();
        // The generator stops waiting at the attempt deadline (WaitAsync) before this call unwinds, so an
        // unfinished call already counts as a timeout. A completed call replaces the mark.
        var call = trace.Dispatch();
        try
        {
            var reply = await inner.GenerateAsync(provider, model, secret, message, ct);
            trace.Mark(call, null, "ok");
            return reply;
        }
        catch (DemoGroundedUnavailableException error) { trace.Mark(call, FaqRequestTrace.Failure(error), FaqRequestTrace.Status(error)); throw; }
        catch (OperationCanceledException) { trace.Mark(call, FaqRequestTrace.Timeout, FaqRequestTrace.Timeout); throw; }
        catch { trace.Mark(call, FaqRequestTrace.ProviderError, "error"); throw; }
    }

    public Task<GroundedReply> KnowledgeAsync(string message, CancellationToken ct) => inner.KnowledgeAsync(message, ct);
}
