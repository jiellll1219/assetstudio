using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using AssetStudio;
using Xunit;

namespace AssetStudio.Tests
{
    // Self-contained tests for the Endfield raw PC bundle container. Reference
    // vectors were produced by the independently written Python decoder.
    public class EndfieldBundleTests
    {
        private const string ExpectedMask =
            "ac00bdcd75250563d04d2e0807913d5e07cac9ba68ec883168c67d437b21cf9e" +
            "54254a716318681a65ef308420381456c64cd077549a85083f06aaf1ecebfdec" +
            "8bc420d4ccb6b278209588dc257bd57890aba6b68143818ac9c40f65be81719f" +
            "d3fe724c024c01fd101d95aec1f85fd0011b341ea539bb55d917e0ec69695c37" +
            "ba2520a06358ad384a4e007e0b99bff34aebb20290df89e9014467a48394c8fe" +
            "1756a0a2ea20eec36e418289d84974606dfd182a09b8364db74812d5a1462d30" +
            "14b84624e08636132b977acdd8d95e0069bc47970111be424234067fb22be1b7" +
            "a0e73a6a2c3b4b3fb8c79e731adc919d170da8a6fd13d60ad09c6b5ce7fd2df0";

        // HG-LZ4 bytes generated from standard LZ4 block output by the inverse of
        // the token permutation and distance byte swap.
        private const string HgRepeat =
            "ff01456e646669656c642d48472d4c5a342d0010ff19112d4c5a342d";
        private const string HgPatterns =
            "ff02000102030405060708090a0b0c0d0e0f100011ffff31110001020304";
        private const string HgMixed =
            "ff1141414141626262624343434364646464454545456666666647474747686868680020cdff34000102030405060708090a" +
            "0b0c0d0e0f101112131415161718191a1b1c1d1e1f202122232425262728292a2b2c2d2e2f303132333435363738393a3b3c" +
            "3d3e3f41424300034e114243414243";
        private const string HgRandomish =
            "33ff1e135ca5ee3780c9125aa5ec377ec9105ba1ee377cc5125ba0e8377ec50c5ba2e93778c10a53a4ed367ec108539aed34" +
            "7fc50a5398e1367fc40c539ae1287fc60d5b94ed267fc8015a92ed247fb6015893e9267fb40d5a93e8207fb60d4493ea217f" +
            "b009429bec257eb609409bd2257cb70d429bd0297eb70c449bd22960b70e4583cc357ea7105982ca357ca7ee5980cb317ea7" +
            "ec5582cb3078a7ee559ccb3279a7e8519ac3347da6ee5198c30a7da4ef559ac30871a6ef549cc30a71b8ef569dcb047db6ef" +
            "5891ca027db4ef2691c80379b6ef249dca0378b0ef269dd4037ab1ef2099d20b7cb5ee2699d00b42b5ec279dd20b40b9ee27" +
            "9cd40b42b9f0279ed5337c85ce17a0e9327a85cc175ee9307b81ce175ce5327b80c8175ee52c7b82c91758e12a7384cd165e" +
            "e12873";
        private const string HgLarge =
            "ffffe6135ca5ee3780c9125aa5ec377ec9105ba1ee377cc5125ba0e8377ec50c5ba2e93778c10a53a4ed367ec108539aed34" +
            "7fc50a5398e1367fc40c539ae1287fc60d5b94ed267fc8015a92ed247fb6015893e9267fb40d5a93e8207fb60d4493ea217f" +
            "b009429bec257eb609409bd2257cb70d429bd0297eb70c449bd22960b70e4583cc357ea7105982ca357ca7ee5980cb317ea7" +
            "ec5582cb3078a7ee559ccb3279a7e8519ac3347da6ee5198c30a7da4ef559ac30871a6ef549cc30a71b8ef569dcb047db6ef" +
            "5891ca027db4ef2691c80379b6ef249dca0378b0ef269dd4037ab1ef2099d20b7cb5ee2699d00b42b5ec279dd20b40b9ee27" +
            "9cd40b42b9f0279ed5337c85ce17a0e9327a85cc175ee9307b81ce175ce5327b80c8175ee52c7b82c91758e12a7384cd165e" +
            "e1287303203d5a7794b1ceeb0825425f7c99b6d3f00d2a4764819ebbd8f5122f4c6986a3c0ddfa1734516e8ba8c5e2ff1c39" +
            "567390adcae704213e5b7895b2cfec092643607d9ab7d4f10e2b4865829fbcd9f613304d6a87a4c1defb1835526f8ca9c6e3" +
            "001d3a577491aecbe805223f5c7996b3d0ed0a2744617e9bb8d5f20f2c496683a0bddaf714314e6b88a5c2dffc193653708d" +
            "aac7e4011e3b587592afcce90623405d7a97b4d1ee0b2845627f9cb9d6f3102d4a6784a1bedbf815324f6c89a6c3e0fd1a37" +
            "54718e01f4ffffff0b11165ee12873";

        [Fact]
        public void MaskMatchesReferenceVector()
        {
            Assert.Equal(ExpectedMask, Convert.ToHexString(EndfieldCrypto.Mask).ToLowerInvariant());
        }

        public static IEnumerable<object[]> MaskCases()
        {
            yield return new object[] { 1, "ee6bb86b44339392bae631c8f61dd8f009243c635adab33c0b20923a2794bf22" };
            yield return new object[] { 15, "97ee7989b57d13f62f9e7bc1d2b046aecf00d8b40cdc67df423b55a697e9fc8a" };
            yield return new object[] { 16, "389d28db2ff3c82b0d2878d65924803d6897391abcd193de19545d1d75bd73c6" };
            yield return new object[] { 100, "b52f161573539880babb7d5cae78434cd83e8be84813005f97e79872fe35b4f4" };
            yield return new object[] { 256, "af707bff065ba624f6e56be3524ea8d8b9bef46ce8321357c8fb232d12b4eb1f" };
            yield return new object[] { 257, "2cd7c140dd6ece6c8a0a22ac3ae1743ccc0c866f16ab28e49e7145fcb9ef55d9" };
            yield return new object[] { 300, "5295fad383525ac68e6100a4c9b6bdc8d4a042ed13ef26c62e05758435d33327" };
            yield return new object[] { 500, "a8c1fbfed6718ae4c8537b90d3d301593816299a1810794874c498f7a340b8b7" };
            yield return new object[] { 1000, "0ad48e1030d6e1591f13f148827ed6696591dd752e7c347ead350e811ab97e12" };
        }

        private static byte[] MaskPlaintext(int length)
        {
            byte[] Range(int n) => Enumerable.Range(0, n).Select(i => (byte)i).ToArray();
            switch (length)
            {
                case 1: return new byte[] { 0 };
                case 15:
                case 16:
                case 100:
                case 256: return Range(length);
                case 257: return Range(256).Concat(new byte[] { (byte)'Z' }).ToArray();
                case 300: return Enumerable.Range(0, length).Select(i => (byte)(i * 37)).ToArray();
                case 500: return Range(250).Concat(Range(250)).ToArray();
                case 1000: return Enumerable.Range(0, length).Select(i => (byte)(i * 13 + 7)).ToArray();
                default: throw new ArgumentOutOfRangeException(nameof(length));
            }
        }

        [Theory]
        [MemberData(nameof(MaskCases))]
        public void SparseMaskXorMatchesReferenceVectors(int length, string expectedSha256)
        {
            var plain = MaskPlaintext(length);
            var data = (byte[])plain.Clone();
            EndfieldCrypto.XorDataMask(data);
            Assert.Equal(expectedSha256, Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant());

            // The mask is XOR, so it must undo itself.
            EndfieldCrypto.XorDataMask(data);
            Assert.Equal(plain, data);
        }

        private static byte[] FixturePlain(string name)
        {
            static byte[] Repeat(byte[] pattern, int count)
            {
                var result = new byte[pattern.Length * count];
                for (int i = 0; i < count; i++) Buffer.BlockCopy(pattern, 0, result, i * pattern.Length, pattern.Length);
                return result;
            }

            switch (name)
            {
                case "repeat":
                    return Repeat(Encoding.ASCII.GetBytes("Endfield-HG-LZ4-"), 20);
                case "patterns":
                    return Enumerable.Range(0, 600).Select(i => (byte)(i % 17)).ToArray();
                case "mixed":
                    return Repeat(Encoding.ASCII.GetBytes("AAAAbbbbCCCCddddEEEEffffGGGGhhhh"), 8)
                        .Concat(Enumerable.Range(0, 64).Select(i => (byte)i))
                        .Concat(Repeat(Encoding.ASCII.GetBytes("ABCABCABCABCABCABCABC"), 5))
                        .ToArray();
                case "randomish":
                    return Enumerable.Range(0, 300).Select(i => (byte)(((i * 73 + 19) ^ (i >> 3)) & 255)).ToArray();
                case "large":
                    var randomish = FixturePlain("randomish");
                    var pattern = Enumerable.Range(0, 200).Select(i => (byte)(i * 29 + 3)).ToArray();
                    var block = randomish.Concat(pattern).ToArray();
                    var result = new byte[1300];
                    for (int i = 0; i < result.Length; i++) result[i] = block[i % block.Length];
                    return result;
                default: throw new ArgumentOutOfRangeException(nameof(name));
            }
        }

        public static IEnumerable<object[]> HgFixtureCases()
        {
            yield return new object[] { "repeat", 320, HgRepeat };
            yield return new object[] { "patterns", 600, HgPatterns };
            yield return new object[] { "mixed", 425, HgMixed };
            yield return new object[] { "randomish", 300, HgRandomish };
            yield return new object[] { "large", 1300, HgLarge };
        }

        [Theory]
        [MemberData(nameof(HgFixtureCases))]
        public void HgLz4TokenPermutationAndBigEndianDistanceMatchReference(string name, int size, string hgHex)
        {
            var hg = Convert.FromHexString(hgHex);
            Assert.Equal(FixturePlain(name), EndfieldLz4.DecompressHg(hg, size));
        }

        private sealed class SynBlock
        {
            public byte[] Plain;
            public byte[] Hg;
            public bool Stored;
            public bool Extended;
            public uint ExtendedField;
        }

        private static SynBlock StoredBlock(byte[] plain) => new SynBlock { Plain = plain, Stored = true };
        private static SynBlock CompressedBlock(byte[] plain, byte[] hg) => new SynBlock { Plain = plain, Hg = hg };
        private static SynBlock ExtendedBlock(byte[] plain, byte[] hg, uint field) =>
            new SynBlock { Plain = plain, Hg = hg, Extended = true, ExtendedField = field };

        private static void AddBE16(List<byte> list, ushort value)
        {
            list.Add((byte)(value >> 8));
            list.Add((byte)value);
        }

        private static void AddBE32(List<byte> list, uint value)
        {
            list.Add((byte)(value >> 24));
            list.Add((byte)(value >> 16));
            list.Add((byte)(value >> 8));
            list.Add((byte)value);
        }

        private static void PutBE16(byte[] data, int offset, ushort value)
        {
            data[offset] = (byte)(value >> 8);
            data[offset + 1] = (byte)value;
        }

        private static void PutBE32(byte[] data, int offset, uint value)
        {
            data[offset] = (byte)(value >> 24);
            data[offset + 1] = (byte)(value >> 16);
            data[offset + 2] = (byte)(value >> 8);
            data[offset + 3] = (byte)value;
        }

        // Inverse of the big-endian header/node length obfuscation.
        private static uint EncodeSize32(uint value) => ((value >> 14) | (value << 18)) ^ 0xca08e58b;

        private static void EncodeBlockLength(uint value, out ushort rawLow, out ushort rawHigh)
        {
            uint high = value >> 14;
            uint low = value & 0x3fff;
            rawHigh = (ushort)(high ^ 0xdd0c);
            rawLow = (ushort)(((low << 2) ^ high ^ 0xef96) & 0xffff);
        }

        private static byte[] Masked(byte[] data)
        {
            var copy = (byte[])data.Clone();
            EndfieldCrypto.XorDataMask(copy);
            return copy;
        }

        // Valid standard LZ4 block consisting only of literals. Endfield's mode-3
        // directory table uses standard LZ4 after the sparse mask XOR.
        private static byte[] EncodeLiteralOnlyLz4(byte[] plain)
        {
            var result = new List<byte>();
            int literals = plain.Length;
            int nibble = Math.Min(literals, 15);
            result.Add((byte)(nibble << 4));
            if (nibble == 15)
            {
                int remaining = literals - 15;
                while (remaining >= 255)
                {
                    result.Add(255);
                    remaining -= 255;
                }
                result.Add((byte)remaining);
            }
            result.AddRange(plain);
            return result.ToArray();
        }

        private static byte[] BuildRaw(int tableMode, SynBlock[] blocks, (string Name, long Offset, long Size)[] nodes)
        {
            var info = new List<byte>();
            AddBE16(info, (ushort)((blocks.Length << 2) ^ 0x4df1));
            AddBE16(info, 0); // upper half of the four-byte block count field
            var storedData = new List<byte>();
            foreach (var block in blocks)
            {
                uint size = (uint)block.Plain.Length;
                byte[] storedBytes = block.Stored ? block.Plain : block.Hg;
                uint stored = (uint)storedBytes.Length;
                ushort tag = block.Stored ? (ushort)0x6e18 : block.Extended ? (ushort)0x780c : (ushort)0x7a0c;
                EncodeBlockLength(size, out var sizeLow, out var sizeHigh);
                EncodeBlockLength(stored, out var storedLow, out var storedHigh);
                ushort rawTag = (ushort)(tag ^ ((size >> 14) * 0x404));
                AddBE16(info, sizeLow);
                AddBE16(info, storedLow);
                AddBE16(info, sizeHigh);
                AddBE16(info, rawTag);
                AddBE16(info, storedHigh);
                if (block.Extended)
                {
                    AddBE32(info, block.ExtendedField);
                }
                if (block.Stored)
                {
                    storedData.AddRange(storedBytes);
                }
                else
                {
                    storedData.AddRange(Masked(storedBytes));
                }
            }

            AddBE16(info, (ushort)((nodes.Length << 2) ^ 0x9fc6));
            AddBE16(info, 0); // upper half of the four-byte node count field
            foreach (var node in nodes)
            {
                var record = new byte[16];
                PutBE32(record, 4, EncodeSize32((uint)node.Size));
                PutBE32(record, 12, EncodeSize32((uint)node.Offset));
                info.AddRange(record);
                var name = Encoding.UTF8.GetBytes(node.Name);
                for (int i = 0; i < name.Length; i++)
                {
                    info.Add((byte)(name[i] ^ 0x97 ^ (i & 0xff)));
                }
                info.Add(0);
                info.AddRange(new byte[4]);
            }
            var infoBytes = info.ToArray();

            byte[] tableBytes;
            if (tableMode == 0)
            {
                tableBytes = infoBytes;
            }
            else if (tableMode == 3)
            {
                tableBytes = Masked(EncodeLiteralOnlyLz4(infoBytes));
            }
            else
            {
                throw new ArgumentOutOfRangeException(nameof(tableMode));
            }

            int dataOffset = (48 + tableBytes.Length + 15) & ~15;
            int totalLength = dataOffset + storedData.Count;
            var header = new byte[48];
            const uint x = 0x13579bdf;
            const uint raw28 = 0x95c46530;
            PutBE32(header, 4, x ^ raw28);
            PutBE16(header, 8, 0xdd0c);
            PutBE32(header, 10, x);
            PutBE32(header, 14, x ^ 8);
            PutBE16(header, 18, 0x845d);
            PutBE16(header, 20, 0x1e05);
            PutBE32(header, 22, (uint)tableMode ^ x ^ 0xa7f49150);
            PutBE16(header, 26, (ushort)((infoBytes.Length << 2) ^ 0xef96));
            PutBE32(header, 28, raw28);
            PutBE16(header, 32, 0xdd0c);
            PutBE32(header, 34, EncodeSize32((uint)totalLength));
            PutBE16(header, 36, (ushort)(0x1e05 ^ 0xfb8e));
            PutBE16(header, 38, (ushort)((tableBytes.Length << 2) ^ 0xef96));

            var raw = new byte[totalLength];
            Buffer.BlockCopy(header, 0, raw, 0, 48);
            Buffer.BlockCopy(tableBytes, 0, raw, 48, tableBytes.Length);
            storedData.CopyTo(raw, dataOffset);
            return raw;
        }

        private static SynBlock[] MultiBlocks(out byte[] storedPlain, out long node0Size)
        {
            var repeatPlain = FixturePlain("repeat");
            storedPlain = Enumerable.Range(0, 200).Select(i => (byte)(0xa5 ^ i)).ToArray();
            var largePlain = FixturePlain("large");
            node0Size = repeatPlain.Length + storedPlain.Length;
            return new[]
            {
                CompressedBlock(repeatPlain, Convert.FromHexString(HgRepeat)),
                StoredBlock(storedPlain),
                CompressedBlock(largePlain, Convert.FromHexString(HgLarge))
            };
        }

        [Fact]
        public void HeaderInvariantsAcceptRawBundlesAndRejectOtherData()
        {
            var blocks = new[] { StoredBlock(new byte[32]) };
            var raw = BuildRaw(0, blocks, new[] { ("CAB-test", 0L, 32L) });
            Assert.True(EndfieldBundleCodec.LooksLikeRawBundle(raw.AsSpan(0, 48), raw.Length));
            Assert.False(EndfieldBundleCodec.LooksLikeRawBundle(raw.AsSpan(0, 48), raw.Length + 1));
            Assert.False(EndfieldBundleCodec.LooksLikeRawBundle(raw.AsSpan(0, 47), raw.Length));

            var standard = new byte[64];
            Encoding.ASCII.GetBytes("UnityFS\0").CopyTo(standard, 0);
            Assert.False(EndfieldBundleCodec.LooksLikeRawBundle(standard.AsSpan(0, 48), standard.Length));

            var bad = (byte[])raw.Clone();
            bad[40] = 1; // reserved bytes must be zero
            Assert.False(EndfieldBundleCodec.LooksLikeRawBundle(bad.AsSpan(0, 48), bad.Length));

            bad = (byte[])raw.Clone();
            bad[15] ^= 1; // breaks the x ^ 8 relation
            Assert.False(EndfieldBundleCodec.LooksLikeRawBundle(bad.AsSpan(0, 48), bad.Length));

            bad = (byte[])raw.Clone();
            bad[25] ^= 1; // changes the decoded table mode
            Assert.False(EndfieldBundleCodec.LooksLikeRawBundle(bad.AsSpan(0, 48), bad.Length));

            bad = (byte[])raw.Clone();
            bad[34] ^= 1; // declared total length no longer matches
            Assert.False(EndfieldBundleCodec.LooksLikeRawBundle(bad.AsSpan(0, 48), bad.Length));

            bad = (byte[])raw.Clone();
            bad[9] ^= 1; // signature marker
            Assert.False(EndfieldBundleCodec.LooksLikeRawBundle(bad.AsSpan(0, 48), bad.Length));
        }

        [Fact]
        public void Mode0BundleDecodesStoredBlockAndDirectory()
        {
            var plain = Enumerable.Range(0, 333).Select(i => (byte)(i * 7 + 3)).ToArray();
            var raw = BuildRaw(0, new[] { StoredBlock(plain) }, new[] { ("CAB-mode0", 0L, (long)plain.Length) });

            using var source = new MemoryStream(raw, writable: false);
            Assert.True(EndfieldBundleCodec.TryParse(source, out var parsed));
            Assert.Equal(0, parsed.TableMode);
            Assert.Equal(parsed.DataOffset, (int)source.Position);
            Assert.Single(parsed.Blocks);
            Assert.Equal(EndfieldBundleCodec.TagStored, parsed.Blocks[0].Tag);
            Assert.True(parsed.Blocks[0].IsStored);
            Assert.Equal((uint)plain.Length, parsed.Blocks[0].UncompressedSize);
            Assert.Equal((uint)plain.Length, parsed.Blocks[0].StoredSize);
            Assert.Single(parsed.Nodes);
            Assert.Equal("CAB-mode0", parsed.Nodes[0].Path);
            Assert.Equal(0, parsed.Nodes[0].Offset);
            Assert.Equal(plain.Length, parsed.Nodes[0].Size);

            var decoded = EndfieldBundleCodec.Decode(raw);
            Assert.Equal(plain, decoded.Data);
            Assert.Equal(plain.Length, decoded.Bundle.TotalUncompressedSize);
        }

        [Fact]
        public void Mode3BundleDecodesMode3TableStoredAndMaskedCompressedBlocks()
        {
            var blocks = MultiBlocks(out _, out long node0Size);
            var raw = BuildRaw(3, blocks, new[]
            {
                ("CAB-synthetic", 0L, node0Size),
                ("CAB-synthetic.resS", node0Size, (long)blocks[2].Plain.Length)
            });
            // The compressed table in this synthetic container is literal-only and
            // larger than its output; the decoder must follow the declared sizes.
            var decoded = EndfieldBundleCodec.Decode(raw);
            Assert.Equal(3, decoded.Bundle.TableMode);
            Assert.Equal(3, decoded.Bundle.Blocks.Count);
            Assert.Equal(EndfieldBundleCodec.TagCompressed, decoded.Bundle.Blocks[0].Tag);
            Assert.Equal(EndfieldBundleCodec.TagStored, decoded.Bundle.Blocks[1].Tag);
            Assert.Equal(EndfieldBundleCodec.TagCompressed, decoded.Bundle.Blocks[2].Tag);
            Assert.True(decoded.Bundle.Blocks[2].StoredSize > 256); // exercises >256-byte sparse mask
            Assert.Equal(2, decoded.Bundle.Nodes.Count);
            Assert.Equal("CAB-synthetic", decoded.Bundle.Nodes[0].Path);
            Assert.Equal("CAB-synthetic.resS", decoded.Bundle.Nodes[1].Path);
            Assert.Equal(0, decoded.Bundle.Nodes[0].Offset);
            Assert.Equal(node0Size, decoded.Bundle.Nodes[0].Size);
            Assert.Equal(node0Size, decoded.Bundle.Nodes[1].Offset);
            Assert.Equal(blocks[2].Plain.Length, decoded.Bundle.Nodes[1].Size);
            var expected = blocks[0].Plain.Concat(blocks[1].Plain).Concat(blocks[2].Plain).ToArray();
            Assert.Equal(expected, decoded.Data);
            Assert.Equal(expected.Length, decoded.Bundle.TotalUncompressedSize);
        }

        [Fact]
        public void Extended780cBlockRequiresCallbackAndThenDecodes()
        {
            const uint field = 0xb0c1dd0b;
            var plain = FixturePlain("repeat");
            var hg = Convert.FromHexString(HgRepeat);
            var raw = BuildRaw(3, new[] { ExtendedBlock(plain, hg, field) },
                new[] { ("CAB-extended", 0L, (long)plain.Length) });

            var error = Assert.Throws<EndfieldBundleFormatException>(() => EndfieldBundleCodec.Decode(raw));
            Assert.Contains("block 0", error.Message);
            Assert.Contains("0x780c", error.Message);
            Assert.Contains("0xb0c1dd0b", error.Message);
            Assert.Contains("ExtendedBlockDecoder", error.Message);

            int calls = 0;
            uint seenField = 0;
            byte[] seenStored = null;
            var options = new EndfieldDecodeOptions
            {
                ExtendedBlockDecoder = (encodedField, storedBlock) =>
                {
                    calls++;
                    seenField = encodedField;
                    seenStored = storedBlock.ToArray();
                    // The extension decoder returns HG-LZ4 bytes; this synthetic
                    // extension is the normal sparse mask, so undo it.
                    return Masked(storedBlock.ToArray());
                }
            };
            var decoded = EndfieldBundleCodec.Decode(raw, options);
            Assert.Equal(1, calls);
            Assert.Equal(field, seenField);
            Assert.Equal(Masked(hg), seenStored);
            Assert.Equal(plain, decoded.Data);
            Assert.True(decoded.Bundle.Blocks[0].HasExtendedField);
            Assert.Equal(field, decoded.Bundle.Blocks[0].ExtendedField);

            calls = 0;
            using (var reader = new FileReader("synthetic-extended.ab", new MemoryStream(raw, writable: false)))
            {
                var bundleFile = new BundleFile(reader, GameManager.GetGame(GameType.Normal), options);
                Assert.Equal(1, calls);
                Assert.Single(bundleFile.fileList);
                Assert.Equal("CAB-extended", bundleFile.fileList[0].path);
                Assert.Equal(plain, ReadAll(bundleFile.fileList[0].stream));
            }

            var nullOptions = new EndfieldDecodeOptions { ExtendedBlockDecoder = (_, _) => null };
            var nullError = Assert.Throws<EndfieldBundleFormatException>(() => EndfieldBundleCodec.Decode(raw, nullOptions));
            Assert.Contains("returned null", nullError.Message);
        }

        [Fact]
        public void MalformedDirectoryAndUnsupportedTagsThrowClearErrors()
        {
            var blocks = new[] { StoredBlock(new byte[64]) };
            var raw = BuildRaw(0, blocks, new[] { ("CAB-bad", 0L, 64L) });

            // In a mode-0 table the first record starts at 48 + 4 and its raw tag is at +6.
            var badTag = (byte[])raw.Clone();
            badTag[58] = 0;
            badTag[59] = 0;
            var tagError = Assert.Throws<EndfieldBundleFormatException>(() => EndfieldBundleCodec.Decode(badTag));
            Assert.Contains("unsupported tag", tagError.Message);
            Assert.Contains("block 0", tagError.Message);

            var truncated = (byte[])raw.Clone();
            truncated[48] = 0xff;
            truncated[49] = 0xff;
            var tableError = Assert.Throws<EndfieldBundleFormatException>(() => EndfieldBundleCodec.Decode(truncated));
            Assert.Contains("Endfield bundle", tableError.Message);
            Assert.Contains("block 1", tableError.Message);

            var badNode = BuildRaw(0, blocks, new[] { ("CAB-bad", 10L, 64L) });
            var nodeError = Assert.Throws<EndfieldBundleFormatException>(() => EndfieldBundleCodec.Decode(badNode));
            Assert.Contains("outside", nodeError.Message);
            Assert.Contains("CAB-bad", nodeError.Message);

            var notRaw = new byte[64];
            Encoding.ASCII.GetBytes("UnityFS\0").CopyTo(notRaw, 0);
            var notRawError = Assert.Throws<EndfieldBundleFormatException>(() => EndfieldBundleCodec.Decode(notRaw));
            Assert.Contains("not an Endfield raw bundle", notRawError.Message);
        }

        [Theory]
        [InlineData(GameType.Normal)]
        [InlineData(GameType.ArknightsEndfield)]
        public void BundleFileAutoDetectsRawContainerForBothGameModes(GameType gameType)
        {
            var blocks = MultiBlocks(out _, out long node0Size);
            var raw = BuildRaw(3, blocks, new[]
            {
                ("CAB-synthetic", 0L, node0Size),
                ("CAB-synthetic.resS", node0Size, (long)blocks[2].Plain.Length)
            });

            using var reader = new FileReader("synthetic-endfield.ab", new MemoryStream(raw, writable: false));
            Assert.Equal(FileType.BundleFile, reader.FileType);
            var bundle = new BundleFile(reader, GameManager.GetGame(gameType));
            Assert.Equal("UnityFS", bundle.m_Header.signature);
            Assert.Equal(2, bundle.fileList.Count);
            Assert.Equal("CAB-synthetic", bundle.fileList[0].path);
            Assert.Equal("CAB-synthetic.resS", bundle.fileList[1].path);
            var expected0 = blocks[0].Plain.Concat(blocks[1].Plain).ToArray();
            Assert.Equal(expected0, ReadAll(bundle.fileList[0].stream));
            Assert.Equal(blocks[2].Plain, ReadAll(bundle.fileList[1].stream));
            Assert.Equal(raw.LongLength, bundle.m_Header.size);
        }

        private static byte[] ReadAll(Stream stream)
        {
            long saved = stream.Position;
            stream.Position = 0;
            using var copy = new MemoryStream();
            stream.CopyTo(copy);
            stream.Position = saved;
            return copy.ToArray();
        }
    }
}
