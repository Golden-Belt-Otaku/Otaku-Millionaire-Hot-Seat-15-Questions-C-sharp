using System;
using System.IO;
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
    }
}
