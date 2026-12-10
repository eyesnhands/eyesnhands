using Body.Core;
using Whisper.net;
using Whisper.net.LibraryLoader;

namespace Body.Ears;

/// <summary>
/// Whisper, on this PC (D-46): whisper.cpp through Whisper.net, on the graphics chip through Vulkan
/// when it can, on the processor otherwise. The word list goes in as the prompt, a hint for spelling
/// only (R-38, D-52).
/// </summary>
internal sealed class WhisperEngine : ISpeechEngine
{
    private WhisperFactory _factory;
    private readonly string _language;
    private WhisperProcessor? _processor;
    private string? _processorPrompt;

    public WhisperEngine(string model, string language, string? prompt)
    {
        // The graphics chip when the engine can use it, the processor otherwise (03 §5b); a check can force the processor (C-13).
        RuntimeOptions.RuntimeLibraryOrder = Environment.GetEnvironmentVariable("EYESNHANDS_EARS_CPU") == "1"
            ? [RuntimeLibrary.Cpu]
            : [RuntimeLibrary.Vulkan, RuntimeLibrary.Cpu];
        _language = string.IsNullOrWhiteSpace(language) ? "auto" : language;
        _processorPrompt = prompt;
        // Flash attention: the same words, about a third faster (C-13). A graphics driver that cannot do it
        // fails on a second of silence here, and the engine is made again without it.
        _factory = WhisperFactory.FromPath(model, new WhisperFactoryOptions { UseFlashAttention = true });
        try
        {
            Processor(prompt).ProcessAsync(new float[Program.Rate]).ToBlockingEnumerable().ToList();
            FlashAttention = true;
        }
        catch (Exception)
        {
            _processor?.Dispose();
            _processor = null;
            _factory.Dispose();
            _factory = WhisperFactory.FromPath(model);
        }
        Runtime = RuntimeOptions.LoadedLibrary?.ToString() ?? "unknown";
    }

    public string Runtime { get; }
    public bool FlashAttention { get; }

    private WhisperProcessor Processor(string? prompt)
    {
        if (_processor is not null && _processorPrompt == prompt) return _processor;
        _processor?.Dispose();
        // Each stretch is heard on its own: no carrying the last stretch's words into the next, which may be
        // the other person's (and costs time).
        var b = _factory.CreateBuilder()
            .WithLanguage(_language)
            .WithNoSpeechThreshold(0.6f)
            .WithProbabilities()
            .WithNoContext()
            .WithThreads(Math.Clamp(Environment.ProcessorCount / 2, 2, 8));
        if (!string.IsNullOrWhiteSpace(prompt)) b = b.WithPrompt(prompt);
        _processor = b.Build();
        _processorPrompt = prompt;
        return _processor;
    }

    public (string Words, bool Unclear)? Transcribe(float[] samples, string? prompt = null)
    {
        var processor = Processor(prompt ?? _processorPrompt);
        var parts = new List<string>();
        double probability = 0;
        var count = 0;
        var segments = processor.ProcessAsync(samples).ToBlockingEnumerable();
        foreach (var seg in segments)
        {
            var text = seg.Text?.Trim() ?? "";
            if (text.Length == 0 || EarsRules.IsNotSpeech(text)) continue;
            parts.Add(text);
            probability += seg.Probability;
            count++;
        }
        if (count == 0) return null;
        var words = string.Join(" ", parts).Trim();
        // Speech the model is unsure of is marked unclear (E53); Claude does not learn from it alone.
        return (words, probability / count < 0.55);
    }

    public void Dispose()
    {
        _processor?.Dispose();
        _factory.Dispose();
    }
}

/// <summary>The engine stand-in (03 §12): fixed words for every stretch, so the rules are tested without a model.</summary>
internal sealed class FakeEngine(int delayMs = 0) : ISpeechEngine
{
    private int _n;
    public string Runtime => delayMs > 0 ? "slow-fake" : "fake";

    public (string Words, bool Unclear)? Transcribe(float[] samples, string? prompt = null)
    {
        if (delayMs > 0) Thread.Sleep(delayMs); // a PC that cannot keep up (E48)
        var seconds = samples.Length / (double)Program.Rate;
        return ($"fake words {++_n} ({seconds:0.0} s)", false);
    }

    public void Dispose() { }
}
