using System.IO.Compression;
using System.Text;

namespace Body.Launcher;

/// <summary>
/// The one installer is a small program with the whole body, zipped, on its end (D-56): the program
/// bytes, then the zip, then 24 bytes saying where the zip starts, how long it is, and a mark.
/// </summary>
internal static class Payload
{
    public static readonly byte[] Mark = Encoding.ASCII.GetBytes("EYNHPAY1");
    public const int TrailerLength = 24;

    public readonly record struct Place(long Offset, long Length);

    /// <summary>Where the zip is, or null when this file carries none (or a damaged one).</summary>
    public static Place? Find(Stream file)
    {
        if (file.Length < TrailerLength) return null;
        var trailer = new byte[TrailerLength];
        file.Seek(-TrailerLength, SeekOrigin.End);
        file.ReadExactly(trailer);
        if (!trailer.AsSpan(16, 8).SequenceEqual(Mark)) return null;
        var offset = BitConverter.ToInt64(trailer, 0);
        var length = BitConverter.ToInt64(trailer, 8);
        if (offset < 0 || length <= 0 || offset + length != file.Length - TrailerLength) return null;
        return new Place(offset, length);
    }

    /// <summary>Writes a program with a zip on its end (the build's last step, and the tests).</summary>
    public static void Append(Stream output, Stream program, Stream zip)
    {
        program.CopyTo(output);
        var offset = output.Position;
        zip.CopyTo(output);
        var length = output.Position - offset;
        output.Write(BitConverter.GetBytes(offset));
        output.Write(BitConverter.GetBytes(length));
        output.Write(Mark);
    }

    public static void Extract(Stream file, Place place, string toDir)
    {
        using var window = new Window(file, place.Offset, place.Length);
        using var zip = new ZipArchive(window, ZipArchiveMode.Read, leaveOpen: true);
        var root = Path.GetFullPath(toDir) + Path.DirectorySeparatorChar;
        foreach (var entry in zip.Entries)
        {
            var target = Path.GetFullPath(Path.Combine(toDir, entry.FullName));
            if (!target.StartsWith(root, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("the installer's contents are damaged");
            if (entry.FullName.EndsWith('/') || entry.FullName.EndsWith('\\')) { Directory.CreateDirectory(target); continue; }
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            entry.ExtractToFile(target, overwrite: true);
        }
    }

    public static void TryDelete(string dir)
    {
        for (var i = 0; i < 20; i++)
        {
            try
            {
                if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
                return;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Thread.Sleep(250); }
        }
    }

    /// <summary>A read-only view of part of a stream.</summary>
    private sealed class Window(Stream inner, long offset, long length) : Stream
    {
        private long _position;

        public override bool CanRead => true;
        public override bool CanSeek => true;
        public override bool CanWrite => false;
        public override long Length => length;

        public override long Position
        {
            get => _position;
            set => _position = Math.Clamp(value, 0, length);
        }

        public override int Read(byte[] buffer, int index, int count)
        {
            var left = length - _position;
            if (left <= 0) return 0;
            inner.Seek(offset + _position, SeekOrigin.Begin);
            var n = inner.Read(buffer, index, (int)Math.Min(count, left));
            _position += n;
            return n;
        }

        public override long Seek(long to, SeekOrigin origin) => Position = origin switch
        {
            SeekOrigin.Begin => to,
            SeekOrigin.Current => _position + to,
            _ => length + to,
        };

        public override void Flush() { }
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int index, int count) => throw new NotSupportedException();
    }
}
