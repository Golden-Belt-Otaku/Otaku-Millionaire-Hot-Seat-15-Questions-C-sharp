using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Otaku_Millionaire_Hot_Seat.Audio;

namespace Otaku_Millionaire_Hot_Seat.Tests
{
    public static class AudioTests
    {
        /// <summary>A WAV file of the given length: 8,000 samples a second, one byte each.</summary>
        private static byte[] Wav(int samples)
        {
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream, Encoding.ASCII))
            {
                writer.Write(Encoding.ASCII.GetBytes("RIFF"));
                writer.Write(36 + samples);
                writer.Write(Encoding.ASCII.GetBytes("WAVE"));
                writer.Write(Encoding.ASCII.GetBytes("fmt "));
                writer.Write(16);
                writer.Write((short)1);
                writer.Write((short)1);
                writer.Write(8000);
                writer.Write(8000);
                writer.Write((short)1);
                writer.Write((short)8);
                writer.Write(Encoding.ASCII.GetBytes("data"));
                writer.Write(samples);
                writer.Write(new byte[samples]);
                writer.Flush();
                return stream.ToArray();
            }
        }

        /// <summary>The name of plain PCM sound in the long form of the WAV header.</summary>
        private static readonly byte[] PcmFormatName =
        {
            0x01, 0x00, 0x00, 0x00, 0x00, 0x00, 0x10, 0x00, 0x80, 0x00, 0x00, 0xAA, 0x00, 0x38, 0x9B, 0x71
        };

        /// <summary>A WAV file of half a second whose header gives this format number. With a format name
        /// the header is the long form (format 0xFFFE), which names the real format further on.</summary>
        private static byte[] WavOfFormat(int format, byte[] formatName = null)
        {
            const int Samples = 4000;
            int headerSize = formatName == null ? 16 : 40;
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream, Encoding.ASCII))
            {
                writer.Write(Encoding.ASCII.GetBytes("RIFF"));
                writer.Write(4 + 8 + headerSize + 8 + Samples);
                writer.Write(Encoding.ASCII.GetBytes("WAVE"));
                writer.Write(Encoding.ASCII.GetBytes("fmt "));
                writer.Write(headerSize);
                writer.Write((ushort)format);
                writer.Write((short)1);
                writer.Write(8000);
                writer.Write(8000);
                writer.Write((short)1);
                writer.Write((short)8);
                if (formatName != null)
                {
                    writer.Write((short)22);
                    writer.Write((short)8);
                    writer.Write(4);
                    writer.Write(formatName);
                }

                writer.Write(Encoding.ASCII.GetBytes("data"));
                writer.Write(Samples);
                writer.Write(new byte[Samples]);
                writer.Flush();
                return stream.ToArray();
            }
        }

        private static string WhyNot(byte[] file)
        {
            using (var stream = new MemoryStream(file))
            {
                return WaveHeader.WhyNotPlayable(stream);
            }
        }

        [Test]
        public static void OnlyPlainPcmSoundIsAccepted()
        {
            Check.Equal(null, WhyNot(Wav(4000)), "plain PCM");
            Check.Equal(null, WhyNot(WavOfFormat(WaveHeader.PcmFormat)), "plain PCM, format 1");
            Check.Equal(null, WhyNot(WavOfFormat(WaveHeader.ExtensibleFormat, PcmFormatName)), "PCM in the long header");

            Check.Contains("format 2)", WhyNot(WavOfFormat(2)), "ADPCM");
            Check.Contains("format 3)", WhyNot(WavOfFormat(3)), "floating point");
            Check.Contains("format 6)", WhyNot(WavOfFormat(6)), "A-law");
            Check.Contains("format 7)", WhyNot(WavOfFormat(7)), "mu-law");
            Check.Contains("format 85)", WhyNot(WavOfFormat(0x55)), "MP3 inside a WAV file");
            Check.Contains("format 0)", WhyNot(WavOfFormat(0)), "no format");

            var floating = (byte[])PcmFormatName.Clone();
            floating[0] = 3;
            Check.Contains("format 3)", WhyNot(WavOfFormat(WaveHeader.ExtensibleFormat, floating)), "floating point in the long header");
            var unknown = (byte[])PcmFormatName.Clone();
            unknown[15] = 0;
            Check.Contains("format 65534)", WhyNot(WavOfFormat(WaveHeader.ExtensibleFormat, unknown)), "a format name that is not a standard one");
            Check.Contains("format 65534)", WhyNot(WavOfFormat(WaveHeader.ExtensibleFormat)), "the long header without its format name");

            Check.Contains("not a WAV file", WhyNot(Encoding.ASCII.GetBytes("ID3 this is an MP3 file")), "no WAV file at all");
            Check.Contains("not a WAV file", WhyNot(new byte[0]), "an empty file");

            // The playing time is read the same way for every format.
            using (var stream = new MemoryStream(WavOfFormat(2)))
            {
                Check.Equal(500.0, Math.Round(WaveHeader.ReadDuration(stream).TotalMilliseconds), "playing time of a compressed file");
            }
        }

        [Test]
        public static void AReplacementThatIsNotUsedIsRememberedByName()
        {
            string folder = Path.Combine(Path.GetTempPath(), "omhs-tests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                File.WriteAllBytes(Path.Combine(folder, "Good.wav"), Wav(4000));
                File.WriteAllBytes(Path.Combine(folder, "Long.wav"), WavOfFormat(WaveHeader.ExtensibleFormat, PcmFormatName));
                File.WriteAllBytes(Path.Combine(folder, "Adpcm.wav"), WavOfFormat(2));
                File.WriteAllBytes(Path.Combine(folder, "Renamed.wav"), Encoding.ASCII.GetBytes("ID3 this is an MP3 file"));
                File.WriteAllBytes(Path.Combine(folder, "Notes.txt"), new byte[4]);

                // This test program has no built-in sounds.
                var bank = new SoundBank(typeof(AudioTests).Assembly, folder);
                Check.Equal(0, bank.RejectedReplacements.Count, "nothing is passed over before anything is asked for");

                Check.True(bank.Find("Adpcm") == null, "a compressed WAV file is passed over");
                Check.Sequence(new[] { "Adpcm.wav" }, bank.RejectedReplacements.Select(r => r.FileName), "and remembered");
                Check.Contains("format 2)", bank.WhyRejected("Adpcm"), "with the reason");
                Check.Equal(null, bank.WhyRejected("Good"), "a file that is used has no reason");

                IReadOnlyList<RejectedReplacement> rejected = bank.CheckReplacements();
                Check.Sequence(new[] { "Adpcm.wav", "Renamed.wav" }, rejected.Select(r => r.FileName), "the whole folder, by name");
                Check.Contains("not a WAV file", rejected[1].Reason, "each with its reason");
                Check.Contains("Renamed.wav", rejected[1].ToString(), "and as one line");
                Check.True(bank.Find("Long") != null, "PCM in the long header is used");

                Check.True(bank.Has("Good"), "a usable file is there");
                Check.False(bank.Has("Adpcm"), "a file that is passed over is not");
                Check.False(bank.Has("Nothing"), "nor is a name without a file");
                Check.False(bank.Has(null), "nor no name at all");
                Check.Sequence(new[] { "Adpcm" }, bank.MissingNames, "only sounds that were asked for to be played count as asked for");

                // The host saves the file again as plain PCM: it is no longer listed.
                File.WriteAllBytes(Path.Combine(folder, "Adpcm.wav"), Wav(4000));
                File.Delete(Path.Combine(folder, "Renamed.wav"));
                Check.Equal(0, bank.CheckReplacements().Count, "a file that was put right is not listed any more");
                Check.True(bank.Find("Adpcm") != null, "and is used");
                Check.Equal(0, bank.MissingNames.Count, "and no longer missing");
            }
            finally
            {
                Directory.Delete(folder, true);
            }
        }

        [Test]
        public static void TheSoundsTheShowCallsForCanBeCheckedWithoutPlaying()
        {
            string folder = Path.Combine(Path.GetTempPath(), "omhs-tests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                // This test program has no built-in sounds: every sound is missing but the two in the folder,
                // and one of those is not usable.
                File.WriteAllBytes(Path.Combine(folder, SoundNames.OpeningTheme + ".wav"), Wav(4000));
                File.WriteAllBytes(Path.Combine(folder, SoundNames.RegularWin + ".wav"), WavOfFormat(2));
                var bank = new SoundBank(typeof(AudioTests).Assembly, folder);

                List<string> all = SoundNames.All.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                IReadOnlyList<string> missing = bank.MissingShowSounds();
                Check.Equal(all.Count - 1, missing.Count, "every sound but the one that is there");
                Check.False(missing.Contains(SoundNames.OpeningTheme), "the sound in the folder is not missing");
                Check.True(missing.Contains(SoundNames.RegularWin), "the sound whose file is not usable is");
                Check.Sequence(new[] { SoundNames.RegularWin + ".wav" }, bank.RejectedReplacements.Select(r => r.FileName), "and its file is named");
                Check.Equal(0, bank.MissingNames.Count, "asking does not count as trying to play");
            }
            finally
            {
                Directory.Delete(folder, true);
            }
        }

        [Test]
        public static void AProblemWithASoundIsNotedOncePerSound()
        {
            var noted = new List<string>();
            Action<Exception> listener = problem => noted.Add(problem.Message);
            var log = new SoundProblemLog(() => listener);

            Check.True(log.Tell("missing", "Question6", "first"), "the first time it is noted");
            Check.False(log.Tell("missing", "Question6", "again"), "the second time it is not");
            Check.False(log.Tell("missing", "question6", "again"), "whatever the capitals");
            Check.True(log.Tell("missing", "Question7", "other sound"), "another sound is noted");
            Check.True(log.Tell("refused", "Question6", "other problem"), "and so is another kind of problem");
            Check.Sequence(new[] { "first", "other sound", "other problem" }, noted, "what was noted");

            // Nobody to tell yet: the problem is kept for the first time somebody is.
            listener = null;
            Check.False(log.Tell("missing", "Question8", "nobody listens"), "nobody to tell");
            listener = problem => noted.Add(problem.Message);
            Check.True(log.Tell("missing", "Question8", "now somebody does"), "told once somebody listens");

            // A fault in the one who is told must not come back to the show.
            var faulty = new SoundProblemLog(() => problem => { throw new InvalidOperationException("the log is broken"); });
            Check.False(faulty.Tell("missing", "Question6", "first"), "a fault in the log stays there");
        }

        [Test]
        public static void TheSoundCheckNamesReplacementsThatAreNotUsed()
        {
            string folder = Path.Combine(Path.GetTempPath(), "omhs-tests-" + Guid.NewGuid().ToString("N"));
            string sounds = Path.Combine(folder, "Sounds");
            Directory.CreateDirectory(sounds);
            try
            {
                File.WriteAllBytes(Path.Combine(sounds, SoundNames.OpeningTheme + ".wav"), WavOfFormat(2));
                File.WriteAllBytes(Path.Combine(sounds, SoundNames.RegularWin + ".wav"), Wav(4000));

                // This test program has no built-in sounds, so the report always has missing sounds in it.
                string report = Path.Combine(folder, "report.txt");
                int result = SoundCheck.Run(report, new SoundBank(typeof(AudioTests).Assembly, sounds));
                string text = File.ReadAllText(report);
                Check.Equal(1, result, "a file that is not used is a problem");
                Check.Contains("NOT used: 1", text, "the report counts the files that are not used");
                Check.Contains(SoundNames.OpeningTheme + ".wav - its sound is stored in a way", text, "names them and says why");
                Check.Contains("format 2)", text, "with the format");
                Check.False(text.Contains(SoundNames.RegularWin + ".wav"), "a file that is used is not named");

                File.Delete(Path.Combine(sounds, SoundNames.OpeningTheme + ".wav"));
                SoundCheck.Run(report, new SoundBank(typeof(AudioTests).Assembly, sounds));
                Check.False(File.ReadAllText(report).Contains("NOT used"), "without that file nothing is said about it");
            }
            finally
            {
                Directory.Delete(folder, true);
            }
        }

        [Test]
        public static void AReplacementSoundMustBeARealWavFile()
        {
            string folder = Path.Combine(Path.GetTempPath(), "omhs-tests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                byte[] good = Wav(4000);
                File.WriteAllBytes(Path.Combine(folder, "Good.wav"), good);
                File.WriteAllBytes(Path.Combine(folder, "Renamed.wav"), Encoding.ASCII.GetBytes("ID3\u0003\u0000 this is an MP3 file with a new name, not a WAV file"));
                File.WriteAllBytes(Path.Combine(folder, "Empty.wav"), new byte[0]);
                var cutOff = new byte[20];
                Array.Copy(good, cutOff, cutOff.Length);
                File.WriteAllBytes(Path.Combine(folder, "CutOff.wav"), cutOff);

                // This test program has no built-in sounds, so a file that is passed over leaves nothing.
                var bank = new SoundBank(typeof(AudioTests).Assembly, folder);
                SoundClip clip = bank.Find("Good");
                Check.True(clip != null && clip.FilePath != null, "a WAV file in the folder is used");
                Check.Equal(500.0, Math.Round(clip.Duration.TotalMilliseconds), "with its own playing time");
                Check.True(bank.Find("Renamed") == null, "an MP3 file with a .wav name is passed over");
                Check.True(bank.Find("Empty") == null, "an empty file is passed over");
                Check.True(bank.Find("CutOff") == null, "a cut-off file is passed over");
                Check.True(bank.Find("Nothing") == null, "a name without a file gives nothing");
            }
            finally
            {
                Directory.Delete(folder, true);
            }
        }

        [Test]
        public static void TheSoundCheckSaysWhenItCannotWriteItsReport()
        {
            string folder = Path.Combine(Path.GetTempPath(), "omhs-tests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                Check.Equal(SoundCheck.NoReportWritten, SoundCheck.Run(Path.Combine(folder, "no such folder", "report.txt")), "a folder that is not there");
                Check.Equal(SoundCheck.NoReportWritten, SoundCheck.Run(folder), "a folder instead of a file");
                Check.Equal(SoundCheck.NoReportWritten, SoundCheck.Run(string.Empty), "no name at all");
                Check.Equal(SoundCheck.NoReportWritten, SoundCheck.Run("C:\\bad<name>.txt"), "a name Windows does not allow");

                string report = Path.Combine(folder, "report.txt");
                int result = SoundCheck.Run(report);
                Check.True(result == 0 || result == 1, "a report that can be written gives 0 or 1 (" + result + ")");
                Check.True(File.Exists(report), "and the report is there");
                Check.Contains("sound check", File.ReadAllText(report), "with its heading");
            }
            finally
            {
                Directory.Delete(folder, true);
            }
        }

        [Test]
        public static void AnInstalledPackageTakesReplacementSoundsFromItsDataFolder()
        {
            Check.Equal(
                @"C:\Show\Sounds",
                SoundBank.OverrideFolderFor(false, @"C:\Show", @"C:\Data"),
                "a copy in a folder of its own looks next to the program");
            Check.Equal(
                @"C:\Data\Sounds",
                SoundBank.OverrideFolderFor(true, @"C:\Show", @"C:\Data"),
                "an installed package looks among the program's own files");
            Check.True(SoundBank.OverrideFolderFor(true, @"C:\Show", null) == null, "no data folder, no Sounds folder");
            Check.True(SoundBank.OverrideFolderFor(false, string.Empty, @"C:\Data") == null, "no program folder, no Sounds folder");
        }
    }
}
