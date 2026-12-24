using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Otaku_Millionaire_Hot_Seat.Audio
{
    /// <summary>Plays the show's music and stings. One sound plays at a time: starting a sound replaces
    /// whatever was playing, exactly as in the original program.</summary>
    public interface IAudioPlayer
    {
        /// <summary>Name of the sound that was started last, or null after <see cref="Stop"/>.</summary>
        string NowPlaying { get; }

        /// <summary>True when <see cref="NowPlaying"/> was started as a loop.</summary>
        bool IsLooping { get; }

        /// <summary>When true nothing is heard, but everything else behaves the same.</summary>
        bool Muted { get; set; }

        /// <summary>Starts a sound without waiting for it; it plays once, or over and over when
        /// <paramref name="loop"/> is true. Unknown names stop the current sound and play nothing.</summary>
        void Play(string soundName, bool loop);

        /// <summary>Stops whatever is playing.</summary>
        void Stop();

        /// <summary>Playing time of a sound, or zero when it is unknown.</summary>
        TimeSpan DurationOf(string soundName);

        /// <summary>True when the sound exists.</summary>
        bool IsAvailable(string soundName);
    }

    /// <summary>
    /// Plays WAV sounds through the Windows multimedia player (the same mechanism the original program
    /// used), straight from the program's embedded resources.
    /// </summary>
    public sealed class AudioPlayer : IAudioPlayer
    {
        private const uint SndAsync = 0x0001;
        private const uint SndNoDefault = 0x0002;
        private const uint SndMemory = 0x0004;
        private const uint SndLoop = 0x0008;
        private const uint SndFileName = 0x00020000;

        /// <summary>
        /// Told about a sound that is missing, that Windows would not play or whose replacement file was
        /// passed over: once for each sound in a run of the program. The program sets it to its problem
        /// log. The show goes on whatever happens here.
        /// </summary>
        internal static Action<Exception> ProblemFound = null;

        private readonly SoundBank _bank;
        private readonly SoundProblemLog _problems = new SoundProblemLog(() => ProblemFound);
        private bool _nativeAvailable = true;
        private bool _muted;

        public AudioPlayer(SoundBank bank = null)
        {
            _bank = bank ?? new SoundBank();
        }

        /// <summary>The sounds this player draws from.</summary>
        public SoundBank Bank
        {
            get { return _bank; }
        }

        public string NowPlaying { get; private set; }

        public bool IsLooping { get; private set; }

        public bool Muted
        {
            get
            {
                return _muted;
            }

            set
            {
                if (_muted == value)
                {
                    return;
                }

                _muted = value;
                if (_muted)
                {
                    StopNative();
                }
                else if (IsLooping && NowPlaying != null)
                {
                    // Music that is meant to be looping is heard again once the sound is back on.
                    Play(NowPlaying, true);
                }
            }
        }

        public void Play(string soundName, bool loop)
        {
            SoundClip clip = _bank.Find(soundName);
            NoteReplacementPassedOver(soundName, clip != null);
            if (clip == null)
            {
                if (!string.IsNullOrEmpty(soundName))
                {
                    _problems.Tell(
                        "missing",
                        soundName,
                        "The sound \"" + soundName + "\" is missing: it is not built in and there is no usable"
                        + " file of that name in the Sounds folder. Nothing was played.");
                }

                Stop();
                return;
            }

            NowPlaying = clip.Name;
            IsLooping = loop;
            if (_muted || !_nativeAvailable)
            {
                StopNative();
                return;
            }

            uint flags = SndAsync | SndNoDefault | (loop ? SndLoop : 0);
            try
            {
                bool started = clip.FilePath != null
                    ? PlaySoundFile(clip.FilePath, IntPtr.Zero, flags | SndFileName)
                    : PlaySoundMemory(clip.Memory, IntPtr.Zero, flags | SndMemory);
                if (!started)
                {
                    _problems.Tell(
                        "refused",
                        clip.Name,
                        "Windows could not play the sound \"" + clip.Name + "\""
                        + (clip.FilePath != null ? " from the file " + clip.FilePath : " (built in)") + ".");
                }
            }
            catch (Exception ex) when (ex is DllNotFoundException || ex is EntryPointNotFoundException)
            {
                _nativeAvailable = false;
                _problems.Tell("unavailable", string.Empty, "Sound is unavailable on this computer: " + ex.Message);
            }
        }

        /// <summary>
        /// The sounds the show calls for that are missing altogether (see
        /// <see cref="SoundBank.MissingShowSounds"/>). Nothing is loaded or played.
        /// </summary>
        public IReadOnlyList<string> MissingShowSounds()
        {
            return _bank.MissingShowSounds();
        }

        /// <summary>
        /// The files in the Sounds folder that will not be used, with the reason (see
        /// <see cref="SoundBank.CheckReplacements"/>). Nothing is loaded or played.
        /// </summary>
        public IReadOnlyList<RejectedReplacement> RejectedReplacements()
        {
            return _bank.CheckReplacements();
        }

        private void NoteReplacementPassedOver(string soundName, bool builtInPlays)
        {
            string reason = _bank.WhyRejected(soundName);
            if (reason != null)
            {
                _problems.Tell(
                    "replacement",
                    soundName,
                    "The file \"" + soundName + ".wav\" in the Sounds folder was not used: " + reason + "."
                    + (builtInPlays ? " The built-in sound was played instead." : string.Empty));
            }
        }

        public void Stop()
        {
            NowPlaying = null;
            IsLooping = false;
            StopNative();
        }

        public TimeSpan DurationOf(string soundName)
        {
            SoundClip clip = _bank.Find(soundName);
            return clip == null ? TimeSpan.Zero : clip.Duration;
        }

        public bool IsAvailable(string soundName)
        {
            return _bank.Has(soundName);
        }

        private void StopNative()
        {
            if (!_nativeAvailable)
            {
                return;
            }

            try
            {
                PlaySoundMemory(IntPtr.Zero, IntPtr.Zero, 0);
            }
            catch (Exception ex) when (ex is DllNotFoundException || ex is EntryPointNotFoundException)
            {
                _nativeAvailable = false;
            }
        }

        [DllImport("winmm.dll", EntryPoint = "PlaySoundW", ExactSpelling = true, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool PlaySoundMemory(IntPtr sound, IntPtr module, uint flags);

        [DllImport("winmm.dll", EntryPoint = "PlaySoundW", ExactSpelling = true, CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool PlaySoundFile(string sound, IntPtr module, uint flags);
    }

    /// <summary>A problem with a sound, in words for the problem log.</summary>
    public sealed class SoundProblemException : Exception
    {
        public SoundProblemException(string message)
            : base(message)
        {
        }
    }

    /// <summary>
    /// Hands problems with sounds on, each one only the first time: the same sound is asked for again
    /// with every question, and the log must not fill with one line said over and over.
    /// </summary>
    internal sealed class SoundProblemLog
    {
        private readonly HashSet<string> _told = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly Func<Action<Exception>> _listener;

        /// <param name="listener">Gives whoever is to be told at this moment, or null when nobody is.</param>
        public SoundProblemLog(Func<Action<Exception>> listener)
        {
            _listener = listener;
        }

        /// <summary>
        /// Hands the problem on unless this kind of problem was handed on for this sound before. Returns
        /// true when it was handed on now. A fault in the one who is told stays here: the show goes on.
        /// </summary>
        public bool Tell(string kind, string soundName, string message)
        {
            Debug.WriteLine(message);
            try
            {
                Action<Exception> found = _listener != null ? _listener() : null;
                if (found == null || !_told.Add(kind + "|" + soundName))
                {
                    return false;
                }

                found(new SoundProblemException(message));
                return true;
            }
            catch (Exception)
            {
                // Noting a problem must never be the thing that stops the show.
                return false;
            }
        }
    }

    /// <summary>An audio player that makes no sound; used by tests and when sound is not wanted.</summary>
    public sealed class SilentAudioPlayer : IAudioPlayer
    {
        public string NowPlaying { get; private set; }

        public bool IsLooping { get; private set; }

        public bool Muted { get; set; }

        public void Play(string soundName, bool loop)
        {
            NowPlaying = soundName;
            IsLooping = loop;
        }

        public void Stop()
        {
            NowPlaying = null;
            IsLooping = false;
        }

        public TimeSpan DurationOf(string soundName)
        {
            return TimeSpan.Zero;
        }

        public bool IsAvailable(string soundName)
        {
            return false;
        }
    }
}
