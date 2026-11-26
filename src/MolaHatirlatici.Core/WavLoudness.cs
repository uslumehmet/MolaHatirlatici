using System.Buffers.Binary;

namespace MolaHatirlatici.Core;

/// <summary>
/// WAV dosyasının sesini yükseltir. Windows'un hazır sesleri en yüksek seviyenin yalnızca
/// üçte biri civarında kaydedilmiş; bu yüzden hatırlatma sesi kısık duyuluyordu.
/// Burada örnekler, en yüksek nokta <c>targetPeak</c> seviyesine gelecek şekilde çarpılır.
/// Yalnızca 16 bit PCM desteklenir; başka biçimlerde dosya olduğu gibi döner.
/// </summary>
public static class WavLoudness
{
    /// <summary>Sesi bozmadan (patlama/cızırtı olmadan) çıkılabilecek en yüksek seviye.</summary>
    public const double MaxPeak = 0.95;

    /// <param name="wav">Dosyanın tüm baytları.</param>
    /// <param name="volume">0–1 arası: 1 = en yüksek nokta <see cref="MaxPeak"/> olur.</param>
    public static byte[] Normalize(byte[] wav, double volume)
    {
        volume = Math.Clamp(volume, 0, 1);
        if (!TryFindPcm16Data(wav, out int dataOffset, out int dataLength))
        {
            return wav;
        }

        var output = (byte[])wav.Clone();
        var samples = output.AsSpan(dataOffset, dataLength - (dataLength % 2));

        int peak = 0;
        for (int i = 0; i < samples.Length; i += 2)
        {
            int value = Math.Abs((int)BinaryPrimitives.ReadInt16LittleEndian(samples[i..]));
            peak = Math.Max(peak, value);
        }

        if (peak == 0)
        {
            return output;
        }

        double factor = MaxPeak * volume * short.MaxValue / peak;
        for (int i = 0; i < samples.Length; i += 2)
        {
            double scaled = BinaryPrimitives.ReadInt16LittleEndian(samples[i..]) * factor;
            short clamped = (short)Math.Clamp(Math.Round(scaled), short.MinValue, short.MaxValue);
            BinaryPrimitives.WriteInt16LittleEndian(samples[i..], clamped);
        }

        return output;
    }

    /// <summary>RIFF/WAVE başlığını okuyup 16 bit PCM ses verisinin yerini bulur.</summary>
    private static bool TryFindPcm16Data(byte[] wav, out int dataOffset, out int dataLength)
    {
        dataOffset = 0;
        dataLength = 0;
        if (wav.Length < 12 || !Matches(wav, 0, "RIFF") || !Matches(wav, 8, "WAVE"))
        {
            return false;
        }

        bool pcm16 = false;
        int position = 12;
        while (position + 8 <= wav.Length)
        {
            int size = BinaryPrimitives.ReadInt32LittleEndian(wav.AsSpan(position + 4));
            int body = position + 8;
            if (size < 0 || body + size > wav.Length)
            {
                size = wav.Length - body; // Bazı dosyalarda boyut alanı hatalı olur; sona kadar oku.
            }

            if (Matches(wav, position, "fmt ") && size >= 16)
            {
                short format = BinaryPrimitives.ReadInt16LittleEndian(wav.AsSpan(body));
                short bits = BinaryPrimitives.ReadInt16LittleEndian(wav.AsSpan(body + 14));
                pcm16 = format == 1 && bits == 16;
            }
            else if (Matches(wav, position, "data"))
            {
                dataOffset = body;
                dataLength = size;
                return pcm16;
            }

            position = body + size + (size % 2); // Parçalar çift bayta hizalıdır.
        }

        return false;
    }

    private static bool Matches(byte[] data, int offset, string tag) =>
        offset + 4 <= data.Length
        && data[offset] == tag[0] && data[offset + 1] == tag[1] && data[offset + 2] == tag[2] && data[offset + 3] == tag[3];
}
