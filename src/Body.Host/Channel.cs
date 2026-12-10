using System.ComponentModel;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json.Nodes;
using Body.Core;

namespace Body.Host;

/// <summary>
/// The private channel (D-28): a named pipe that only the owner, on this PC, can open. Not a local
/// web address, because a web page could reach one. One request line in, one answer line out.
/// </summary>
public sealed class PipeServer : IDisposable
{
    private readonly string _name;
    private readonly string _userSid;
    private readonly Func<IReadOnlyList<string>, ClientInfo, CancellationToken, Task<Answer>> _handle;
    private readonly IBodyLog _log;
    private readonly CancellationTokenSource _cts = new();
    private Task? _loop;

    public PipeServer(string name, string userSid, Func<IReadOnlyList<string>, ClientInfo, CancellationToken, Task<Answer>> handle, IBodyLog log)
    {
        _name = name;
        _userSid = userSid;
        _handle = handle;
        _log = log;
    }

    /// <summary>
    /// Owner and only allowed user: the owner's SID. NETWORK is denied, remote clients are rejected,
    /// and the label is medium so the owner's non-admin programs can write to an admin host's pipe.
    /// </summary>
    internal string Sddl => $"O:{_userSid}G:{_userSid}D:P(D;;GA;;;NU)(A;;GA;;;{_userSid})S:(ML;;NW;;;ME)";

    public void Start()
    {
        // Create the first instance now, so a second host (or a squatter) fails at once.
        var first = CreateInstance(firstInstance: true);
        _loop = Task.Run(() => AcceptLoop(first, _cts.Token));
    }

    private NamedPipeServerStream CreateInstance(bool firstInstance)
    {
        if (!Native.ConvertStringSecurityDescriptorToSecurityDescriptor(Sddl, 1, out var sd, out _))
            throw new Win32Exception(Marshal.GetLastWin32Error(), "cannot build the channel's security descriptor");
        try
        {
            var sa = new Native.SECURITY_ATTRIBUTES { nLength = Marshal.SizeOf<Native.SECURITY_ATTRIBUTES>(), lpSecurityDescriptor = sd };
            var open = Native.PIPE_ACCESS_DUPLEX | Native.FILE_FLAG_OVERLAPPED | (firstInstance ? Native.FILE_FLAG_FIRST_PIPE_INSTANCE : 0);
            var mode = Native.PIPE_TYPE_BYTE | Native.PIPE_READMODE_BYTE | Native.PIPE_WAIT | Native.PIPE_REJECT_REMOTE_CLIENTS;
            var handle = Native.CreateNamedPipe(@"\\.\pipe\" + _name, open, mode, Native.PIPE_UNLIMITED_INSTANCES, 65536, 65536, 0, ref sa);
            if (handle.IsInvalid)
            {
                var err = Marshal.GetLastWin32Error();
                handle.Dispose();
                throw new Win32Exception(err, firstInstance ? "the channel is already open: is another body host running?" : "cannot open another channel instance");
            }
            return new NamedPipeServerStream(PipeDirection.InOut, isAsync: true, isConnected: false, handle);
        }
        finally { Native.LocalFree(sd); }
    }

    private async Task AcceptLoop(NamedPipeServerStream next, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            var server = next;
            try
            {
                await server.WaitForConnectionAsync(ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException) { server.Dispose(); return; }
            catch (Exception ex)
            {
                _log.Error($"channel: accept failed ({ex.GetType().Name})");
                server.Dispose();
                next = CreateInstanceSafe();
                continue;
            }
            next = CreateInstanceSafe();
            _ = Task.Run(() => Serve(server, ct), ct);
        }
        next.Dispose();
    }

    private NamedPipeServerStream CreateInstanceSafe()
    {
        for (var attempt = 0; ; attempt++)
        {
            try { return CreateInstance(firstInstance: false); }
            catch (Win32Exception ex) when (attempt < 20)
            {
                _log.Error($"channel: {ex.Message}; retrying");
                Thread.Sleep(100);
            }
        }
    }

    private async Task Serve(NamedPipeServerStream pipe, CancellationToken ct)
    {
        using (pipe)
        {
            try
            {
                var line = await ReadLineAsync(pipe, ct).ConfigureAwait(false);
                Answer answer;
                if (line is null) return;
                try
                {
                    var req = JsonNode.Parse(line) as JsonObject ?? throw new FormatException();
                    var argv = (req["argv"] as JsonArray ?? throw new FormatException())
                        .Select(n => n?.GetValue<string>() ?? "").ToList();
                    var client = new ClientInfo(req["pid"]?.GetValue<int>() ?? 0, req["cwd"]?.GetValue<string>());
                    answer = await _handle(argv, client, ct).ConfigureAwait(false);
                }
                catch (Exception ex) when (ex is FormatException or System.Text.Json.JsonException or InvalidOperationException)
                {
                    answer = Answer.Bad("the request is not a body request");
                }
                var bytes = Encoding.UTF8.GetBytes(answer.ToLine() + "\n");
                await pipe.WriteAsync(bytes, ct).ConfigureAwait(false);
                await pipe.FlushAsync(ct).ConfigureAwait(false);
                try { pipe.WaitForPipeDrain(); } catch (IOException) { }
            }
            catch (IOException) { /* the command went away */ }
            catch (OperationCanceledException) { }
            catch (ObjectDisposedException) { }
        }
    }

    private static async Task<string?> ReadLineAsync(Stream s, CancellationToken ct)
    {
        var buffer = new List<byte>(512);
        var one = new byte[4096];
        while (true)
        {
            var n = await s.ReadAsync(one, ct).ConfigureAwait(false);
            if (n == 0) return buffer.Count == 0 ? null : Encoding.UTF8.GetString(buffer.ToArray());
            for (var i = 0; i < n; i++)
            {
                if (one[i] == (byte)'\n') return Encoding.UTF8.GetString(buffer.ToArray());
                buffer.Add(one[i]);
            }
            if (buffer.Count > 1_000_000) throw new IOException("request too long");
        }
    }

    public void Dispose()
    {
        _cts.Cancel();
        try { _loop?.Wait(2000); } catch (AggregateException) { }
        _cts.Dispose();
    }
}
