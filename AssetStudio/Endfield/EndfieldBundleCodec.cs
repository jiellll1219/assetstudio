using System;
using System.Buffers;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace AssetStudio
{
    // The raw PC bundles use an opaque 48-byte big-endian header (no "UnityFS"
    // signature), a masked/LZ4 or plain block-directory table, then independent
    // (possibly HG-LZ4 compressed) data blocks.
    public sealed class EndfieldBundleFormatException : IOException
    {
        public EndfieldBundleFormatException(string message) : base(message)
        {
        }

        public EndfieldBundleFormatException(string message, Exception innerException) : base(message, innerException)
        {
        }
    }

    // Extension hook for blocks carrying tag 0x780c. The callback receives the
    // block's extra BE32 field and its stored bytes, and returns HG-LZ4 bytes
    // (the bytes the normal HG-LZ4 decompressor would have consumed).
    public delegate byte[] EndfieldExtendedBlockDecoder(uint encodedField, ReadOnlyMemory<byte> storedBlock);

    public sealed class EndfieldDecodeOptions
    {
        public EndfieldExtendedBlockDecoder ExtendedBlockDecoder { get; set; }
    }

    public sealed class EndfieldStorageBlock
    {
        public int Index { get; }
        public uint UncompressedSize { get; }
        public uint StoredSize { get; }
        public ushort Tag { get; }
        public uint ExtendedField { get; }
        public bool HasExtendedField => Tag == EndfieldBundleCodec.TagExtended;
        public bool IsStored => Tag == EndfieldBundleCodec.TagStored;

        internal EndfieldStorageBlock(int index, uint uncompressedSize, uint storedSize, ushort tag, uint extendedField)
        {
            Index = index;
            UncompressedSize = uncompressedSize;
            StoredSize = storedSize;
            Tag = tag;
            ExtendedField = extendedField;
        }
    }

    public sealed class EndfieldBundleNode
    {
        public string Path { get; }
        public long Offset { get; }
        public long Size { get; }

        internal EndfieldBundleNode(string path, long offset, long size)
        {
            Path = path;
            Offset = offset;
            Size = size;
        }
    }

    public sealed class EndfieldRawBundle
    {
        public int TableMode { get; }
        public long DeclaredSize { get; }
        public int TableCompressedSize { get; }
        public int TableUncompressedSize { get; }
        public int DataOffset { get; }
        public long RawStart { get; }
        public IReadOnlyList<EndfieldStorageBlock> Blocks { get; }
        public IReadOnlyList<EndfieldBundleNode> Nodes { get; }
        public long TotalUncompressedSize { get; }

        internal EndfieldRawBundle(int tableMode, long declaredSize, int tableCompressedSize, int tableUncompressedSize,
            int dataOffset, long rawStart, IReadOnlyList<EndfieldStorageBlock> blocks,
            IReadOnlyList<EndfieldBundleNode> nodes, long totalUncompressedSize)
        {
            TableMode = tableMode;
            DeclaredSize = declaredSize;
            TableCompressedSize = tableCompressedSize;
            TableUncompressedSize = tableUncompressedSize;
            DataOffset = dataOffset;
            RawStart = rawStart;
            Blocks = blocks;
            Nodes = nodes;
            TotalUncompressedSize = totalUncompressedSize;
        }
    }

    public sealed class EndfieldDecodedBundle
    {
        public EndfieldRawBundle Bundle { get; }
        public byte[] Data { get; }

        internal EndfieldDecodedBundle(EndfieldRawBundle bundle, byte[] data)
        {
            Bundle = bundle;
            Data = data;
        }
    }

    public static class EndfieldBundleCodec
    {
        internal const int HeaderSize = 48;
        internal const uint MaxBlockSize = 0x20000;
        internal const int MaxTableSize = 0x3fff;
        internal const ushort TagStored = 0x6e18;
        internal const ushort TagCompressed = 0x7a0c;
        internal const ushort TagExtended = 0x780c;

        private static readonly UTF8Encoding StrictUtf8 = new UTF8Encoding(false, true);
        private static readonly Regex UnityVersionPattern = new Regex(@"^[0-9]+\.[0-9]+\.[0-9]+[a-zA-Z][0-9]+$", RegexOptions.CultureInvariant);

        private static ushort BE16(ReadOnlySpan<byte> data, int offset) =>
            (ushort)((data[offset] << 8) | data[offset + 1]);

        private static uint BE32(ReadOnlySpan<byte> data, int offset) =>
            ((uint)data[offset] << 24) | ((uint)data[offset + 1] << 16) | ((uint)data[offset + 2] << 8) | data[offset + 3];

        private static ulong BE64(ReadOnlySpan<byte> data, int offset) =>
            ((ulong)BE32(data, offset) << 32) | BE32(data, offset + 4);

        // Mirrors size32(): xor key then rotate left by 14 bits.
        private static uint Size32(uint value)
        {
            value ^= 0xca08e58b;
            return (value >> 18) | (value << 14);
        }

        /// <summary>
        /// Checks format invariants shared by all observed raw HG bundles. This only
        /// inspects the 48-byte header and the declared total length, so it is cheap
        /// enough for file-type detection on arbitrary resource files.
        /// </summary>
        public static bool LooksLikeRawBundle(ReadOnlySpan<byte> header, long availableLength)
        {
            if (header.Length < HeaderSize || availableLength < HeaderSize || availableLength > uint.MaxValue)
            {
                return false;
            }
            if (BE16(header, 8) != 0xdd0c || BE16(header, 32) != 0xdd0c || BE16(header, 18) != 0x845d)
            {
                return false;
            }
            if ((BE16(header, 20) ^ BE16(header, 36)) != 0xfb8e)
            {
                return false;
            }
            uint x = BE32(header, 10);
            if (BE32(header, 14) != (x ^ 8) || BE32(header, 28) != (x ^ BE32(header, 4)))
            {
                return false;
            }
            if (Size32(BE32(header, 34)) != (uint)availableLength)
            {
                return false;
            }
            uint mode = BE32(header, 22) ^ x ^ 0xa7f49150;
            if (mode != 0 && mode != 3)
            {
                return false;
            }
            if (BE64(header, 40) != 0)
            {
                return false;
            }

            int uncompressedTableSize = (BE16(header, 26) ^ 0xef96) >> 2;
            int compressedTableSize = (BE16(header, 38) ^ 0xef96) >> 2;
            if (uncompressedTableSize <= 0 || compressedTableSize <= 0)
            {
                return false;
            }
            if (HeaderSize + compressedTableSize > availableLength)
            {
                return false;
            }
            int dataOffset = (HeaderSize + compressedTableSize + 15) & ~15;
            if (dataOffset >= availableLength)
            {
                return false;
            }
            return true;
        }

        private static void ReadExactly(Stream source, byte[] buffer, int offset, int count, string what)
        {
            int total = 0;
            while (total < count)
            {
                int read;
                try
                {
                    read = source.Read(buffer, offset + total, count - total);
                }
                catch (Exception ex) when (ex is IOException || ex is NotSupportedException)
                {
                    throw new EndfieldBundleFormatException($"Unable to read Endfield bundle {what}: {ex.Message}", ex);
                }
                if (read <= 0)
                {
                    throw new EndfieldBundleFormatException(
                        $"Unexpected end of Endfield bundle while reading {what} (wanted {count} bytes, got {total}).");
                }
                total += read;
            }
        }

        /// <summary>
        /// Parses the header, decrypts/decompresses the block-directory table and
        /// validates block records, the directory and data coverage. No block data
        /// is decompressed here. On success the source is positioned at block data;
        /// on a non-match the source position is restored and false is returned.
        /// </summary>
        public static bool TryParse(Stream source, out EndfieldRawBundle bundle)
        {
            if (source == null)
            {
                throw new ArgumentNullException(nameof(source));
            }
            bundle = null;
            if (!source.CanRead || !source.CanSeek)
            {
                return false;
            }

            long start = source.Position;
            long available = source.Length - start;
            if (available < HeaderSize)
            {
                return false;
            }

            var header = new byte[HeaderSize];
            ReadExactly(source, header, 0, HeaderSize, "header");
            if (!LooksLikeRawBundle(header, available))
            {
                source.Position = start;
                return false;
            }

            bundle = ParseKnownHeader(source, header, start, available);
            return true;
        }

        private static EndfieldRawBundle ParseKnownHeader(Stream source, byte[] header, long start, long available)
        {
            uint x = BE32(header, 10);
            int mode = (int)(BE32(header, 22) ^ x ^ 0xa7f49150);
            int uncompressedTableSize = (BE16(header, 26) ^ 0xef96) >> 2;
            int compressedTableSize = (BE16(header, 38) ^ 0xef96) >> 2;
            if (mode != 0 && mode != 3)
            {
                throw new EndfieldBundleFormatException($"Unsupported Endfield bundle table mode {mode}.");
            }
            if (compressedTableSize <= 0 || HeaderSize + compressedTableSize > available)
            {
                throw new EndfieldBundleFormatException(
                    $"Invalid Endfield bundle table length {compressedTableSize} for a {available}-byte bundle.");
            }

            var storedTable = new byte[compressedTableSize];
            ReadExactly(source, storedTable, 0, compressedTableSize, "directory table");

            byte[] info;
            if (mode == 0)
            {
                if (compressedTableSize != uncompressedTableSize)
                {
                    throw new EndfieldBundleFormatException(
                        $"Endfield bundle table size mismatch: header declares {uncompressedTableSize} bytes, stored table has {compressedTableSize} bytes.");
                }
                info = storedTable;
            }
            else
            {
                if (uncompressedTableSize <= 0)
                {
                    throw new EndfieldBundleFormatException("Endfield bundle declares an empty directory table.");
                }
                EndfieldCrypto.XorDataMask(storedTable);
                info = new byte[uncompressedTableSize];
                int written;
                try
                {
                    written = LZ4.Instance.Decompress(storedTable, info);
                }
                catch (Exception ex)
                {
                    throw new EndfieldBundleFormatException($"Endfield bundle directory table LZ4 decompression failed: {ex.Message}", ex);
                }
                if (written != uncompressedTableSize)
                {
                    throw new EndfieldBundleFormatException(
                        $"Endfield bundle table decompressed to {written} bytes, expected {uncompressedTableSize}.");
                }
            }

            int dataOffset = (HeaderSize + compressedTableSize + 15) & ~15;
            if (dataOffset >= available)
            {
                throw new EndfieldBundleFormatException(
                    $"Endfield bundle data offset {dataOffset} is outside the {available}-byte bundle.");
            }

            // Consume padding so sequential callers are positioned at the block data.
            int padding = dataOffset - (HeaderSize + compressedTableSize);
            if (padding > 0)
            {
                var discard = new byte[padding];
                ReadExactly(source, discard, 0, padding, "table padding");
            }

            ParseTable(info, out var blocks, out var nodes, out long totalUncompressed, out long totalStored);
            long dataLength = available - dataOffset;
            if (totalStored != dataLength)
            {
                throw new EndfieldBundleFormatException(
                    $"Endfield bundle block sizes do not cover data: records store {totalStored} bytes, bundle has {dataLength} bytes from offset {dataOffset}.");
            }
            foreach (var node in nodes)
            {
                if (node.Offset < 0 || node.Offset > totalUncompressed || node.Size < 0 ||
                    node.Size > totalUncompressed - node.Offset)
                {
                    throw new EndfieldBundleFormatException(
                        $"Endfield bundle directory entry '{node.Path}' (offset {node.Offset}, size {node.Size}) lies outside the {totalUncompressed}-byte decoded data.");
                }
            }

            return new EndfieldRawBundle(mode, available, compressedTableSize, uncompressedTableSize,
                dataOffset, start, blocks, nodes, totalUncompressed);
        }

        private static void Require(ReadOnlySpan<byte> info, int offset, int count, string what)
        {
            if (offset < 0 || count < 0 || offset > info.Length - count)
            {
                throw new EndfieldBundleFormatException(
                    $"Endfield bundle directory table is truncated while reading {what} (offset {offset}, need {count} bytes, table is {info.Length} bytes).");
            }
        }

        private static uint DecodeLength(ReadOnlySpan<byte> info, int recordStart, int lowOffset, int highOffset)
        {
            uint h = (uint)(BE16(info, recordStart + highOffset) ^ 0xdd0c);
            uint low = (uint)(BE16(info, recordStart + lowOffset) ^ h ^ 0xef96);
            return (h << 14) | (low >> 2);
        }

        private static void ParseTable(byte[] info, out List<EndfieldStorageBlock> blocks,
            out List<EndfieldBundleNode> nodes, out long totalUncompressed, out long totalStored)
        {
            ReadOnlySpan<byte> span = info;
            Require(span, 0, 4, "block count");
            int blockCount = (BE16(span, 0) ^ 0x4df1) >> 2;
            if (blockCount == 0)
            {
                throw new EndfieldBundleFormatException("Endfield bundle directory table declares no data blocks.");
            }
            blocks = new List<EndfieldStorageBlock>(blockCount);
            totalUncompressed = 0;
            totalStored = 0;
            int p = 4;
            for (int index = 0; index < blockCount; index++)
            {
                Require(span, p, 10, $"block record {index}");
                uint size = DecodeLength(span, p, 0, 4);
                uint stored = DecodeLength(span, p, 2, 8);
                uint tag = (uint)(BE16(span, p + 6) ^ (int)((size >> 14) * 0x404u));
                bool storedOnly = size == stored;
                if (storedOnly ? tag != TagStored : tag != TagCompressed && tag != TagExtended)
                {
                    throw new EndfieldBundleFormatException(
                        $"Endfield bundle block {index} has unsupported tag 0x{tag:x8} (uncompressed {size}, stored {stored}).");
                }
                if (stored == 0 || stored > size || size > MaxBlockSize)
                {
                    throw new EndfieldBundleFormatException(
                        $"Endfield bundle block {index} has invalid sizes: uncompressed {size}, stored {stored} (limit {MaxBlockSize}).");
                }
                p += 10;
                uint extendedField = 0;
                if (tag == TagExtended)
                {
                    Require(span, p, 4, $"extended field of block {index}");
                    extendedField = BE32(span, p);
                    p += 4;
                }
                blocks.Add(new EndfieldStorageBlock(index, size, stored, (ushort)tag, extendedField));
                totalUncompressed += size;
                totalStored += stored;
            }

            Require(span, p, 4, "directory entry count");
            int nodeCount = (BE16(span, p) ^ 0x9fc6) >> 2;
            p += 4;
            if (nodeCount == 0)
            {
                throw new EndfieldBundleFormatException("Endfield bundle directory table contains no nodes.");
            }
            nodes = new List<EndfieldBundleNode>(nodeCount);
            for (int index = 0; index < nodeCount; index++)
            {
                Require(span, p, 16, $"directory entry {index}");
                long nodeSize = Size32(BE32(span, p + 4));
                long nodeOffset = Size32(BE32(span, p + 12));
                int nameStart = p + 16;
                int nul = span.Slice(nameStart).IndexOf((byte)0);
                if (nul < 0)
                {
                    throw new EndfieldBundleFormatException(
                        $"Endfield bundle directory entry {index} has an unterminated name.");
                }
                int nameLength = nul;
                var nameBytes = new byte[nameLength];
                for (int i = 0; i < nameLength; i++)
                {
                    nameBytes[i] = (byte)(span[nameStart + i] ^ 0x97 ^ (i & 0xff));
                }
                string path;
                try
                {
                    path = StrictUtf8.GetString(nameBytes);
                }
                catch (DecoderFallbackException ex)
                {
                    throw new EndfieldBundleFormatException(
                        $"Endfield bundle directory entry {index} name is not valid UTF-8.", ex);
                }
                nodes.Add(new EndfieldBundleNode(path, nodeOffset, nodeSize));
                p = nameStart + nul + 5;
            }
            if (p != span.Length)
            {
                throw new EndfieldBundleFormatException(
                    $"Endfield bundle directory length mismatch: parsed {p} bytes of a {span.Length}-byte table.");
            }
        }

        /// <summary>Decodes all data blocks to the supplied output stream.</summary>
        public static void DecodeTo(Stream rawSource, EndfieldRawBundle bundle, Stream output, EndfieldDecodeOptions options = null)
        {
            if (rawSource == null) throw new ArgumentNullException(nameof(rawSource));
            if (bundle == null) throw new ArgumentNullException(nameof(bundle));
            if (output == null) throw new ArgumentNullException(nameof(output));
            if (!rawSource.CanRead || !rawSource.CanSeek)
            {
                throw new NotSupportedException("Decoding an Endfield bundle requires a readable, seekable source stream.");
            }

            rawSource.Position = bundle.RawStart + bundle.DataOffset;
            var compressed = ArrayPool<byte>.Shared.Rent((int)MaxBlockSize);
            var decompressed = ArrayPool<byte>.Shared.Rent((int)MaxBlockSize);
            try
            {
                var decoder = options?.ExtendedBlockDecoder;
                foreach (var block in bundle.Blocks)
                {
                    int expected = (int)block.UncompressedSize;
                    int stored = (int)block.StoredSize;
                    int index = block.Index;
                    ReadExactly(rawSource, compressed, 0, stored, $"block {index}");

                    if (block.Tag == TagStored)
                    {
                        output.Write(compressed, 0, stored);
                    }
                    else if (block.Tag == TagCompressed)
                    {
                        var work = compressed.AsSpan(0, stored);
                        EndfieldCrypto.XorDataMask(work);
                        int written;
                        try
                        {
                            EndfieldLz4.TranslateHgToStandardInPlace(work);
                            written = LZ4.Instance.Decompress(work, decompressed.AsSpan(0, expected));
                        }
                        catch (EndfieldBundleFormatException ex)
                        {
                            throw new EndfieldBundleFormatException($"Endfield bundle block {index}: {ex.Message}", ex);
                        }
                        catch (Exception ex)
                        {
                            throw new EndfieldBundleFormatException($"Endfield bundle block {index}: HG-LZ4 decompression failed: {ex.Message}", ex);
                        }
                        if (written != expected)
                        {
                            throw new EndfieldBundleFormatException(
                                $"Endfield bundle block {index} decompressed to {written} bytes, expected {expected}.");
                        }
                        output.Write(decompressed, 0, expected);
                    }
                    else if (block.Tag == TagExtended)
                    {
                        if (decoder == null)
                        {
                            throw new EndfieldBundleFormatException(
                                $"Endfield bundle block {index} uses unsupported extended tag 0x780c (field 0x{block.ExtendedField:x8}). " +
                                "No extended block decoder is installed; supply EndfieldDecodeOptions.ExtendedBlockDecoder to decode it.");
                        }
                        byte[] transformed;
                        try
                        {
                            transformed = decoder(block.ExtendedField, new ReadOnlyMemory<byte>(compressed, 0, stored));
                        }
                        catch (Exception ex)
                        {
                            throw new EndfieldBundleFormatException(
                                $"Endfield bundle block {index}: extended block decoder failed for field 0x{block.ExtendedField:x8}: {ex.Message}", ex);
                        }
                        if (transformed == null)
                        {
                            throw new EndfieldBundleFormatException(
                                $"Endfield bundle block {index}: extended block decoder returned null for field 0x{block.ExtendedField:x8}.");
                        }
                        byte[] plain;
                        try
                        {
                            plain = EndfieldLz4.DecompressHg(transformed, expected);
                        }
                        catch (EndfieldBundleFormatException ex)
                        {
                            throw new EndfieldBundleFormatException(
                                $"Endfield bundle block {index} (extended field 0x{block.ExtendedField:x8}): {ex.Message}", ex);
                        }
                        output.Write(plain, 0, expected);
                    }
                    else
                    {
                        throw new EndfieldBundleFormatException($"Endfield bundle block {index} has unsupported tag 0x{block.Tag:x4}.");
                    }
                }
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(compressed, true);
                ArrayPool<byte>.Shared.Return(decompressed, true);
            }
        }

        /// <summary>Convenience wrapper for in-memory raw bundle bytes.</summary>
        public static EndfieldDecodedBundle Decode(byte[] rawFile, EndfieldDecodeOptions options = null)
        {
            if (rawFile == null) throw new ArgumentNullException(nameof(rawFile));
            using var source = new MemoryStream(rawFile, writable: false);
            if (!TryParse(source, out var bundle))
            {
                throw new EndfieldBundleFormatException("Data is not an Endfield raw bundle: header invariants do not match.");
            }
            if (bundle.TotalUncompressedSize > int.MaxValue)
            {
                throw new EndfieldBundleFormatException(
                    $"Endfield bundle expands to {bundle.TotalUncompressedSize} bytes, which exceeds the in-memory Decode limit; use DecodeTo with a stream.");
            }
            using var output = new MemoryStream((int)bundle.TotalUncompressedSize);
            DecodeTo(source, bundle, output, options);
            return new EndfieldDecodedBundle(bundle, output.ToArray());
        }

        /// <summary>
        /// Extracts the Unity revision from the first CAB-* node without assuming a
        /// particular engine version. Used to populate BundleFile.Header.
        /// </summary>
        public static bool TryReadUnityRevision(Stream decodedBlocks, EndfieldRawBundle bundle, out string revision)
        {
            if (decodedBlocks == null) throw new ArgumentNullException(nameof(decodedBlocks));
            if (bundle == null) throw new ArgumentNullException(nameof(bundle));
            revision = null;
            if (!decodedBlocks.CanRead || !decodedBlocks.CanSeek)
            {
                return false;
            }

            long saved = decodedBlocks.Position;
            try
            {
                var header = new byte[64];
                foreach (var node in bundle.Nodes)
                {
                    if (node.Size < header.Length || !node.Path.StartsWith("CAB-", StringComparison.Ordinal))
                    {
                        continue;
                    }
                    decodedBlocks.Position = node.Offset;
                    int total = 0;
                    while (total < header.Length)
                    {
                        int read = decodedBlocks.Read(header, total, header.Length - total);
                        if (read <= 0)
                        {
                            break;
                        }
                        total += read;
                    }
                    if (total < header.Length)
                    {
                        continue;
                    }
                    int end = Array.IndexOf(header, (byte)0, 48);
                    if (end < 48)
                    {
                        continue;
                    }
                    string candidate = Encoding.ASCII.GetString(header, 48, end - 48);
                    if (UnityVersionPattern.IsMatch(candidate))
                    {
                        revision = candidate;
                        return true;
                    }
                }
                return false;
            }
            finally
            {
                decodedBlocks.Position = saved;
            }
        }
    }
}
