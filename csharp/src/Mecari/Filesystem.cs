// Copyright 2026 Google LLC.
//
// Licensed under the Apache License, Version 2.0 (the "License");
// you may not use this file except in compliance with the License.
// You may obtain a copy of the License at
//
//     http://www.apache.org/licenses/LICENSE-2.0
//
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.


// C# port of mecari/filesystem.h/.cc (C++ namespace `mecari::filesystem`).

using System.Text;
using Google.Protobuf;
using Mecari.Deps.Abseil;
using Subako.Nlp.Textproto;

namespace Mecari;

/// <summary>
/// A readable file. <see cref="Error"/> is non-null when opening failed
/// (C++ <c>status()</c>); <see cref="CheckOk"/> throws it.
/// </summary>
public abstract class ReadableFile : IDisposable
{
    public abstract StatusException? Error { get; }

    public void CheckOk()
    {
        if (Error is { } e) throw e;
    }

    /// <summary>Reads a line as UTF-8 bytes. Does not include the \n at the end of the line.</summary>
    public abstract bool ReadLine(out byte[] line);

    /// <summary>Reads a line (UTF-8 decoded). Does not include the \n at the end of the line.</summary>
    public bool ReadLine(out string line)
    {
        bool ok = ReadLine(out byte[] bytes);
        line = ok ? Encoding.UTF8.GetString(bytes) : "";
        return ok;
    }

    public abstract bool ReadAll(out byte[] contents);

    public bool ReadAll(out string contents)
    {
        bool ok = ReadAll(out byte[] bytes);
        contents = ok ? Encoding.UTF8.GetString(bytes) : "";
        return ok;
    }

    public virtual void Dispose() => GC.SuppressFinalize(this);
}

/// <summary>A writable file; dispose to flush and close.</summary>
public abstract class WritableFile : IDisposable
{
    public abstract StatusException? Error { get; }

    public void CheckOk()
    {
        if (Error is { } e) throw e;
    }

    public abstract bool Write(ReadOnlySpan<byte> data);

    public bool WriteString(ReadOnlySpan<byte> text) => Write(text);

    public bool WriteString(string text) => Write(Encoding.UTF8.GetBytes(text));

    public bool WriteLine(ReadOnlySpan<byte> text) => WriteString(text) && WriteString("\n"u8);

    public bool WriteLine(string text) => WriteLine(Encoding.UTF8.GetBytes(text));

    public virtual void Dispose() => GC.SuppressFinalize(this);
}

/// <summary>File helpers (port of <c>mecari::filesystem</c>).</summary>
public static class Filesystem
{
    /// <summary>
    /// Special paths mapped to the process' standard streams (as on Linux,
    /// where the C++ binaries open the device files). On Windows these paths do
    /// not exist; they are recognized by name.
    /// </summary>
    public const string StdinPath = "/dev/stdin";

    public const string StdoutPath = "/dev/stdout";
    public const string StderrPath = "/dev/stderr";

    private static readonly AsyncLocal<Stream?> StdinOverride = new();
    private static readonly AsyncLocal<Stream?> StdoutOverride = new();
    private static readonly AsyncLocal<Stream?> StderrOverride = new();

    /// <summary>
    /// Not in C++: redirects <see cref="StdinPath"/>/<see cref="StdoutPath"/>/
    /// <see cref="StderrPath"/> to the given streams for the current async
    /// context (and the tasks it starts) until the returned scope is disposed.
    /// Used to run the command-line tools in-process (tests). A null stream
    /// keeps the current mapping.
    /// </summary>
    public static IDisposable RedirectStandardStreams(Stream? stdin, Stream? stdout, Stream? stderr = null)
    {
        var scope = new StandardStreamsScope(StdinOverride.Value, StdoutOverride.Value, StderrOverride.Value);
        if (stdin is not null) StdinOverride.Value = stdin;
        if (stdout is not null) StdoutOverride.Value = stdout;
        if (stderr is not null) StderrOverride.Value = stderr;
        return scope;
    }

    private sealed class StandardStreamsScope(Stream? stdin, Stream? stdout, Stream? stderr) : IDisposable
    {
        public void Dispose()
        {
            StdinOverride.Value = stdin;
            StdoutOverride.Value = stdout;
            StderrOverride.Value = stderr;
        }
    }

    private static Stream StandardInput() => StdinOverride.Value ?? Console.OpenStandardInput();
    private static Stream StandardOutput() => StdoutOverride.Value ?? Console.OpenStandardOutput();
    private static Stream StandardError() => StderrOverride.Value ?? Console.OpenStandardError();

    // Keeps the standard input open when the buffering wrapper is disposed.
    private sealed class NonClosingStream(Stream inner) : Stream
    {
        public override bool CanRead => inner.CanRead;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }
        public override void Flush() { }
        public override int Read(byte[] buffer, int offset, int count) => inner.Read(buffer, offset, count);
        public override int Read(Span<byte> buffer) => inner.Read(buffer);
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    private sealed class StreamReadableFile : ReadableFile
    {
        private readonly Stream? _stream;
        private readonly bool _isStdin;
        private readonly StatusException? _error;

        public StreamReadableFile(string filename)
        {
            _isStdin = filename == StdinPath;
            try
            {
                _stream = _isStdin
                    ? new BufferedStream(new NonClosingStream(StandardInput()), 1 << 16)
                    : new BufferedStream(new FileStream(filename, FileMode.Open, FileAccess.Read, FileShare.Read), 1 << 16);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException
                                          or NotSupportedException)
            {
                _error = Status.NotFound($"\"{filename}\": {e.Message}");
            }
        }

        public override StatusException? Error => _error;

        public override bool ReadLine(out byte[] line)
        {
            line = [];
            if (_stream is null) return false;
            var buffer = new List<byte>();
            int b;
            bool any = false;
            while ((b = _stream.ReadByte()) >= 0)
            {
                any = true;
                if (b == '\n')
                {
                    line = [.. buffer];
                    return true;
                }
                buffer.Add((byte)b);
            }
            line = [.. buffer];
            return any;
        }

        public override bool ReadAll(out byte[] contents)
        {
            contents = [];
            if (_stream is null) return false;
            if (_isStdin)
            {
                Console.Error.WriteLine("ReadAll is not supported for stdin.");
                return false;
            }
            using var ms = new MemoryStream();
            _stream.CopyTo(ms);
            contents = ms.ToArray();
            return true;
        }

        public override void Dispose()
        {
            if (!_isStdin) _stream?.Dispose();
            base.Dispose();
        }
    }

    private sealed class StreamWritableFile : WritableFile
    {
        private readonly Stream? _stream;
        private readonly bool _isStdout;
        private readonly StatusException? _error;
        private bool _good = true;

        public StreamWritableFile(string filename)
        {
            _isStdout = filename is StdoutPath or StderrPath;
            try
            {
                _stream = filename == StdoutPath ? StandardOutput()
                    : filename == StderrPath ? StandardError()
                    : new BufferedStream(new FileStream(filename, FileMode.Create, FileAccess.Write, FileShare.Read), 1 << 16);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException
                                          or NotSupportedException)
            {
                _error = Status.PermissionDenied($"\"{filename}\": {e.Message}");
                _good = false;
            }
        }

        public override StatusException? Error => _error;

        public override bool Write(ReadOnlySpan<byte> data)
        {
            if (_stream is null || !_good) return false;
            try
            {
                _stream.Write(data);
            }
            catch (IOException)
            {
                _good = false;
            }
            return _good;
        }

        public override void Dispose()
        {
            if (_stream is not null)
            {
                _stream.Flush();
                if (!_isStdout) _stream.Dispose();
            }
            base.Dispose();
        }
    }

    private sealed class BytesReadableFile(byte[] contents) : ReadableFile
    {
        private byte[] _contents = contents;
        private int _pos;

        public override StatusException? Error => null;

        public override bool ReadLine(out byte[] line)
        {
            line = [];
            if (_pos >= _contents.Length) return false;
            int lineEnd = Array.IndexOf(_contents, (byte)'\n', _pos);
            if (lineEnd >= 0)
            {
                line = _contents[_pos..lineEnd];
                _pos = lineEnd + 1;
            }
            else
            {
                line = _contents[_pos..];
                _pos = _contents.Length;
            }
            return true;
        }

        public override bool ReadAll(out byte[] contents)
        {
            contents = [];
            if (_pos >= _contents.Length) return false;
            contents = _contents;
            _contents = [];
            _pos = 0;
            return true;
        }
    }

    // `isBinary` is accepted for API compatibility: .NET streams never translate line endings.
    public static ReadableFile NewReadableFile(string filename, bool isBinary = false) =>
        new StreamReadableFile(filename);

    public static WritableFile NewWritableFile(string filename, bool isBinary = false) =>
        new StreamWritableFile(filename);

    /// <summary>Like <see cref="NewReadableFile"/> but throws when the file cannot be opened.</summary>
    public static ReadableFile NewReadableFileAsStatusOr(string filename, bool isBinary = false)
    {
        ReadableFile fs = NewReadableFile(filename, isBinary);
        if (fs.Error is { } e)
        {
            fs.Dispose();
            throw e;
        }
        return fs;
    }

    /// <summary>Like <see cref="NewWritableFile"/> but throws when the file cannot be opened.</summary>
    public static WritableFile NewWritableFileAsStatusOr(string filename, bool isBinary = false)
    {
        WritableFile fs = NewWritableFile(filename, isBinary);
        if (fs.Error is { } e)
        {
            fs.Dispose();
            throw e;
        }
        return fs;
    }

    public static ReadableFile ReadableFileFromString(byte[] contents) => new BytesReadableFile(contents);

    public static ReadableFile ReadableFileFromString(string contents) =>
        new BytesReadableFile(Encoding.UTF8.GetBytes(contents));

    private static readonly Lazy<string> UserHome = new(() => Environment.GetEnvironmentVariable("HOME") ?? "");

    /// <summary>If the path begins with a <c>~/</c>, expand it to the user's home directory.</summary>
    public static string ExpandUserHome(string path)
    {
        if (!path.StartsWith("~/", StringComparison.Ordinal)) return path;
        string home = UserHome.Value;
        if (home.Length == 0)
        {
            throw Status.FailedPrecondition("Cannot resolve the user's $HOME directory");
        }
        return home + path[1..];
    }

    /// <summary>
    /// Returns list of files matching the glob <paramref name="pattern"/>.
    /// TODO: Not implemented in PG3 code. FIX ME.
    /// </summary>
    public static List<string> Match(string pattern) => [pattern];

    /// <summary>Get contents from <paramref name="filename"/> (UTF-8 decoded).</summary>
    public static string GetContents(string filename, bool isBinary = false) =>
        Encoding.UTF8.GetString(GetBinaryContents(filename));

    /// <summary>Get raw contents from <paramref name="filename"/>.</summary>
    public static byte[] GetBinaryContents(string filename)
    {
        using ReadableFile fs = NewReadableFileAsStatusOr(filename, isBinary: true);
        if (!fs.ReadAll(out byte[] contents)) throw Status.Internal("ReadAll failed.");
        return contents;
    }

    /// <summary>Set contents to <paramref name="filename"/>.</summary>
    public static void SetContents(string filename, string str, bool isBinary = false) =>
        SetContents(filename, Encoding.UTF8.GetBytes(str));

    public static void SetContents(string filename, ReadOnlySpan<byte> contents)
    {
        using WritableFile fs = NewWritableFileAsStatusOr(filename, isBinary: true);
        if (!fs.Write(contents)) throw Status.Internal("Write failed.");
    }

    /// <summary>Reads a single text formatted protobuf from a file.</summary>
    public static void GetTextProto(string filename, IMessage proto)
    {
        byte[] contents = GetBinaryContents(filename);
        try
        {
            TextprotoParse.ParseProtoTextFormat(contents, proto);
        }
        catch (StatusException e)
        {
            throw new StatusException(e.Code, $"{e.Message}; in file '{filename}'", e);
        }
    }

    /// <summary>As above, except returns the proto.</summary>
    public static T GetTextProto<T>(string path) where T : IMessage, new()
    {
        var v = new T();
        GetTextProto(path, v);
        return v;
    }

    /// <summary>Reads a single wire-format protobuf from a file.</summary>
    public static void GetBinaryProto(string filename, IMessage proto)
    {
        byte[] contents = GetBinaryContents(filename);
        try
        {
            proto.MergeFrom(contents);
        }
        catch (InvalidProtocolBufferException)
        {
            throw Status.FailedPrecondition(
                $"Could not parse file contents of {filename} as wire-format protobuf of type " +
                proto.Descriptor.FullName);
        }
    }

    /// <summary>As above, except returns the proto.</summary>
    public static T GetBinaryProto<T>(string path) where T : IMessage, new()
    {
        var v = new T();
        GetBinaryProto(path, v);
        return v;
    }

    private static (string Dir, string Base) SplitPath(string path)
    {
        int pos = path.LastIndexOf('/');

        // Handle the case with no '/' in 'path'.
        if (pos < 0) return ("", path);

        // Handle the case with a single leading '/' in 'path'.
        if (pos == 0) return (path[..1], path[1..]);

        return (path[..pos], path[(pos + 1)..]);
    }

    // Return the parts of the basename of path, split on the final ".".
    // If there is no "." in the basename or "." is the final character in the
    // basename, the second value will be empty.
    private static (string Stem, string Ext) SplitBasename(string path)
    {
        path = Basename(path);
        int pos = path.LastIndexOf('.');
        if (pos < 0) return (path, "");
        return (path[..pos], path[(pos + 1)..]);
    }

    /// <summary>
    /// Returns the part of the path before the final "/", EXCEPT:
    /// * If there is a single leading "/" in the path, the result will be the
    ///   leading "/".
    /// * If there is no "/" in the path, the result is the empty prefix of the
    ///   input string.
    /// </summary>
    public static string Dirname(string path) => SplitPath(path).Dir;

    /// <summary>
    /// Returns the part of the path after the final "/".  If there is no
    /// "/" in the path, the result is the same as the input.
    /// Note that this function's behavior differs from the Unix basename
    /// command if path ends with "/". For such paths, this function returns the
    /// empty string.
    /// </summary>
    public static string Basename(string path) => SplitPath(path).Base;

    /// <summary>
    /// Returns the part of the basename of path prior to the final ".".  If
    /// there is no "." in the basename, this is equivalent to Basename(path).
    /// </summary>
    public static string Stem(string path) => SplitBasename(path).Stem;

    /// <summary>
    /// Returns the part of the basename of path after the final ".".  If
    /// there is no "." in the basename, the result is empty.
    /// </summary>
    public static string Extension(string path) => SplitBasename(path).Ext;

    /// <summary>
    /// Recursively creates the directory path.
    /// If the directory already exists, returns normally.
    /// </summary>
    public static void RecursivelyCreateDir(string path)
    {
        try
        {
            Directory.CreateDirectory(path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException
                                      or NotSupportedException)
        {
            throw Status.Internal($"std::filesystem::create_directories failed: {e.Message}");
        }
    }

    /// <summary>Whether the given path exists (file or directory).</summary>
    public static bool Exists(string path) => File.Exists(path) || Directory.Exists(path);

    /// <summary>
    /// Delete the given path.  This works for both files and directories, but
    /// directories must be empty first.
    /// </summary>
    public static void Delete(string path)
    {
        try
        {
            if (Directory.Exists(path)) Directory.Delete(path);
            else if (File.Exists(path)) File.Delete(path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw Status.Internal($"std::filesystem::remove failed: {e.Message}");
        }
    }
}
