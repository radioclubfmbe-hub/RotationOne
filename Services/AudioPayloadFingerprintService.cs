using System;
using System.Buffers.Binary;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace VersuzMusicPlanner.Services;

/// <summary>
/// Stable audio identity used by the hook cache. For MP3, ID3v2/ID3v1 tag bytes are
/// deliberately excluded, so changing Rotation One metadata/ID3 does not force an
/// expensive hook re-render when the actual audio payload is unchanged.
/// </summary>
public static class AudioPayloadFingerprintService
{
    const int SampleBytes = 64 * 1024;

    public static string GetStableIdentity(string path)
    {
        var full = Path.GetFullPath(path);
        if (!File.Exists(full)) return "missing";
        if (!Path.GetExtension(full).Equals(".mp3", StringComparison.OrdinalIgnoreCase))
        {
            var info = new FileInfo(full);
            return $"file:{info.Length}:{info.LastWriteTimeUtc.Ticks}";
        }

        try
        {
            using var stream = new FileStream(full, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            var start = ReadId3v2PayloadStart(stream);
            var end = ReadMp3PayloadEnd(stream);
            if (end <= start) return $"mp3:{stream.Length}:empty";
            var payloadLength = end - start;

            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            hash.AppendData(Encoding.ASCII.GetBytes($"mp3-payload-v1|{payloadLength}|"));
            AppendSample(stream, hash, start, Math.Min(SampleBytes, payloadLength));

            if (payloadLength > SampleBytes * 2L)
            {
                var middle = start + Math.Max(0, (payloadLength / 2) - (SampleBytes / 2));
                AppendSample(stream, hash, middle, Math.Min(SampleBytes, end - middle));
            }

            if (payloadLength > SampleBytes)
            {
                var tail = Math.Max(start, end - SampleBytes);
                AppendSample(stream, hash, tail, Math.Min(SampleBytes, end - tail));
            }

            return Convert.ToHexString(hash.GetHashAndReset());
        }
        catch
        {
            var info = new FileInfo(full);
            return $"fallback:{info.Length}:{info.LastWriteTimeUtc.Ticks}";
        }
    }

    static long ReadId3v2PayloadStart(FileStream stream)
    {
        if (stream.Length < 10) return 0;
        Span<byte> header = stackalloc byte[10];
        stream.Position = 0;
        if (stream.Read(header) != header.Length) return 0;
        if (header[0] != (byte)'I' || header[1] != (byte)'D' || header[2] != (byte)'3') return 0;

        // ID3 uses four sync-safe bytes for size, excluding the 10-byte header.
        var size = ((header[6] & 0x7F) << 21)
                 | ((header[7] & 0x7F) << 14)
                 | ((header[8] & 0x7F) << 7)
                 | (header[9] & 0x7F);
        long start = 10L + size;
        // ID3v2.4 footer-present flag. The footer is an additional 10 bytes.
        if (header[3] == 4 && (header[5] & 0x10) != 0) start += 10;
        return Math.Clamp(start, 0, stream.Length);
    }

    static long ReadMp3PayloadEnd(FileStream stream)
    {
        var end = stream.Length;
        if (stream.Length >= 128)
        {
            Span<byte> tag = stackalloc byte[3];
            stream.Position = stream.Length - 128;
            if (stream.Read(tag) == 3 && tag[0] == (byte)'T' && tag[1] == (byte)'A' && tag[2] == (byte)'G')
                end -= 128;
        }
        return end;
    }

    static void AppendSample(FileStream stream, IncrementalHash hash, long position, long count)
    {
        if (count <= 0) return;
        stream.Position = Math.Clamp(position, 0, stream.Length);
        var buffer = new byte[(int)Math.Min(SampleBytes, count)];
        var remaining = count;
        while (remaining > 0)
        {
            var want = (int)Math.Min(buffer.Length, remaining);
            var read = stream.Read(buffer, 0, want);
            if (read <= 0) break;
            hash.AppendData(buffer, 0, read);
            remaining -= read;
        }
    }
}
