using System.Globalization;
using System.Text.Json.Nodes;

namespace Body.Core;

/// <summary>
/// The ears, reliably (BL-3.2): the never-hear list, falling behind, device gaps, and no microphone.
/// </summary>
public sealed partial class BodyEngine
{
    private DateTime? _behindNoticeAt;
    private bool _noMicNoticed;

    partial void LearnEarsMoreImpl(ParsedArgs a, CancellationToken ct, ref Task<Answer>? result)
    {
        result = a[0] switch
        {
            "never-hear" => LearnNeverHear(a, ct),
            _ => LearnWordsMore(a, ct),
        };
    }

    /// <summary>The word list (BL-3.3) plugs in here.</summary>
    partial void LearnWordsImpl(ParsedArgs a, CancellationToken ct, ref Task<Answer>? result);
    private Task<Answer>? LearnWordsMore(ParsedArgs a, CancellationToken ct) { Task<Answer>? r = null; LearnWordsImpl(a, ct, ref r); return r; }

    /// <summary>The never-hear list (R-36): apps whose sound is never heard. Adding is free; removing needs the owner's real yes.</summary>
    private async Task<Answer> LearnNeverHear(ParsedArgs a, CancellationToken ct)
    {
        if (a.UnknownOption("list", "add", "remove") is { } bad) return Answer.Bad($"learn never-hear does not take --{bad}");
        JsonArray List() => new(_settings.NeverHear.Select(e => (JsonNode)JsonValue.Create(e)!).ToArray());
        if (a.Has("list") || a.Options.Count == 0)
        {
            lock (_gate) return Answer.Ok().With("neverHear", List());
        }
        if (a.Opt("add") is { } add)
        {
            if (!add.StartsWith("app:", StringComparison.OrdinalIgnoreCase) || !NeverRecord.IsValidEntry(add)) return Answer.Bad("a never-hear entry is app:<program>");
            var entry = NeverRecord.Normalise(add);
            lock (_gate)
            {
                if (!_settings.NeverHear.Select(NeverRecord.Normalise).Contains(entry))
                {
                    _settings = _settings with { NeverHear = [.. _settings.NeverHear, entry] };
                    WriteSettingsLocked();
                    SaveLocked();
                }
                return Answer.Ok().With("neverHear", List());
            }
        }
        if (a.Opt("remove") is { } remove)
        {
            var entry = NeverRecord.IsValidEntry(remove) ? NeverRecord.Normalise(remove) : remove.Trim().ToLowerInvariant();
            lock (_gate)
                if (!_settings.NeverHear.Select(e => NeverRecord.IsValidEntry(e) ? NeverRecord.Normalise(e) : e).Contains(entry))
                    return Answer.Bad($"'{remove}' is not on the never-hear list");
            var said = await AskOwnerAsync(new QuestionView("eyesNhands asks", "SETTING",
                $"Take \"{entry}\" off the never-hear list? Its sound will be heard while you are watched.", "Yes", "No", false), ct).ConfigureAwait(false);
            if (said != "yes") return Answer.Refused(Reason.OwnerOnly).With("message", said == "busy" ? "another question is showing" : "the owner did not say yes on screen");
            lock (_gate)
            {
                _settings = _settings with { NeverHear = _settings.NeverHear.Where(e => (NeverRecord.IsValidEntry(e) ? NeverRecord.Normalise(e) : e) != entry).ToList() };
                WriteSettingsLocked();
                SaveLocked();
                return Answer.Ok().With("neverHear", List());
            }
        }
        return Answer.Bad("usage: body learn never-hear --list | --add app:<program> | --remove <entry>");
    }

    partial void MoreEarsEventImpl(string? kind, JsonObject e)
    {
        switch (kind)
        {
            case "missed":
                // The ears fell behind (E48): the oldest waiting speech was dropped. A missed line says how much.
                var behind = e["seconds"]?.GetValue<int>() ?? 0;
                MissedLocked(behind, Stamp(e["at"]), "the ears fell behind");
                if (behind > 0 && KeepUpRule.ShowNotice(_behindNoticeAt, _e.Clock.Now))
                {
                    _behindNoticeAt = _e.Clock.Now;
                    _e.Ui.Notice(KeepUpRule.Notice(behind));
                }
                break;
            case "gap":
                // A device changed (E50): a gap longer than a few seconds gets a missed line.
                var seconds = e["seconds"]?.GetValue<int>() ?? 0;
                if (seconds > 3) MissedLocked(seconds, Stamp(e["at"]), "a sound device changed");
                break;
        }
    }

    private DateTime Stamp(JsonNode? n) =>
        n is JsonValue v && v.TryGetValue<string>(out var s) && DateTime.TryParseExact(s, "yyyy-MM-ddTHH:mm:ss.fff", CultureInfo.InvariantCulture, DateTimeStyles.None, out var t) ? t : _e.Clock.Now;

    private void MissedLocked(int seconds, DateTime at, string why)
    {
        if (seconds < 1) return;
        _e.Log.Info($"ears: {seconds} s of speech not written ({why})");
        if (EarsRules.Mode(_state, _settings, false) != HearFor.Learning) return;
        _e.Recordings.Append(new LogLine(at, LogLine.Missed, new JsonObject { ["seconds"] = seconds, ["why"] = why }));
    }

    /// <summary>No microphone, or Windows blocks it (E49): only the PC's sound is heard; a notice shows once.</summary>
    private void NoMicLocked()
    {
        if (_micPresent) { _noMicNoticed = false; return; }
        if (_noMicNoticed) return;
        _noMicNoticed = true;
        _e.Ui.Notice("No microphone: only the PC's sound is heard.");
    }
}
