using System;
using System.Collections.Generic;
using System.IO;
using System.Media;
using System.Threading.Tasks;
using System.Windows.Input;

namespace LauncherC.Core
{
    /// <summary>
    /// Процедурный генератор коротких тематических звуков интерфейса (16-bit PCM WAV в памяти).
    /// Не требует внешних аудиофайлов или сторонних библиотек.
    /// </summary>
    public static class SoundEffectService
    {
        public static bool IsEnabled { get; set; } = true;

        private static readonly Dictionary<string, byte[]> _wavCache = new();
        private static readonly object _lock = new();
        private static long _lastSoundTickMs = 0;

        public static void PlayThemeClick()
        {
            if (!IsEnabled || !TryAcquireDebounce(35)) return;
            string key = ThemeManager.CurrentTheme switch
            {
                AppTheme.Retro => "click_retro",
                AppTheme.NewYear => "click_newyear",
                AppTheme.Changed => "click_changed",
                _ => "click_modern"
            };
            PlayCached(key);
        }

        /// <summary>
        /// Проигрывает короткий тактильный звук нажатия клавиши клавиатуры под текущую тему.
        /// </summary>
        public static void PlayKeyPress(Key key)
        {
            if (!IsEnabled) return;

            // Игнорируем «голые» модификаторы (Ctrl, Shift, Alt, Win)
            if (key == Key.LeftCtrl || key == Key.RightCtrl ||
                key == Key.LeftShift || key == Key.RightShift ||
                key == Key.LeftAlt || key == Key.RightAlt ||
                key == Key.LWin || key == Key.RWin || key == Key.System)
            {
                return;
            }

            if (!TryAcquireDebounce(28)) return;

            string themePrefix = ThemeManager.CurrentTheme switch
            {
                AppTheme.Retro => "key_retro",
                AppTheme.NewYear => "key_newyear",
                AppTheme.Changed => "key_changed",
                _ => "key_modern"
            };

            string suffix = key switch
            {
                Key.Enter or Key.Return => "_enter",
                Key.Back or Key.Delete => "_back",
                Key.Space => "_space",
                _ => "_" + ((int)key % 3)
            };

            PlayCached(themePrefix + suffix);
        }

        public static void PlayLaunchChime()
        {
            if (!IsEnabled) return;
            PlayCached("launch_chime");
        }

        private static bool TryAcquireDebounce(int minMs)
        {
            long now = Environment.TickCount64;
            lock (_lock)
            {
                if (now - _lastSoundTickMs < minMs) return false;
                _lastSoundTickMs = now;
                return true;
            }
        }

        private static void PlayCached(string key)
        {
            byte[] wav = GetOrBuildWav(key);
            Task.Run(() =>
            {
                try
                {
                    using var ms = new MemoryStream(wav, writable: false);
                    using var player = new SoundPlayer(ms);
                    player.Play();
                }
                catch
                {
                    // Игнорируем, если в системе нет аудиоустройства
                }
            });
        }

        private static byte[] GetOrBuildWav(string key)
        {
            lock (_lock)
            {
                if (_wavCache.TryGetValue(key, out var cached)) return cached;

                byte[] generated = key switch
                {
                    "click_retro" => BuildToneWav(durationMs: 38, fStart: 520, fEnd: 340, volume: 0.16, squareMix: 0.45),
                    "click_newyear" => BuildChimeWav(durationMs: 95, f1: 1568, f2: 2349, volume: 0.15),
                    "click_changed" => BuildToneWav(durationMs: 52, fStart: 280, fEnd: 480, volume: 0.20, squareMix: 0.0),
                    "launch_chime" => BuildChimeWav(durationMs: 210, f1: 587.33, f2: 880.0, volume: 0.18),
                    _ when key.StartsWith("key_", StringComparison.Ordinal) => BuildKeyWav(key),
                    _ => BuildToneWav(durationMs: 42, fStart: 860, fEnd: 1180, volume: 0.15, squareMix: 0.08)
                };

                _wavCache[key] = generated;
                return generated;
            }
        }

        private static byte[] BuildKeyWav(string key)
        {
            double pitchOffset = key.EndsWith("_1", StringComparison.Ordinal) ? 45
                               : key.EndsWith("_2", StringComparison.Ordinal) ? -35
                               : 0;

            bool isEnter = key.EndsWith("_enter", StringComparison.Ordinal);
            bool isBack = key.EndsWith("_back", StringComparison.Ordinal);
            bool isSpace = key.EndsWith("_space", StringComparison.Ordinal);

            if (key.StartsWith("key_retro", StringComparison.Ordinal))
            {
                if (isEnter) return BuildToneWav(42, 660, 480, 0.17, 0.55);
                if (isBack) return BuildToneWav(30, 340, 220, 0.15, 0.50);
                if (isSpace) return BuildToneWav(32, 390, 270, 0.15, 0.50);
                return BuildToneWav(24, 580 + pitchOffset, 380 + pitchOffset * 0.5, 0.14, 0.55);
            }

            if (key.StartsWith("key_newyear", StringComparison.Ordinal))
            {
                if (isEnter) return BuildChimeWav(75, 1318, 1975, 0.14);
                if (isBack) return BuildToneWav(28, 720, 520, 0.12, 0.0);
                if (isSpace) return BuildChimeWav(50, 1046, 1568, 0.11);
                return BuildChimeWav(36, 1396 + pitchOffset * 1.5, 2093 + pitchOffset * 1.5, 0.10);
            }

            if (key.StartsWith("key_changed", StringComparison.Ordinal))
            {
                if (isEnter) return BuildToneWav(48, 300, 520, 0.18, 0.0);
                if (isBack) return BuildToneWav(32, 260, 170, 0.16, 0.0);
                if (isSpace) return BuildToneWav(36, 230, 330, 0.16, 0.0);
                return BuildToneWav(28, 320 + pitchOffset * 0.6, 440 + pitchOffset * 0.6, 0.15, 0.0);
            }

            // Modern (hi-tech Aperture)
            if (isEnter) return BuildToneWav(44, 780, 1140, 0.15, 0.10);
            if (isBack) return BuildToneWav(28, 520, 360, 0.13, 0.08);
            if (isSpace) return BuildToneWav(30, 620, 480, 0.13, 0.08);
            return BuildToneWav(22, 920 + pitchOffset, 720 + pitchOffset * 0.6, 0.12, 0.10);
        }

        private static byte[] BuildToneWav(int durationMs, double fStart, double fEnd, double volume, double squareMix)
        {
            const int sampleRate = 22050;
            int samples = (int)(sampleRate * (durationMs / 1000.0));
            short[] pcm = new short[samples];
            double phase = 0;

            for (int i = 0; i < samples; i++)
            {
                double t = (double)i / samples;
                double freq = fStart + (fEnd - fStart) * t;
                phase += 2.0 * Math.PI * freq / sampleRate;

                double env = Math.Min(1.0, i / 40.0) * Math.Exp(-t * 5.2);
                double sin = Math.Sin(phase);
                double sq = sin >= 0 ? 1.0 : -1.0;
                double sample = ((1.0 - squareMix) * sin + squareMix * sq) * env * volume;
                pcm[i] = (short)Math.Clamp((int)(sample * short.MaxValue), short.MinValue, short.MaxValue);
            }

            return EncodePcmToWav(pcm, sampleRate);
        }

        private static byte[] BuildChimeWav(int durationMs, double f1, double f2, double volume)
        {
            const int sampleRate = 22050;
            int samples = (int)(sampleRate * (durationMs / 1000.0));
            short[] pcm = new short[samples];

            for (int i = 0; i < samples; i++)
            {
                double sec = (double)i / sampleRate;
                double t = (double)i / samples;
                double env = Math.Min(1.0, i / 35.0) * Math.Exp(-t * 4.5);
                double wave = 0.62 * Math.Sin(2.0 * Math.PI * f1 * sec) +
                              0.38 * Math.Sin(2.0 * Math.PI * f2 * sec);
                double sample = wave * env * volume;
                pcm[i] = (short)Math.Clamp((int)(sample * short.MaxValue), short.MinValue, short.MaxValue);
            }

            return EncodePcmToWav(pcm, sampleRate);
        }

        private static byte[] EncodePcmToWav(short[] pcm, int sampleRate)
        {
            int dataSize = pcm.Length * 2;
            using var ms = new MemoryStream(44 + dataSize);
            using var bw = new BinaryWriter(ms);

            bw.Write("RIFF".ToCharArray());
            bw.Write(36 + dataSize);
            bw.Write("WAVE".ToCharArray());
            bw.Write("fmt ".ToCharArray());
            bw.Write(16);
            bw.Write((short)1); // PCM
            bw.Write((short)1); // Mono
            bw.Write(sampleRate);
            bw.Write(sampleRate * 2);
            bw.Write((short)2);
            bw.Write((short)16);
            bw.Write("data".ToCharArray());
            bw.Write(dataSize);

            for (int i = 0; i < pcm.Length; i++)
            {
                bw.Write(pcm[i]);
            }

            return ms.ToArray();
        }
    }
}
