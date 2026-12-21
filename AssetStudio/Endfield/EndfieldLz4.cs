using System;

namespace AssetStudio
{
    // Endfield's HG block compressor is LZ4 block format with two changes:
    // the literal/match nibbles of each token are permuted, and the 16-bit
    // match distance is stored big-endian instead of little-endian.
    internal static class EndfieldLz4
    {
        internal static void TranslateHgToStandardInPlace(Span<byte> data)
        {
            int i = 0;
            int length = data.Length;
            while (i < length)
            {
                byte token = data[i];
                int literals = (token & 3) | ((token >> 2) & 12);
                int match = ((token >> 2) & 3) | ((token >> 4) & 12);
                data[i] = (byte)((literals << 4) | match);
                i++;

                if (literals == 15)
                {
                    byte extension;
                    do
                    {
                        if (i >= length)
                        {
                            throw new EndfieldBundleFormatException("invalid HG-LZ4 stream: truncated literal length");
                        }
                        extension = data[i++];
                        literals += extension;
                    } while (extension == 255);
                }

                if (literals > length - i)
                {
                    throw new EndfieldBundleFormatException("invalid HG-LZ4 stream: literal run exceeds input");
                }
                i += literals;

                if (i == length)
                {
                    break;
                }
                if (i + 2 > length)
                {
                    throw new EndfieldBundleFormatException("invalid HG-LZ4 stream: truncated match distance");
                }

                byte distanceLow = data[i];
                data[i] = data[i + 1];
                data[i + 1] = distanceLow;
                i += 2;

                if (match == 15)
                {
                    byte extension;
                    do
                    {
                        if (i >= length)
                        {
                            throw new EndfieldBundleFormatException("invalid HG-LZ4 stream: truncated match length");
                        }
                        extension = data[i++];
                    } while (extension == 255);
                }
            }
        }

        internal static byte[] DecompressHg(ReadOnlySpan<byte> hgData, int expectedSize)
        {
            if (expectedSize < 0 || expectedSize > EndfieldBundleCodec.MaxBlockSize)
            {
                throw new EndfieldBundleFormatException($"invalid uncompressed block size {expectedSize}");
            }
            var work = hgData.ToArray();
            TranslateHgToStandardInPlace(work);
            var result = new byte[expectedSize];
            int written;
            try
            {
                written = LZ4.Instance.Decompress(work, result);
            }
            catch (Exception ex)
            {
                throw new EndfieldBundleFormatException($"HG-LZ4 decompression failed: {ex.Message}", ex);
            }
            if (written != expectedSize)
            {
                throw new EndfieldBundleFormatException($"HG-LZ4 decompression wrote {written} bytes, expected {expectedSize}");
            }
            return result;
        }
    }
}
