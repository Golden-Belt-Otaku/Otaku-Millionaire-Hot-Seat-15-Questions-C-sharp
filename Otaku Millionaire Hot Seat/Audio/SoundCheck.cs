using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace Otaku_Millionaire_Hot_Seat.Audio
{
    /// <summary>
    /// A diagnostic report on the program's sounds, written when the program is started with
    /// <c>/soundcheck &lt;report file&gt;</c>. It lists every built-in sound with its length, says whether
    /// every sound the show calls for is present, and names the files in the Sounds folder that are not
    /// used, with the reason.
    /// </summary>
    public static class SoundCheck
    {
        /// <summary>What <see cref="Run"/> returns when the report could not be written (or no file was named).</summary>
        public const int NoReportWritten = 2;

        /// <summary>
        /// Writes the report. Returns 0 when every sound the show uses was found, 1 when sounds are missing
        /// or cannot be played or a file in the Sounds folder is not used, and <see cref="NoReportWritten"/>
        /// when the report file could not be written.
        /// </summary>
        public static int Run(string reportPath)
        {
            return Run(reportPath, new SoundBank());
        }

        /// <summary>As <see cref="Run(string)"/>, for the sounds of the given bank.</summary>
        internal static int Run(string reportPath, SoundBank bank)
        {
            var report = new StringBuilder();
            int problems = 0;

            report.AppendLine("Otaku Millionaire Hot Seat - sound check");
            report.AppendLine("Built-in sounds: " + bank.EmbeddedNames.Count);
            report.AppendLine();

            foreach (string name in bank.EmbeddedNames)
            {
                SoundClip clip = bank.Find(name);
                string source = clip == null ? "MISSING" : clip.FilePath != null ? "Sounds folder" : "built in";
                string duration = clip == null || clip.Duration <= TimeSpan.Zero
                    ? "unknown length"
                    : clip.Duration.TotalSeconds.ToString("0.00", CultureInfo.InvariantCulture) + " s";
                long bytes = clip == null ? 0 : clip.Length;
                bool readable = clip != null && (clip.FilePath != null || clip.Memory != IntPtr.Zero);
                if (!readable || clip.Duration <= TimeSpan.Zero)
                {
                    problems++;
                }

                report.AppendLine(string.Format(
                    CultureInfo.InvariantCulture,
                    "{0,-36} {1,12:N0} bytes  {2,-14}  {3}{4}",
                    name,
                    bytes,
                    duration,
                    source,
                    readable ? string.Empty : "  <-- cannot be played"));
            }

            report.AppendLine();
            string[] needed = SoundNames.All.ToArray();
            string[] absent = bank.MissingShowSounds().ToArray();
            report.AppendLine("Sounds the show calls for: " + needed.Length);
            if (absent.Length == 0)
            {
                report.AppendLine("All of them are present.");
            }
            else
            {
                problems += absent.Length;
                report.AppendLine("MISSING: " + string.Join(", ", absent));
            }

            string[] unused = bank.EmbeddedNames
                .Where(n => !needed.Contains(n, StringComparer.OrdinalIgnoreCase))
                .ToArray();
            if (unused.Length > 0)
            {
                report.AppendLine("Built in but never played: " + string.Join(", ", unused));
            }

            var rejected = bank.CheckReplacements();
            if (rejected.Count > 0)
            {
                problems += rejected.Count;
                report.AppendLine();
                report.AppendLine("Files in the Sounds folder that are NOT used: " + rejected.Count);
                foreach (RejectedReplacement file in rejected)
                {
                    report.AppendLine("  " + file.FileName + " - " + file.Reason + ".");
                }

                report.AppendLine("The built-in sound of the same name plays instead. Only plain (uncompressed, PCM) WAV files can be used.");
            }

            try
            {
                File.WriteAllText(reportPath, report.ToString(), new UTF8Encoding(true));
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException ||
                                       ex is ArgumentException || ex is NotSupportedException ||
                                       ex is System.Security.SecurityException)
            {
                // No folder of that name, no right to write there, or not a file name at all.
                return NoReportWritten;
            }

            return problems == 0 ? 0 : 1;
        }
    }
}
