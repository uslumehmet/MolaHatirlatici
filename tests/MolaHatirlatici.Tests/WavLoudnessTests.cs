using System.Buffers.Binary;
using MolaHatirlatici.Core;

namespace MolaHatirlatici.Tests;

public class WavLoudnessTests
{
    /// <summary>Verilen örneklerden basit bir 16 bit mono WAV dosyası üretir.</summary>
    private static byte[] MakeWav(short[] samples, short bitsPerSample = 16, short format = 1)
    {
        int dataBytes = samples.Length * 2;
        var wav = new byte[44 + dataBytes];
        "RIFF"u8.CopyTo(wav);
        BinaryPrimitives.WriteInt32LittleEndian(wav.AsSpan(4), 36 + dataBytes);
        "WAVE"u8.CopyTo(wav.AsSpan(8));
        "fmt "u8.CopyTo(wav.AsSpan(12));
        BinaryPrimitives.WriteInt32LittleEndian(wav.AsSpan(16), 16);
        BinaryPrimitives.WriteInt16LittleEndian(wav.AsSpan(20), format);
        BinaryPrimitives.WriteInt16LittleEndian(wav.AsSpan(22), 1);
        BinaryPrimitives.WriteInt32LittleEndian(wav.AsSpan(24), 44100);
        BinaryPrimitives.WriteInt32LittleEndian(wav.AsSpan(28), 88200);
        BinaryPrimitives.WriteInt16LittleEndian(wav.AsSpan(32), 2);
        BinaryPrimitives.WriteInt16LittleEndian(wav.AsSpan(34), bitsPerSample);
        "data"u8.CopyTo(wav.AsSpan(36));
        BinaryPrimitives.WriteInt32LittleEndian(wav.AsSpan(40), dataBytes);
        for (int i = 0; i < samples.Length; i++)
        {
            BinaryPrimitives.WriteInt16LittleEndian(wav.AsSpan(44 + i * 2), samples[i]);
        }

        return wav;
    }

    private static short Sample(byte[] wav, int index) => BinaryPrimitives.ReadInt16LittleEndian(wav.AsSpan(44 + index * 2));

    [Fact]
    public void QuietSound_IsRaisedToTargetPeak()
    {
        var wav = MakeWav([0, 10000, -5000, 2000]);

        var louder = WavLoudness.Normalize(wav, volume: 1);

        Assert.Equal((short)Math.Round(WavLoudness.MaxPeak * short.MaxValue), Sample(louder, 1));
        Assert.Equal((short)Math.Round(-5000 * WavLoudness.MaxPeak * short.MaxValue / 10000), Sample(louder, 2));
        Assert.Equal(0, Sample(louder, 0));
    }

    [Fact]
    public void Volume_ScalesThePeak()
    {
        var wav = MakeWav([10000]);

        var half = WavLoudness.Normalize(wav, volume: 0.5);

        Assert.Equal((short)Math.Round(0.5 * WavLoudness.MaxPeak * short.MaxValue), Sample(half, 0));
    }

    [Fact]
    public void OriginalBytes_AreNotModified()
    {
        var wav = MakeWav([1000]);

        WavLoudness.Normalize(wav, 1);

        Assert.Equal(1000, Sample(wav, 0));
    }

    [Fact]
    public void UnsupportedFormat_IsReturnedUnchanged()
    {
        var eightBit = MakeWav([1000], bitsPerSample: 8);
        var notWav = "ID3 bu bir mp3"u8.ToArray();

        Assert.Same(eightBit, WavLoudness.Normalize(eightBit, 1));
        Assert.Same(notWav, WavLoudness.Normalize(notWav, 1));
    }

    [Fact]
    public void Silence_StaysSilent()
    {
        var wav = MakeWav([0, 0, 0]);

        var result = WavLoudness.Normalize(wav, 1);

        Assert.Equal(0, Sample(result, 1));
    }
}
