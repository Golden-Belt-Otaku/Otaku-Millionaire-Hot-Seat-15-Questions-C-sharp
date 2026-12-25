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

    /// <summary>A file in the Sounds folder that is not used in place of the built-in sound.</summary>
    public sealed class RejectedReplacement
    {
        internal RejectedReplacement(string fileName, string reason)
        {
            FileName = fileName;
            Reason = reason;
        }

        /// <summary>Name of the file with its extension, for example "OpeningTheme.wav".</summary>
        public string FileName { get; }

        /// <summary>Why the file is not used, in words for the host: "it is not a WAV file, ...".</summary>
        public string Reason { get; }

        /// <summary>The file name and the reason on one line.</summary>
        public override string ToString()
        {
            return FileName + " - " + Reason;
        }
    }

    /// <summary>
    /// Finds the show's sounds. Every WAV file in the project's Resources folder is embedded in the program
    /// under the name "Sounds/&lt;file name&gt;". A WAV file with the same name placed in a "Sounds" folder next
    /// to the program replaces the built-in one, so music can be swapped without rebuilding. A file there
    /// that cannot be opened, is not a WAV file or is not plain PCM (a compressed WAV file, which Windows
    /// would refuse to play) is passed over and remembered by name, see <see cref="RejectedReplacements"/>.
    /// </summary>
    public sealed class SoundBank
    {
        /// <summary>Prefix of the embedded sound resources.</summary>
        public const string ResourcePrefix = "Sounds/";

        /// <summary>Name of the optional override folder, see <see cref="DefaultOverrideFolder"/>.</summary>
        public const string OverrideFolderName = "Sounds";

        /// <summary>Set once, when the program starts: true for a copy that was installed as an MSIX
        /// package. See <see cref="DefaultOverrideFolder"/>.</summary>
        public static bool InstalledAsPackage { get; set; }

        /// <summary>The folder an installed package keeps its own files in; its Sounds folder is there.</summary>
        public static string PackageDataFolder { get; set; }

        private readonly Assembly _assembly;
        private readonly string _overrideFolder;
        private readonly Dictionary<string, string> _embedded = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, SoundClip> _clips = new Dictionary<string, SoundClip>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _missing = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, string> _rejected = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        /// <param name="assembly">Assembly holding the embedded sounds; null uses this program.</param>
        /// <param name="overrideFolder">Folder of replacement WAV files; null uses
        /// <see cref="DefaultOverrideFolder"/>.</param>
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

        /// <summary>Sound names that were asked for with <see cref="Find"/> but could not be found. This
        /// says nothing about sounds that were never asked for: see <see cref="MissingShowSounds"/>.</summary>
        public IReadOnlyCollection<string> MissingNames
        {
            get { return _missing.OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList(); }
        }

        /// <summary>
        /// The files in the Sounds folder that were passed over so far, by file name. A file gets here
        /// when its sound is asked for, or all at once with <see cref="CheckReplacements"/>.
        /// </summary>
        public IReadOnlyList<RejectedReplacement> RejectedReplacements
        {
            get
            {
                return _rejected
                    .OrderBy(r => r.Key, StringComparer.OrdinalIgnoreCase)
                    .Select(r => new RejectedReplacement(r.Key + ".wav", r.Value))
                    .ToList();
            }
        }

        /// <summary>
        /// Looks at every WAV file in the Sounds folder and returns the ones that will not be used, with
        /// the reason. Only the first few bytes of each file are read and nothing is played.
        /// </summary>
        public IReadOnlyList<RejectedReplacement> CheckReplacements()
        {
            if (!string.IsNullOrEmpty(_overrideFolder))
            {
                // A file that was remembered may have been put right or taken away since.
                foreach (string name in _rejected.Keys.ToList())
                {
                    LoadOverride(name);
                }

                try
                {
                    if (Directory.Exists(_overrideFolder))
                    {
                        foreach (string path in Directory.GetFiles(_overrideFolder, "*.wav"))
                        {
                            // "*.wav" also finds "x.wave" and the like, which are never used.
                            if (string.Equals(Path.GetExtension(path), ".wav", StringComparison.OrdinalIgnoreCase))
                            {
                                LoadOverride(Path.GetFileNameWithoutExtension(path));
                            }
                        }
                    }
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException ||
                                           ex is ArgumentException || ex is NotSupportedException ||
                                           ex is System.Security.SecurityException)
                {
                    // A folder that cannot be listed has no replacements to report.
                }
            }

            return RejectedReplacements;
        }

        /// <summary>Why the file of this sound in the Sounds folder was passed over, or null when it was
        /// not (or was not looked at yet).</summary>
        public string WhyRejected(string name)
        {
            string reason;
            return !string.IsNullOrEmpty(name) && _rejected.TryGetValue(name, out reason) ? reason : null;
        }

        /// <summary>
        /// True when the sound exists, built in or as a usable file in the Sounds folder. Nothing is
        /// loaded or played: at most the first few bytes of one file are read.
        /// </summary>
        public bool Has(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return false;
            }

            return _clips.ContainsKey(name) || _embedded.ContainsKey(name) || LoadOverride(name) != null;
        }

        /// <summary>
        /// The sounds the show calls for (<see cref="SoundNames.All"/>) that are missing altogether: not
        /// built in and not a usable file in the Sounds folder. Nothing is loaded or played.
        /// </summary>
        public IReadOnlyList<string> MissingShowSounds()
        {
            return SoundNames.All
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Where(n => !Has(n))
                .ToList();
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

            _missing.Remove(name);
            _clips[name] = clip;
            return clip;
        }

        /// <summary>
        /// The folder this copy of the program takes replacement sounds from, or null when there is
        /// none: the "Sounds" folder next to the program, or, for a copy that was installed as an MSIX
        /// package (nothing can be put next to that one), the "Sounds" folder among the program's own
        /// files.
        /// </summary>
        public static string DefaultOverrideFolder()
        {
            try
            {
                return OverrideFolderFor(
                    InstalledAsPackage,
                    AppDomain.CurrentDomain.BaseDirectory,
                    PackageDataFolder);
            }
            catch (Exception ex) when (ex is ArgumentException || ex is PlatformNotSupportedException)
            {
                return null;
            }
        }

        /// <summary>The Sounds folder of a copy of the program: in <paramref name="dataFolder"/> for an
        /// installed package, otherwise in <paramref name="programFolder"/>.</summary>
        internal static string OverrideFolderFor(bool installedAsPackage, string programFolder, string dataFolder)
        {
            string parent = installedAsPackage ? dataFolder : programFolder;
            return string.IsNullOrEmpty(parent) ? null : Path.Combine(parent, OverrideFolderName);
        }

        private SoundClip LoadOverride(string name)
        {
            if (string.IsNullOrEmpty(_overrideFolder) || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            {
                return null;
            }

            bool there = false;
            try
            {
                string path = Path.Combine(_overrideFolder, name + ".wav");
                if (!File.Exists(path))
                {
                    _rejected.Remove(name);
                    return null;
                }

                there = true;
                using (FileStream stream = File.OpenRead(path))
                {
                    // A file that is no WAV file (an MP3 with a new name, an empty or cut-off file) or a
                    // compressed WAV file would play nothing at all: the built-in sound is used instead.
                    TimeSpan duration;
                    string reason = WaveHeader.WhyNotPlayable(stream, out duration);
                    if (reason != null)
                    {
                        _rejected[name] = reason;
                        return null;
                    }

                    _rejected.Remove(name);
                    return new SoundClip(name, IntPtr.Zero, stream.Length, path, duration, null);
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException ||
                                       ex is ArgumentException || ex is NotSupportedException)
            {
                if (there)
                {
                    _rejected[name] = WaveHeader.CouldNotBeOpened;
                }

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

    /// <summary>Reads just enough of a WAV file to know how long it plays and whether Windows can play it.</summary>
    public static class WaveHeader
    {
        /// <summary>Format number of plain PCM sound, the only kind the program plays.</summary>
        public const int PcmFormat = 1;

        /// <summary>Format number of the long form of the header, which names the real format further on.</summary>
        public const int ExtensibleFormat = 0xFFFE;

        /// <summary>Reason given for a file that is there but cannot be opened.</summary>
        internal const string CouldNotBeOpened = "it could not be opened";

        // The end that every format name of the long header shares; the two bytes before it are the
        // format number (1 for PCM).
        private static readonly byte[] FormatNameEnd =
        {
            0x00, 0x00, 0x00, 0x00, 0x10, 0x00, 0x80, 0x00, 0x00, 0xAA, 0x00, 0x38, 0x9B, 0x71
        };

        /// <summary>Playing time of the WAV data in the stream, or zero when the header is not understood.</summary>
        public static TimeSpan ReadDuration(Stream stream)
        {
            int format;
            return Read(stream, out format);
        }

        /// <summary>
        /// Says why the WAV data in the stream cannot be used as a sound, in words for the host, or
        /// returns null when it can: a WAV file with plain PCM sound in it.
        /// </summary>
        public static string WhyNotPlayable(Stream stream)
        {
            TimeSpan duration;
            return WhyNotPlayable(stream, out duration);
        }

        /// <summary>As <see cref="WhyNotPlayable(Stream)"/>, and gives the playing time as well.</summary>
        public static string WhyNotPlayable(Stream stream, out TimeSpan duration)
        {
            int format;
            duration = Read(stream, out format);
            if (duration <= TimeSpan.Zero)
            {
                return "it is not a WAV file, or it is empty or cut off";
            }

            if (format != PcmFormat)
            {
                return "its sound is stored in a way this program cannot play (WAV format "
                       + format.ToString(System.Globalization.CultureInfo.InvariantCulture)
                       + "); save it again as a plain PCM WAV file";
            }

            return null;
        }

        /// <summary>
        /// Reads the header. <paramref name="format"/> is the format number of the sound: 1 for plain
        /// PCM, also when the long form of the header says so; 0 when no format was read.
        /// </summary>
        private static TimeSpan Read(Stream stream, out int format)
        {
            format = 0;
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
                        format = reader.ReadUInt16();
                        reader.ReadUInt16();
                        reader.ReadUInt32();
                        bytesPerSecond = reader.ReadUInt32();
                        if (format == ExtensibleFormat && size >= 40)
                        {
                            // Block size, bits, size of the extra part, valid bits and speaker places
                            // come first; then the name of the real format.
                            reader.ReadBytes(12);
                            byte[] formatName = reader.ReadBytes(16);
                            if (formatName.Length == 16 && EndsAsFormatName(formatName))
                            {
                                format = formatName[0] | (formatName[1] << 8);
                            }
                        }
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

        private static bool EndsAsFormatName(byte[] formatName)
        {
            for (int i = 0; i < FormatNameEnd.Length; i++)
            {
                if (formatName[i + 2] != FormatNameEnd[i])
                {
                    return false;
                }
            }

            return true;
        }
    }
}
