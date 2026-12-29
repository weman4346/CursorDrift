using System.Buffers.Binary;

namespace CursorDrift.Audio;

// Pure procedural 44.1 kHz 16-bit mono PCM synthesizer for dull wall/window thumps.
// Zero external audio files and zero OS dependencies so it is fully unit-testable.
internal static class ImpactSynthesizer
{
    internal const int SampleRate = 44100;
    internal const float MinImpactSpeed = 180f;
    internal const float MaxImpactSpeed = 4200f;

    internal static float MapFrequency(float impactSpeed, bool isWindow)
    {
        float intensity = Intensity(impactSpeed);
        return isWindow ? 135f + 155f * intensity : 85f + 105f * intensity;
    }

    internal static float MapAmplitude(float impactSpeed)
    {
        float intensity = Intensity(impactSpeed);
        return 0.12f + 0.52f * MathF.Pow(intensity, 0.75f);
    }

    internal static short[] SynthesizePcm(float impactSpeed, bool isWindow)
    {
        if (!float.IsFinite(impactSpeed) || impactSpeed < MinImpactSpeed)
            return [];

        float intensity = Intensity(impactSpeed);
        float baseFreq = MapFrequency(impactSpeed, isWindow);
        float amplitude = MapAmplitude(impactSpeed);
        float duration = 0.075f + 0.035f * intensity;
        int sampleCount = Math.Max(1, (int)MathF.Round(duration * SampleRate));
        int attackSamples = Math.Max(1, (int)(0.0025f * SampleRate));
        int releaseSamples = Math.Max(1, (int)(0.0020f * SampleRate));
        int transientSamples = Math.Max(1, (int)(0.0015f * SampleRate));
        float decayTime = isWindow ? 0.022f + 0.012f * intensity : 0.028f + 0.015f * intensity;
        float harmonicGain = isWindow ? 0.22f : 0.10f;

        var samples = new short[sampleCount];
        double phase = 0.0;
        uint noiseState = 0x9E3779B9u ^ (uint)(isWindow ? 0x51A7 : 0x13C5);

        for (int i = 0; i < sampleCount; i++)
        {
            float t = (float)i / SampleRate;
            float instantFreq = baseFreq * (1f + 0.65f * MathF.Exp(-t * 48f));
            phase += 2.0 * Math.PI * instantFreq / SampleRate;

            float env = MathF.Exp(-t / decayTime);
            if (i < attackSamples)
                env *= (float)i / attackSamples;
            int fromEnd = sampleCount - 1 - i;
            if (fromEnd < releaseSamples)
            {
                float r = (float)fromEnd / releaseSamples;
                env *= 0.5f * (1f - MathF.Cos(MathF.PI * r));
            }

            float body = MathF.Sin((float)phase) + harmonicGain * MathF.Sin((float)(phase * 2.0)) * MathF.Exp(-t * 65f);
            float tap = 0f;
            if (i < transientSamples)
            {
                noiseState ^= noiseState << 13;
                noiseState ^= noiseState >> 17;
                noiseState ^= noiseState << 5;
                float n = (noiseState / (float)uint.MaxValue) * 2f - 1f;
                tap = n * (1f - (float)i / transientSamples) * (isWindow ? 0.20f : 0.14f);
            }

            float value = Math.Clamp((body + tap) * env * amplitude, -0.95f, 0.95f);
            samples[i] = (short)MathF.Round(value * short.MaxValue);
        }

        return samples;
    }

    internal static short[] SynthesizePortalPcm(float speed)
    {
        float clamped = float.IsFinite(speed) ? Math.Clamp(speed, 0f, 6200f) : 0f;
        float intensity = clamped / 6200f;
        const float duration = 0.135f;
        int sampleCount = Math.Max(1, (int)MathF.Round(duration * SampleRate));
        int attackSamples = Math.Max(1, (int)(0.006f * SampleRate));
        int releaseSamples = Math.Max(1, (int)(0.008f * SampleRate));
        float startFreq = 310f;
        float endFreq = 920f + 280f * intensity;
        float amplitude = 0.18f + 0.16f * intensity;

        var samples = new short[sampleCount];
        double phase = 0.0;
        for (int i = 0; i < sampleCount; i++)
        {
            float progress = (float)i / (sampleCount - 1);
            float t = (float)i / SampleRate;
            float freq = startFreq + (endFreq - startFreq) * (progress * (2f - progress));
            phase += 2.0 * Math.PI * freq / SampleRate;

            float env = MathF.Exp(-t / 0.072f);
            if (i < attackSamples)
                env *= (float)i / attackSamples;
            int fromEnd = sampleCount - 1 - i;
            if (fromEnd < releaseSamples)
            {
                float r = (float)fromEnd / releaseSamples;
                env *= 0.5f * (1f - MathF.Cos(MathF.PI * r));
            }

            float tone = MathF.Sin((float)phase) + 0.22f * MathF.Sin((float)(phase * 1.5));
            float value = Math.Clamp(tone * env * amplitude, -0.85f, 0.85f);
            samples[i] = (short)MathF.Round(value * short.MaxValue);
        }

        return samples;
    }

    internal static byte[] SynthesizeWav(float impactSpeed, bool isWindow)
    {
        short[] pcm = SynthesizePcm(impactSpeed, isWindow);
        int dataBytes = pcm.Length * sizeof(short);
        var wav = new byte[44 + dataBytes];
        Span<byte> header = wav.AsSpan(0, 44);
        "RIFF"u8.CopyTo(header[..4]);
        BinaryPrimitives.WriteInt32LittleEndian(header[4..8], 36 + dataBytes);
        "WAVE"u8.CopyTo(header[8..12]);
        "fmt "u8.CopyTo(header[12..16]);
        BinaryPrimitives.WriteInt32LittleEndian(header[16..20], 16);
        BinaryPrimitives.WriteInt16LittleEndian(header[20..22], 1); // PCM
        BinaryPrimitives.WriteInt16LittleEndian(header[22..24], 1); // mono
        BinaryPrimitives.WriteInt32LittleEndian(header[24..28], SampleRate);
        BinaryPrimitives.WriteInt32LittleEndian(header[28..32], SampleRate * sizeof(short));
        BinaryPrimitives.WriteInt16LittleEndian(header[32..34], sizeof(short));
        BinaryPrimitives.WriteInt16LittleEndian(header[34..36], 16);
        "data"u8.CopyTo(header[36..40]);
        BinaryPrimitives.WriteInt32LittleEndian(header[40..44], dataBytes);

        for (int i = 0; i < pcm.Length; i++)
            BinaryPrimitives.WriteInt16LittleEndian(wav.AsSpan(44 + i * 2, 2), pcm[i]);

        return wav;
    }

    private static float Intensity(float impactSpeed) =>
        Math.Clamp((impactSpeed - MinImpactSpeed) / (MaxImpactSpeed - MinImpactSpeed), 0f, 1f);
}
