using System.Text.Json;
using System.Text.Json.Nodes;
using Body.Core;

namespace Body.Integration;

/// <summary>The freeze (D-30): the hook before every tool call, through the real body command (BL-1.2).</summary>
[Collection("host")]
public class FreezeTests(HostFixture host)
{
    private static string HookInput(string session, string tool, string? command = null) =>
        new JsonObject
        {
            ["session_id"] = session,
            ["hook_event_name"] = "PreToolUse",
            ["tool_name"] = tool,
            ["tool_input"] = command is null ? new JsonObject { ["file_path"] = @"C:\x.png" } : new JsonObject { ["command"] = command },
        }.ToJsonString();

    private static bool Denied(string output) =>
        output.Trim().Length > 0 && JsonNode.Parse(output.Trim())!["hookSpecificOutput"]?["permissionDecision"]?.GetValue<string>() == "deny";

    [Fact]
    public void While_stopped_the_session_that_had_control_is_refused_every_tool_call_and_others_carry_on()
    {
        try
        {
            // Session s1 drives the body: the hook sees its body command, then it begins a run.
            Assert.False(Denied(host.RunWith(null, HookInput("s1", "Bash", "body begin --mode action --task x"), "hook", "pretool").Out));
            var began = host.Run("begin", "--mode", "action", "--task", "x");
            Assert.True(began.Exit == 0, began.Out);
            Assert.False(Denied(host.RunWith(null, HookInput("s1", "Read"), "hook", "pretool").Out));

            host.Rig.Signals.StopNow = true;
            host.Rig.Engine.KillSwitch();

            var s1 = host.RunWith(null, HookInput("s1", "Read"), "hook", "pretool");
            Assert.Equal(0, s1.Exit);
            Assert.True(Denied(s1.Out), s1.Out);
            Assert.Contains("the owner pressed Esc three times", Reason(s1.Out));
            Assert.True(Denied(host.RunWith(null, HookInput("s1", "PowerShell", "Get-ChildItem"), "hook", "pretool").Out));
            Assert.False(Denied(host.RunWith(null, HookInput("s2", "Read"), "hook", "pretool").Out));
            Assert.Equal("stopped", JsonNode.Parse(host.Run("look").Out)!["status"]!.ToString());
        }
        finally
        {
            host.Rig.Engine.Rearm();
        }
        Assert.False(Denied(host.RunWith(null, HookInput("s1", "Read"), "hook", "pretool").Out));
    }

    private static string Reason(string output) =>
        JsonNode.Parse(output.Trim())!["hookSpecificOutput"]!["permissionDecisionReason"]!.GetValue<string>();

    // Found on the first real run: the body stopped itself, and the refusal blamed the owner's Esc presses.
    [Fact]
    public void When_the_body_stopped_itself_the_refusal_says_so_and_does_not_blame_the_owner()
    {
        try
        {
            Assert.False(Denied(host.RunWith(null, HookInput("s3", "Bash", "body begin --mode action --task y"), "hook", "pretool").Out));
            var began = host.Run("begin", "--mode", "action", "--task", "y");
            Assert.True(began.Exit == 0, began.Out);

            host.Rig.Signals.StopNow = true;
            host.Rig.Engine.KillSwitch(StopReasons.CannotHearKeyboard);

            var s3 = host.RunWith(null, HookInput("s3", "Read"), "hook", "pretool");
            Assert.True(Denied(s3.Out), s3.Out);
            Assert.Contains("could not hear the keyboard", Reason(s3.Out));
            Assert.DoesNotContain("pressed Esc", Reason(s3.Out));
        }
        finally
        {
            host.Rig.Engine.Rearm();
        }
    }

    [Fact]
    public void With_no_host_the_hook_goes_by_the_saved_state()
    {
        var root = Path.Combine(Path.GetTempPath(), "eyesnhands-freeze-" + Guid.NewGuid().ToString("N"));
        try
        {
            var sid = System.Security.Principal.WindowsIdentity.GetCurrent().User!.Value;
            var file = Places.PublicStateFile(Places.DataRoot(sid, "unused", root));
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllText(file, JsonSerializer.Serialize(new PublicState("stopped", true, StopReasons.KillSwitch, null, null, ["s1"], "1.0.0", DateTime.Now)));

            var s1 = host.RunWith(root, HookInput("s1", "Edit"), "hook", "pretool");
            Assert.Equal(0, s1.Exit);
            Assert.True(Denied(s1.Out), s1.Out);
            Assert.False(Denied(host.RunWith(root, HookInput("s2", "Edit"), "hook", "pretool").Out));

            File.WriteAllText(file, JsonSerializer.Serialize(new PublicState("ready", false, null, null, null, [], "1.0.0", DateTime.Now)));
            Assert.False(Denied(host.RunWith(root, HookInput("s1", "Edit"), "hook", "pretool").Out));
        }
        finally
        {
            try { Directory.Delete(root, true); } catch (IOException) { }
        }
    }

    [Fact]
    public void A_missing_host_and_no_saved_state_never_blocks_anything()
    {
        var root = Path.Combine(Path.GetTempPath(), "eyesnhands-freeze-" + Guid.NewGuid().ToString("N"));
        var r = host.RunWith(root, HookInput("s1", "Bash", "dir"), "hook", "pretool");
        Assert.Equal(0, r.Exit);
        Assert.False(Denied(r.Out));
        Assert.True(r.Ms < 2500, $"the hook took {r.Ms} ms");
    }

    [Theory]
    [InlineData("body look", true)]
    [InlineData("body.exe status && body look map", true)]
    [InlineData("\"C:\\Program Files\\eyesNhands\\body.exe\" look", true)]
    [InlineData("cd somebody && dir", false)]
    [InlineData("echo nobody", false)]
    public void The_hook_knows_a_body_command_when_it_sees_one(string command, bool usesBody) =>
        Assert.Equal(usesBody, Body.Cli.Hooks.CommandUsesBody(command));
}
