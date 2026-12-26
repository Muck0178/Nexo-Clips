namespace NexoClips;

// Packet-aligned blocks stay below the large object heap threshold.
// A snapshot copies only block references. Published bytes are immutable
// while Recorder has readers, even when the next frame is being appended.
internal sealed class VideoSegment
{
    internal const int BlockSize = 188 * 348;
    readonly List<byte[]> blocks = new();
    internal int Capacity => blocks.Count * BlockSize;
    internal int Length { get; private set; }
    internal long Sequence { get; private set; }

    internal void Reset(long sequence)
    {
        Sequence = sequence;
        // Keep only the capacity needed on the last pass through the ring.
        int used = (Length + BlockSize - 1) / BlockSize;
        if (used < blocks.Count) blocks.RemoveRange(used, blocks.Count - used);
        Length = 0;
    }

    internal void Write(ReadOnlySpan<byte> bytes)
    {
        while (!bytes.IsEmpty)
        {
            int index = Length / BlockSize, start = Length % BlockSize;
            if (index == blocks.Count) blocks.Add(GC.AllocateUninitializedArray<byte>(BlockSize));
            int size = Math.Min(BlockSize - start, bytes.Length);
            bytes[..size].CopyTo(blocks[index].AsSpan(start));
            Length += size;
            bytes = bytes[size..];
        }
    }

    internal int CopyTo(int offset, Span<byte> destination)
    {
        int count = Math.Min(Length - offset, destination.Length);
        for (int i = 0; i < count;)
        {
            int pos = (offset + i) % BlockSize;
            int n = Math.Min(BlockSize - pos, count - i);
            blocks[(offset+i) / BlockSize].AsSpan(pos, n).CopyTo(destination[i..]);
            i += n;
        }
        return count;
    }

    internal byte[] ToArray()
    {
        var result = GC.AllocateUninitializedArray<byte>(Length);
        CopyTo(0, result);
        return result;
    }

    internal readonly record struct Snapshot(byte[][] Blocks, int Size, int Frames)
    {
        internal async Task WriteTo(Stream destination, System.Threading.CancellationToken token = default)
        {
            int left = Size;
            foreach (var block in Blocks)
            {
                if (left <= 0) break;
                int count = Math.Min(left, BlockSize);
                await destination.WriteAsync(block.AsMemory(0, count), token);
                left -= count;
            }
        }
    }
    internal Snapshot Freeze(int size, int frames) => new(blocks.ToArray(), size, frames);
}
