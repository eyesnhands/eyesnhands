using System.Text.Json.Nodes;
using Body.Core;

namespace Body.Integration;

/// <summary>BL-3.3 — studying with words, and the word list, through the real command.</summary>
[Collection("host")]
public class WordsThroughCommandTests(HostFixture host)
{
    private static JsonObject J(string output) => JsonNode.Parse(output.Trim())!.AsObject();

    [Fact]
    public void Study_with_words_and_learn_words()
    {
        var day = host.Rig.Clock.Now.Date;
        var t = day.AddHours(15);
        host.Rig.Recordings.Append(new LogLine(t, LogLine.Focus, new JsonObject { ["app"] = "outlook", ["title"] = "Inbox" }));
        host.Rig.Recordings.AppendTranscript(new TranscriptLine(t.AddSeconds(5), t.AddSeconds(8), "them", "zoom", "Could you check the PCN for the van?"));
        try
        {
            var begin = J(host.Run("study", "begin").Out);
            Assert.True(begin["words"]!.GetValue<int>() >= 8);
            Assert.Equal(40000, begin["wordsLimit"]!.GetValue<int>());
            var detail = J(host.Run("study", "detail", "--from", Times.Show(t.AddMinutes(-1)), "--to", Times.Show(t.AddMinutes(1))).Out);
            Assert.Equal(8, detail["wordsGiven"]!.GetValue<int>());
            Assert.Contains("Could you check the PCN", File.ReadAllText(detail["log"]!.ToString()));
        }
        finally
        {
            var end = J(host.Run("study", "end").Out);
            Assert.True(end["wordsUsed"]!.GetValue<int>() >= 8);
        }

        var list = Path.Combine(host.Rig.Work.Root, "words-it.md");
        File.WriteAllText(list, "- PCN — penalty charge notice\n- Fabrikam — parts\n");
        var words = host.Run("learn", "words", "--set", list);
        Assert.Equal(0, words.Exit);
        Assert.Equal(2, J(words.Out)["words"]!.GetValue<int>());
    }
}
