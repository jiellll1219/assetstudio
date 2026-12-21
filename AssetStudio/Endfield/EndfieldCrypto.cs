using System;
using System.Threading;

namespace AssetStudio
{
    // Arknights: Endfield PC raw AssetBundle table/block cipher.
    // The AES-like block cipher uses a custom S-box; its output, fed through a
    // RotL8/xor feedback, produces the 256-byte sparse XOR mask.
    internal static class EndfieldCrypto
    {
        private const string KeyHex = "3af18c47b2096dee5124907c18d3a462";
        private const string IvHex = "c7125ea904db3388f20e774965ba1c93";
        private const string SBoxHex =
            "e4b9450792822f43f5c92225a94f466d4a718b6c8cebb2accf0c9e013832d393" +
            "9863da96e5c4c36b7f2672d797d580bc5dbb55671073b38de2352947a8603fc5" +
            "ef68ecbeabc6b85cd8150954f37a40a2300adc53fadbf178deadf0b5c1819f3e" +
            "839031f2fb21288506cacd1ed43ca0c823166e891de7ee5e42bdcb1350a64e49" +
            "58df2c8487b69152dd19f92b4d77ba04a541ce943d5ffc9b799a7e655ab16634" +
            "56a71abfea7d270b592eae1433c05139c73a2a9df47cccd1d670370e75021be3" +
            "e9480d242df7d2b7afa3a1647bedf805953b74fd62d00fff4baa885b03b4e89c" +
            "b0171c7657e0a44420d98e11866936fe4c6f616a8fe1188a1299e61f0008f6c2";
        private const ulong FeedbackSeed = 0xf19ab7752cdd0196UL;

        private static readonly byte[] Key = Convert.FromHexString(KeyHex);
        private static readonly byte[] Iv = Convert.FromHexString(IvHex);
        private static readonly byte[] SBox = Convert.FromHexString(SBoxHex);
        private static readonly Lazy<byte[]> MaskLazy = new Lazy<byte[]>(GenerateMask, LazyThreadSafetyMode.ExecutionAndPublication);

        internal static ReadOnlySpan<byte> Mask => MaskLazy.Value;

        private static int XTime(int x) => (x << 1) ^ ((x & 0x80) != 0 ? 0x11b : 0);

        private static byte[][] ExpandKey(byte[] key, byte[] sbox)
        {
            var roundKeys = new byte[11][];
            roundKeys[0] = (byte[])key.Clone();
            int rc = 1;
            for (int round = 0; round < 10; round++)
            {
                var k = roundKeys[round];
                // Mirrors the reference implementation: a 20-byte working buffer whose
                // second half is filled with a running XOR of the round key words.
                var t = new byte[20];
                t[0] = (byte)(sbox[k[13]] ^ rc);
                t[1] = sbox[k[14]];
                t[2] = sbox[k[15]];
                t[3] = sbox[k[12]];
                rc = XTime(rc);
                for (int j = 0; j < 16; j++)
                {
                    t[4 + j] = (byte)(k[j] ^ t[j]);
                }
                var next = new byte[16];
                Buffer.BlockCopy(t, 4, next, 0, 16);
                roundKeys[round + 1] = next;
            }
            return roundKeys;
        }

        private static void EncryptBlock(byte[] input, byte[][] roundKeys, byte[] sbox, byte[] output)
        {
            var x = new byte[16];
            for (int i = 0; i < 16; i++)
            {
                x[i] = (byte)(input[i] ^ roundKeys[0][i]);
            }

            for (int round = 1; round <= 10; round++)
            {
                var shifted = new byte[16];
                for (int i = 0; i < 16; i++)
                {
                    shifted[i] = sbox[x[(i + 4 * (i % 4)) % 16]];
                }
                x = shifted;

                if (round < 10)
                {
                    for (int j = 0; j < 16; j += 4)
                    {
                        int a0 = x[j], a1 = x[j + 1], a2 = x[j + 2], a3 = x[j + 3];
                        int t = a0 ^ a1 ^ a2 ^ a3;
                        x[j] = (byte)(a0 ^ t ^ XTime(a0 ^ a1));
                        x[j + 1] = (byte)(a1 ^ t ^ XTime(a1 ^ a2));
                        x[j + 2] = (byte)(a2 ^ t ^ XTime(a2 ^ a3));
                        x[j + 3] = (byte)(a3 ^ t ^ XTime(a3 ^ a0));
                    }
                }

                var key = roundKeys[round];
                for (int i = 0; i < 16; i++)
                {
                    x[i] ^= key[i];
                }
            }

            Buffer.BlockCopy(x, 0, output, 0, 16);
        }

        private static byte[] GenerateMask()
        {
            var roundKeys = ExpandKey(Key, SBox);
            var state = (byte[])Iv.Clone();
            var mask = new byte[256];
            var block = new byte[16];
            for (int round = 0; round < 16; round++)
            {
                EncryptBlock(state, roundKeys, SBox, block);
                Buffer.BlockCopy(block, 0, mask, round * 16, 16);
                var next = new byte[16];
                for (int i = 0; i < 16; i++)
                {
                    int y = (block[i] ^ (byte)(FeedbackSeed >> (8 * (i % 8))) ^ (31 * i)) & 0xff;
                    next[i] = SBox[((y << 3) & 0xff) | (y >> 5)];
                }
                state = next;
            }
            return mask;
        }

        // XOR is its own inverse, so the same routine masks synthetic test data.
        internal static void XorDataMask(Span<byte> data)
        {
            int length = data.Length;
            if (length == 0)
            {
                return;
            }
            var mask = MaskLazy.Value;
            if (length <= 256)
            {
                for (int i = 0; i < length; i++)
                {
                    data[i] ^= mask[i];
                }
                return;
            }

            int blocks = length / 16;
            int width = Math.Max(1, 256 / blocks);
            int groups = Math.Min(blocks, 256 / width);
            for (int j = 0; j < groups; j++)
            {
                int dataOffset = j * 16;
                int maskOffset = j * width;
                for (int i = 0; i < width; i++)
                {
                    data[dataOffset + i] ^= mask[maskOffset + i];
                }
            }
        }
    }
}
