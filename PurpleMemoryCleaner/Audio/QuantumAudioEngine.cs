using System;
using System.IO;
using System.Media;
using System.Threading.Tasks;

namespace PurpleMemoryCleaner.Audio
{
    public static class QuantumAudioEngine
    {
        public static bool IsMuted { get; set; } = false;

        private const int SampleRate = 44100;

        private static readonly Lazy<byte[]> PurgeInitiateWav = new(BuildPurgeInitiateWav);
        private static readonly Lazy<byte[]> PurgeCompleteWav = new(BuildPurgeCompleteWav);
        private static readonly Lazy<byte[]> TargetQuenchWav = new(BuildTargetQuenchWav);
        private static readonly Lazy<byte[]> ButtonClickWav = new(BuildButtonClickWav);

        /// <summary>
        /// Generates a valid RIFF WAV byte array from float audio samples [-1.0, 1.0].
        /// </summary>
        private static byte[] CreateWav(float[] samples)
        {
            int sampleCount = samples.Length;
            int byteCount = sampleCount * 2; // 16-bit mono

            using var ms = new MemoryStream(44 + byteCount);
            using var writer = new BinaryWriter(ms);

            // RIFF header
            writer.Write(new char[] { 'R', 'I', 'F', 'F' });
            writer.Write(36 + byteCount);
            writer.Write(new char[] { 'W', 'A', 'V', 'E' });

            // fmt subchunk
            writer.Write(new char[] { 'f', 'm', 't', ' ' });
            writer.Write(16); // Subchunk1Size (16 for PCM)
            writer.Write((short)1); // AudioFormat (1 for PCM)
            writer.Write((short)1); // NumChannels (1 = Mono)
            writer.Write(SampleRate); // SampleRate
            writer.Write(SampleRate * 2); // ByteRate (SampleRate * NumChannels * BitsPerSample/8)
            writer.Write((short)2); // BlockAlign (NumChannels * BitsPerSample/8)
            writer.Write((short)16); // BitsPerSample

            // data subchunk
            writer.Write(new char[] { 'd', 'a', 't', 'a' });
            writer.Write(byteCount);

            for (int i = 0; i < sampleCount; i++)
            {
                float s = Math.Clamp(samples[i], -1.0f, 1.0f);
                short sample16 = (short)(s * 32767f);
                writer.Write(sample16);
            }

            return ms.ToArray();
        }

        private static void PlayBufferAsync(byte[] wavBytes)
        {
            if (IsMuted) return;

            Task.Run(() =>
            {
                try
                {
                    using var ms = new MemoryStream(wavBytes);
                    using var player = new SoundPlayer(ms);
                    player.PlaySync();
                }
                catch
                {
                    // Ignore sound playback issues if audio device is unavailable
                }
            });
        }

        /// <summary>
        /// Futuristic Singularity Warp Sweep: Low to High energy surge.
        /// </summary>
        public static void PlayPurgeInitiate()
        {
            if (IsMuted) return;
            PlayBufferAsync(PurgeInitiateWav.Value);
        }

        private static byte[] BuildPurgeInitiateWav()
        {
            int durationMs = 380;
            int numSamples = (int)(SampleRate * (durationMs / 1000.0));
            float[] samples = new float[numSamples];

            for (int i = 0; i < numSamples; i++)
            {
                float t = (float)i / SampleRate;
                float progress = (float)i / numSamples;

                // Frequency sweeps from 120Hz to 720Hz with slight exponential curve
                float freq = 120f + 600f * (progress * progress);
                
                // FM vibrato
                float fm = 12f * MathF.Sin(2f * MathF.PI * 18f * t);
                float instantaneousFreq = freq + fm;

                // Envelope: smooth attack and sustain
                float envelope = MathF.Sin(progress * MathF.PI);

                // Fundamental + 2nd harmonic
                float wave = 0.7f * MathF.Sin(2f * MathF.PI * instantaneousFreq * t) +
                             0.3f * MathF.Sin(4f * MathF.PI * instantaneousFreq * t);

                samples[i] = wave * envelope * 0.75f;
            }

            return CreateWav(samples);
        }

        /// <summary>
        /// Crystalline Shimmer Bell: Rich cyber arpeggio chord upon successful memory purge.
        /// </summary>
        public static void PlayPurgeComplete()
        {
            if (IsMuted) return;
            PlayBufferAsync(PurgeCompleteWav.Value);
        }

        private static byte[] BuildPurgeCompleteWav()
        {
            int durationMs = 600;
            int numSamples = (int)(SampleRate * (durationMs / 1000.0));
            float[] samples = new float[numSamples];

            // Harmonic frequencies: A5 (880), C#6 (1108.7), E6 (1318.5), G#6 (1661.2)
            float[] chord = new float[] { 880f, 1108.73f, 1318.51f, 1661.22f };

            for (int i = 0; i < numSamples; i++)
            {
                float t = (float)i / SampleRate;
                float progress = (float)i / numSamples;

                // Bell exponential decay envelope
                float decay = MathF.Exp(-4.5f * progress);

                float mixed = 0f;
                for (int c = 0; c < chord.Length; c++)
                {
                    float noteOffset = c * 0.045f; // Staggered arpeggio
                    if (t >= noteOffset)
                    {
                        float localT = t - noteOffset;
                        float noteDecay = MathF.Exp(-4.0f * (localT / (durationMs / 1000f)));
                        mixed += MathF.Sin(2f * MathF.PI * chord[c] * localT) * noteDecay * (0.25f - c * 0.03f);
                    }
                }

                samples[i] = mixed * decay * 0.85f;
            }

            return CreateWav(samples);
        }

        /// <summary>
        /// Precision Surgical Quench: Laser-sharp compression pulse.
        /// </summary>
        public static void PlayTargetQuench()
        {
            if (IsMuted) return;
            PlayBufferAsync(TargetQuenchWav.Value);
        }

        private static byte[] BuildTargetQuenchWav()
        {
            int durationMs = 95;
            int numSamples = (int)(SampleRate * (durationMs / 1000.0));
            float[] samples = new float[numSamples];

            for (int i = 0; i < numSamples; i++)
            {
                float t = (float)i / SampleRate;
                float progress = (float)i / numSamples;

                // Rapid frequency drop 1350Hz -> 260Hz
                float freq = 1350f - 1090f * progress;
                float envelope = 1.0f - progress;

                samples[i] = MathF.Sin(2f * MathF.PI * freq * t) * envelope * 0.6f;
            }

            return CreateWav(samples);
        }

        /// <summary>
        /// Subtle interface micro-click for responsive UI feel.
        /// </summary>
        public static void PlayButtonClick()
        {
            if (IsMuted) return;
            PlayBufferAsync(ButtonClickWav.Value);
        }

        private static byte[] BuildButtonClickWav()
        {
            int durationMs = 12;
            int numSamples = (int)(SampleRate * (durationMs / 1000.0));
            float[] samples = new float[numSamples];

            for (int i = 0; i < numSamples; i++)
            {
                float t = (float)i / SampleRate;
                float progress = (float)i / numSamples;
                float envelope = 1.0f - progress;
                samples[i] = MathF.Sin(2f * MathF.PI * 2400f * t) * envelope * 0.35f;
            }

            return CreateWav(samples);
        }
    }
}
