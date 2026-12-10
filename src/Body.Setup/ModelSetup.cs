using System.Diagnostics;
using System.Text.Json.Nodes;
using Body.Core;

namespace Body.Setup;

/// <summary>How setting up the ears ended (U10's outcomes).</summary>
internal enum EarsOutcome
{
    /// <summary>An update: the model already here still matches its fingerprint, so it stays (03 §11).</summary>
    Kept,
    Large,
    /// <summary>The smaller model was picked (E58).</summary>
    Small,
    /// <summary>Too slow for either model: the ears are set to off (E58).</summary>
    TooSlow,
    /// <summary>The model could not be fetched: the install finishes without the ears (E57).</summary>
    NotFetched,
    /// <summary>The owner pressed Cancel while the model was being fetched or timed.</summary>
    Cancelled,
}

/// <summary>
/// Setting up the ears (U10, D-50): fetch the speech model from its fixed address, check its
/// fingerprint, time it on the built-in sample, and keep the model this PC keeps up with. The running
/// body never goes online (INV-12); only this, once, at setup.
/// </summary>
internal sealed class ModelSetup
{
    /// <summary>Fetches one model into a file, reporting bytes done and the total.</summary>
    public delegate void Fetcher(ModelCheck.Model model, string toFile, Action<long, long> progress, CancellationToken ct);

    /// <summary>A speed test's result: seconds of speech per second of work, and the runtime it ran on.</summary>
    public sealed record Speed(double Times, string Runtime, bool OnlyProcessor);

    public sealed record Outcome(EarsOutcome Code, string? Model, bool EarsOff);

    private readonly Fetcher _fetch;
    private readonly Func<string, bool, Speed?> _time;
    private readonly ModelCheck.Model _large;
    private readonly ModelCheck.Model _small;

    /// <param name="time">Times a model file; the flag asks for the processor only.</param>
    public ModelSetup(Fetcher fetch, Func<string, bool, Speed?> time, ModelCheck.Model? large = null, ModelCheck.Model? small = null)
    {
        _fetch = fetch;
        _time = time;
        _large = large ?? ModelCheck.Large;
        _small = small ?? ModelCheck.Small;
    }

    /// <summary>The real thing: download from the fixed address (or copy from a folder, for the developer), and time with the ears worker.</summary>
    public static ModelSetup ForThisPc(string installDir, string? sourceDir) =>
        new(sourceDir is null ? Download : (m, to, progress, ct) => CopyFrom(Path.Combine(sourceDir, m.File), to, progress, ct),
            (model, onlyProcessor) => SpeedTest(Path.Combine(installDir, "eyesnhands-ears.exe"), model, Path.Combine(installDir, "sample-speech.wav"), onlyProcessor));

    public Outcome Run(string modelsDir, Action<string> say, Action<string, long, long> fetching, Action<string> testing, CancellationToken ct)
    {
        Directory.CreateDirectory(modelsDir);
        var choiceFile = Path.Combine(modelsDir, "model.json");

        // Running the installer again keeps a model whose fingerprint still matches (03 §11).
        if (KeptName(choiceFile, modelsDir) is { } kept)
        {
            say($"The ears keep the speech model already here ({kept}).");
            return new Outcome(EarsOutcome.Kept, kept, false);
        }

        var large = Fetch(_large, modelsDir, say, fetching, ct);
        if (ct.IsCancellationRequested) return Cancelled();
        var largeSpeed = large is null ? null : Time(large, say, testing);
        if (ct.IsCancellationRequested) return Cancelled();
        if (large is not null && ModelCheck.Choose(largeSpeed?.Times, null) == ModelCheck.Large.Name)
        {
            Keep(choiceFile, _large, largeSpeed);
            Remove(modelsDir, _small);
            return new Outcome(EarsOutcome.Large, _large.Name, false);
        }

        var small = Fetch(_small, modelsDir, say, fetching, ct);
        if (ct.IsCancellationRequested) return Cancelled();
        if (large is null && small is null) return new Outcome(EarsOutcome.NotFetched, null, false);
        if (small is null)
        {
            // Only the large one arrived and it is slow here: keep it, with the ears off (E58).
            Keep(choiceFile, _large, largeSpeed);
            return new Outcome(EarsOutcome.TooSlow, _large.Name, true);
        }
        var smallSpeed = Time(small, say, testing);
        if (ct.IsCancellationRequested) return Cancelled();
        Keep(choiceFile, _small, smallSpeed);
        if (large is not null) Remove(modelsDir, _large);
        return ModelCheck.Choose(largeSpeed?.Times, smallSpeed?.Times) == ModelCheck.Small.Name
            ? new Outcome(EarsOutcome.Small, _small.Name, false)
            : new Outcome(EarsOutcome.TooSlow, _small.Name, true);

        static Outcome Cancelled() => new(EarsOutcome.Cancelled, null, false);
    }

    private static string? KeptName(string choiceFile, string modelsDir)
    {
        if (!File.Exists(choiceFile)) return null;
        try
        {
            var o = JsonNode.Parse(File.ReadAllText(choiceFile))!.AsObject();
            var file = Path.Combine(modelsDir, o["file"]!.GetValue<string>());
            return ModelCheck.Matches(file, o["sha256"]!.GetValue<string>()) ? o["name"]!.GetValue<string>() : null;
        }
        catch (Exception) { return null; }
    }

    /// <summary>Fetches one model and checks its fingerprint, trying twice (E57). Null when it could not.</summary>
    private string? Fetch(ModelCheck.Model m, string models, Action<string> say, Action<string, long, long> fetching, CancellationToken ct)
    {
        var target = Path.Combine(models, m.File);
        if (ModelCheck.Matches(target, m.Sha256)) return target;
        var part = target + ".part";
        for (var attempt = 1; attempt <= 2 && !ct.IsCancellationRequested; attempt++)
        {
            try
            {
                _fetch(m, part, (done, total) => fetching(m.Name, done, total), ct);
                if (ct.IsCancellationRequested) break;
                if (!ModelCheck.Matches(part, m.Sha256))
                {
                    say($"The {m.Name} model did not match its fingerprint{(attempt == 1 ? "; trying again" : "")}.");
                    continue;
                }
                File.Move(part, target, overwrite: true);
                return target;
            }
            catch (Exception ex)
            {
                say($"Could not fetch the {m.Name} model ({ex.GetType().Name}){(attempt == 1 && !ct.IsCancellationRequested ? "; trying again" : "")}.");
            }
        }
        try { File.Delete(part); } catch (IOException) { }
        return null;
    }

    /// <summary>
    /// Times a model on the graphics chip if the engine can use one, else on the processor. If that
    /// run fails outright, it is timed once more on the processor only (E58: a PC whose graphics chip
    /// the engine cannot use).
    /// </summary>
    private Speed? Time(string model, Action<string> say, Action<string> testing)
    {
        testing(Path.GetFileName(model));
        var speed = _time(model, false) ?? _time(model, true);
        say(speed is null
            ? $"The speed test of {Path.GetFileName(model)} failed."
            : $"{Path.GetFileName(model)}: {speed.Times:0.0}× as fast as speech, on the {speed.Runtime} runtime{(speed.OnlyProcessor ? " (processor only)" : "")}.");
        return speed;
    }

    private static void Keep(string choiceFile, ModelCheck.Model m, Speed? speed) =>
        File.WriteAllText(choiceFile, new JsonObject
        {
            ["name"] = m.Name, ["file"] = m.File, ["sha256"] = m.Sha256,
            ["speed"] = speed?.Times, ["runtime"] = speed?.Runtime,
            // The ears worker then keeps to the processor too (E58).
            ["processorOnly"] = speed?.OnlyProcessor ?? false,
            ["chosen"] = DateTime.Now.ToString("yyyy-MM-ddTHH:mm", System.Globalization.CultureInfo.InvariantCulture),
        }.ToJsonString());

    private static void Remove(string models, ModelCheck.Model m)
    {
        try { File.Delete(Path.Combine(models, m.File)); } catch (IOException) { }
    }

    // ───────────────────────── the real fetch and speed test ─────────────────────────

    private static void Download(ModelCheck.Model m, string to, Action<long, long> progress, CancellationToken ct)
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(30) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("eyesNhands-setup/1.0");
        using var response = http.GetAsync(m.Url, HttpCompletionOption.ResponseHeadersRead, ct).GetAwaiter().GetResult();
        response.EnsureSuccessStatusCode();
        var total = response.Content.Headers.ContentLength ?? m.Bytes;
        using var from = response.Content.ReadAsStream(ct);
        Pump(from, to, total, progress, ct);
    }

    private static void CopyFrom(string file, string to, Action<long, long> progress, CancellationToken ct)
    {
        using var from = File.OpenRead(file);
        Pump(from, to, from.Length, progress, ct);
    }

    private static void Pump(Stream from, string to, long total, Action<long, long> progress, CancellationToken ct)
    {
        using var file = File.Create(to);
        var buffer = new byte[1 << 20];
        long done = 0;
        var nextReport = 0L;
        int n;
        while ((n = from.Read(buffer, 0, buffer.Length)) > 0)
        {
            ct.ThrowIfCancellationRequested();
            file.Write(buffer, 0, n);
            done += n;
            if (done >= nextReport || done == total)
            {
                progress(done, total);
                nextReport = done + Math.Max(1, total / 100);
            }
        }
        progress(done, total);
    }

    /// <summary>The speed test: the ears worker transcribes the built-in sample and says how fast it went.</summary>
    internal static Speed? SpeedTest(string ears, string model, string sample, bool onlyProcessor)
    {
        try
        {
            var psi = new ProcessStartInfo(ears) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
            psi.ArgumentList.Add("--speed-test");
            psi.ArgumentList.Add(model);
            psi.ArgumentList.Add(sample);
            if (onlyProcessor) psi.Environment[EarsProcessorOnly] = "1";
            using var p = Process.Start(psi)!;
            var stderr = p.StandardError.ReadToEndAsync();
            var output = p.StandardOutput.ReadToEnd();
            if (!p.WaitForExit(900_000)) { try { p.Kill(); } catch (Exception) { } return null; }
            _ = stderr.Result;
            if (p.ExitCode != 0) return null;
            var o = JsonNode.Parse(output.Trim().Split('\n')[^1])!.AsObject();
            return new Speed(o["speed"]!.GetValue<double>(), o["runtime"]?.GetValue<string>() ?? "?", onlyProcessor);
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>The ears worker keeps to the processor when this is set (the speed test's second try, and E58 PCs).</summary>
    public const string EarsProcessorOnly = "EYESNHANDS_EARS_CPU";
}
