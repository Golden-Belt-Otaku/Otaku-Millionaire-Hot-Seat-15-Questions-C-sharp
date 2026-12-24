using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;

namespace Otaku_Millionaire_Hot_Seat.Audio
{
    /// <summary>One sound that is ready to be played.</summary>
    public sealed class SoundClip
    {
        internal SoundClip(string name, IntPtr memory, long length, string filePath, TimeSpan duration, object keepAlive)
        {
            Name = name;
            Memory = memory;
            Length = length;
            FilePath = filePath;
            Duration = duration;
            KeepAlive = keepAlive;
        }

        /// <summary>Sound name: the WAV file name without its extension, for example "Question6.15".</summary>
        public string Name { get; }

        /// <summary>Address of the WAV data in memory, or zero when the sound plays from a file.</summary>
        public IntPtr Memory { get; }

        /// <summary>Size of the WAV data in bytes.</summary>
        public long Length { get; }

        /// <summary>Path of the WAV file when the sound comes from the Sounds folder, otherwise null.</summary>
        public string FilePath { get; }

        /// <summary>Playing time, or zero when the WAV header could not be read.</summary>
        public TimeSpan Duration { get; }

        /// <summary>Whatever owns <see cref="Memory"/>; held so it is never garbage collected.</summary>
        internal object KeepAlive { get; }
    }

    /// <summary>
    /// Finds the show's sounds. Every WAV file in the project's Resources folder is embedded in the program
    /// under the name "Sounds/&lt;file name&gt;". A WAV file with the same name placed in a "Sounds" folder next
    /// to the program replaces the built-in one, so music can be swapped without rebuilding. A file there
    /// that cannot be opened or is not a WAV file is passed over.
    /// </summary>
    public sealed class SoundBank
    {
        /// <summary>Prefix of the embedded sound resources.</summary>
        public const string ResourcePrefix = "Sounds/";

        /// <summary>Name of the optional override folder next to the program.</summary>
        public const string OverrideFolderName = "Sounds";

        private readonly Assembly _assembly;
        private readonly string _overrideFolder;
        private readonly Dictionary<string, string> _embedded = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, SoundClip> _clips = new Dictionary<string, SoundClip>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _missing = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        /// <param name="assembly">Assembly holding the embedded sounds; null uses this program.</param>
        /// <param name="overrideFolder">Folder of replacement WAV files; null uses the "Sounds" folder next
        /// to the program.</param>
        public SoundBank(Assembly assembly = null, string overrideFolder = null)
        {
            _assembly = assembly ?? typeof(SoundBank).Assembly;
            _overrideFolder = overrideFolder ?? DefaultOverrideFolder();

            foreach (string resource in _assembly.GetManifestResourceNames())
            {
                if (resource.StartsWith(ResourcePrefix, StringComparison.Ordinal) &&
                    resource.EndsWith(".wav", StringComparison.OrdinalIgnoreCase))
                {
                    string name = resource.Substring(ResourcePrefix.Length, resource.Length - ResourcePrefix.Length - 4);
                    _embedded[name] = resource;
                }
            }
        }

        /// <summary>Names of all built-in sounds.</summary>
        public IReadOnlyCollection<string> EmbeddedNames
        {
            get { return _embedded.Keys.OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList(); }
        }

        /// <summary>Sound names that were asked for but could not be found.</summary>
        public IReadOnlyCollection<string> MissingNames
        {
            get { return _missing.OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList(); }
        }

        /// <summary>Finds a sound by name. Returns null (and remembers the name as missing) when there is none.</summary>
        public SoundClip Find(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return null;
            }

            SoundClip clip;
            if (_clips.TryGetValue(name, out clip))
            {
                return clip;
            }

            clip = LoadOverride(name) ?? LoadEmbedded(name);
            if (clip == null)
            {
                _missing.Add(name);
                return null;
            }

            _clips[name] = clip;
            return clip;
        }

        private static string DefaultOverrideFolder()
        {
            try
            {
                return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, OverrideFolderName);
            }
            catch (ArgumentException)
            {
                return null;
            }
        }

        private SoundClip LoadOverride(string name)
        {
            if (string.IsNullOrEmpty(_overrideFolder) || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            {
                return null;
            }

            try
            {
                string path = Path.Combine(_overrideFolder, name + ".wav");
                if (!File.Exists(path))
                {
                    return null;
                }

                using (FileStream stream = File.OpenRead(path))
                {
                    // A file that is no WAV file (an MP3 with a new name, an empty or cut-off file) would
                    // play nothing at all: the built-in sound is used instead.
                    TimeSpan duration = WaveHeader.ReadDuration(stream);
                    return duration > TimeSpan.Zero
                        ? new SoundClip(name, IntPtr.Zero, stream.Length, path, duration, null)
                        : null;
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException ||
                                       ex is ArgumentException || ex is NotSupportedException)
            {
                return null;
            }
        }

        private SoundClip LoadEmbedded(string name)
        {
            string resource;
            if (!_embedded.TryGetValue(name, out resource))
            {
                return null;
            }

            Stream stream = _assembly.GetManifestResourceStream(resource);
            if (stream == null)
            {
                return null;
            }

            TimeSpan duration = WaveHeader.ReadDuration(stream);
            stream.Position = 0;

            // Embedded resources are mapped into memory with the program, so the sound can be played straight
            // from where it already is. Anything else is copied once into a pinned buffer.
            var unmanaged = stream as UnmanagedMemoryStream;
            if (unmanaged != null)
            {
                return new SoundClip(name, AddressOf(unmanaged), unmanaged.Length, null, duration, unmanaged);
            }

            using (stream)
            {
                var buffer = new byte[stream.Length];
                int read = 0;
                while (read < buffer.Length)
                {
                    int count = stream.Read(buffer, read, buffer.Length - read);
                    if (count <= 0)
                    {
                        break;
                    }

                    read += count;
                }

                var pinned = new PinnedBuffer(buffer);
                return new SoundClip(name, pinned.Address, buffer.Length, null, duration, pinned);
            }
        }

        private static unsafe IntPtr AddressOf(UnmanagedMemoryStream stream)
        {
            stream.Position = 0;
            return (IntPtr)stream.PositionPointer;
        }

        /// <summary>A byte array fixed in place for as long as the object lives.</summary>
        private sealed class PinnedBuffer
        {
            private readonly System.Runtime.InteropServices.GCHandle _handle;

            public PinnedBuffer(byte[] data)
            {
                _handle = System.Runtime.InteropServices.GCHandle.Alloc(data, System.Runtime.InteropServices.GCHandleType.Pinned);
            }

            public IntPtr Address
            {
                get { return _handle.AddrOfPinnedObject(); }
            }

            ~PinnedBuffer()
            {
                if (_handle.IsAllocated)
                {
                    _handle.Free();
                }
            }
        }
    }

    /// <summary>Reads just enough of a WAV file to know how long it plays.</summary>
    public static class WaveHeader
    {
        /// <summary>Playing time of the WAV data in the stream, or zero when the header is not understood.</summary>
        public static TimeSpan ReadDuration(Stream stream)
        {
            try
            {
                var reader = new BinaryReader(stream, Encoding.ASCII, true);
                if (stream.Length < 12 ||
                    new string(reader.ReadChars(4)) != "RIFF")
                {
                    return TimeSpan.Zero;
                }

                reader.ReadUInt32();
                if (new string(reader.ReadChars(4)) != "WAVE")
                {
                    return TimeSpan.Zero;
                }

                uint bytesPerSecond = 0;
                while (stream.Position + 8 <= stream.Length)
                {
                    string id = new string(reader.ReadChars(4));
                    uint size = reader.ReadUInt32();
                    long next = stream.Position + size + (size & 1);

                    if (id == "fmt " && size >= 16)
                    {
                        reader.ReadUInt16();
                        reader.ReadUInt16();
                        reader.ReadUInt32();
                        bytesPerSecond = reader.ReadUInt32();
                    }
                    else if (id == "data")
                    {
                        if (bytesPerSecond == 0)
                        {
                            return TimeSpan.Zero;
                        }

                        long dataBytes = Math.Min(size, stream.Length - stream.Position);
                        return TimeSpan.FromSeconds(dataBytes / (double)bytesPerSecond);
                    }

                    if (next > stream.Length)
                    {
                        break;
                    }

                    stream.Position = next;
                }
            }
            catch (Exception ex) when (ex is IOException || ex is ArgumentException || ex is NotSupportedException)
            {
            }

            return TimeSpan.Zero;
        }
    }
}
