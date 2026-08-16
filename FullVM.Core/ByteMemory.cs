using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace FullVM.Core
{
    /// <summary>
    /// Represents a block of unmanaged byte-addressable memory allocated from the native heap.
    /// </summary>
    public sealed unsafe class ByteMemory : IDisposable
    {
        /// <summary>
        /// Gets the size, in bytes, of the allocated memory block.
        /// </summary>
        public int Size { get; }

        private byte* _ptr;

        /// <summary>
        /// Allocates a new zero-initialized native memory buffer of the given <paramref name="size"/>.
        /// </summary>
        /// <param name="size">The number of bytes to allocate. Must be greater than zero.</param>
        /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="size"/> is zero or negative.</exception>
        public ByteMemory(int size)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(size, nameof(size));
            Size = size;
            _ptr = (byte*)NativeMemory.AllocZeroed((nuint)Size);
        }
        ~ByteMemory() => Dispose(false);

        /// <summary>
        /// Fills the entire buffer with the specified <paramref name="value"/>.
        /// </summary>
        /// <param name="value">Byte value to fill the buffer with.</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)] public void Clear(byte value) => NativeMemory.Fill(_ptr, (nuint)Size, value);

        /// <summary>
        /// Writes a single byte to the memory at the specified <paramref name="addr"/>.
        /// </summary>
        /// <param name="addr">Byte offset within the buffer.</param>
        /// <param name="value">Value to write.</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)] public void WriteByte(int addr, byte value) => _ptr[addr] = value;

        /// <summary>
        /// Reads a single byte from the memory at the specified <paramref name="addr"/>.
        /// </summary>
        /// <param name="addr">Byte offset within the buffer.</param>
        /// <returns>The byte at the given address.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)] public byte ReadByte(int addr) => _ptr[addr];

        /// <summary>
        /// Writes a value of unmanaged type <typeparamref name="T"/> into the buffer at <paramref name="addr"/>.
        /// </summary>
        /// <typeparam name="T">An unmanaged value type to write.</typeparam>
        /// <param name="addr">Byte offset within the buffer where the value will be written.</param>
        /// <param name="value">The value to write.</param>
        public void WriteType<T>(int addr, in T value) where T : unmanaged => MemoryMarshal.Write(AsSpan(addr), value);

        /// <summary>
        /// Reads a value of unmanaged type <typeparamref name="T"/> from the buffer at <paramref name="addr"/>.
        /// </summary>
        /// <typeparam name="T">An unmanaged value type to read.</typeparam>
        /// <param name="addr">Byte offset within the buffer to read from.</param>
        /// <returns>The value read from memory.</returns>
        public T ReadType<T>(int addr) where T : unmanaged => MemoryMarshal.Read<T>(AsSpan(addr));

        /// <summary>
        /// Copies the contents of <paramref name="value"/> into the buffer starting at <paramref name="addr"/>.
        /// </summary>
        /// <param name="addr">Byte offset within the buffer to start writing.</param>
        /// <param name="value">Source data to copy.</param>
        public void WriteSpan(int addr, ReadOnlySpan<byte> value) => value.CopyTo(AsSpan(addr));

        /// <summary>
        /// Copies bytes from the buffer into the provided <paramref name="value"/> span starting at <paramref name="addr"/>.
        /// </summary>
        /// <param name="addr">Byte offset within the buffer to start reading.</param>
        /// <param name="value">Destination span that will receive the data.</param>
        public void ReadSpan(int addr, Span<byte> value) => AsSpan(addr).CopyTo(value);

        /// <summary>
        /// Returns a <see cref="Span{Byte}"/> representing the entire buffer.
        /// </summary>
        /// <returns>A span over the native buffer. The span's memory is valid only while this instance is alive and not disposed.</returns>
        public Span<byte> AsSpan() => AsSpan(0, Size);

        /// <summary>
        /// Returns a <see cref="Span{Byte}"/> starting at <paramref name="start"/> and continuing to the end of the buffer.
        /// </summary>
        /// <param name="start">Starting byte offset within the buffer.</param>
        /// <returns>A span covering bytes [<paramref name="start"/>, <see cref="Size"/>)</returns>
        public Span<byte> AsSpan(int start) => AsSpan(start, Size - start);

        /// <summary>
        /// Returns a <see cref="Span{Byte}"/> starting at <paramref name="start"/> with the specified <paramref name="length"/>.
        /// </summary>
        /// <param name="start">Starting byte offset within the buffer.</param>
        /// <param name="length">Number of bytes in the returned span.</param>
        /// <returns>A span covering the requested range.</returns>
        public Span<byte> AsSpan(int start, int length) => new(_ptr + start, length);

        /// <summary>
        /// Returns the raw native pointer to the start of the buffer.
        /// </summary>
        /// <returns>A <c>byte*</c> pointer to the native memory. Do not use this pointer after the instance is disposed.</returns>
        public byte* GetRawPointer() => _ptr;

        /// <summary>
        /// Creates a new <see cref="ByteMemory"/> instance with a copy of this buffer's contents.
        /// </summary>
        /// <returns>A newly allocated <see cref="ByteMemory"/> containing the same bytes.</returns>
        public ByteMemory Clone()
        {
            ByteMemory clone = new(Size);
            AsSpan().CopyTo(clone.AsSpan());
            return clone;
        }

        /// <summary>
        /// Returns a formatted hex dump of the buffer.
        /// </summary>
        /// <returns>
        /// A string that represents the buffer as rows of up to 16 bytes. Each row is prefixed with
        /// a hex row index and the bytes are rendered as two-digit lowercase hex. The first line contains
        /// column indices (0..F) for byte positions within the row.
        /// </returns>
        public override string ToString()
        {
            var span = AsSpan();
            int size = Size;
            if (size == 0) return string.Empty;

            int lines = (size + 15) >> 4;
            int maxIndex = lines - 1;
            int width = maxIndex.ToString("X").Length;

            string nl = Environment.NewLine;
            int nlLen = nl.Length;
            ReadOnlySpan<char> fmt = "0123456789abcdef";

            int headerLen = width + 49;

            int totalLen = headerLen + nlLen;

            for (int i = 0; i < lines; i++)
            {
                int offset = i << 4;
                int remaining = Math.Min(16, size - offset);

                int lineLen = width + 2 + (remaining << 2) + (remaining - 1);
                totalLen += lineLen;
                if (i < lines - 1) totalLen += nlLen * 2;
            }

            char[] buffer = new char[totalLen];
            int pos = 0;

            for (int i = 0; i < width + 2; i++) buffer[pos++] = ' ';
            buffer[pos++] = ' ';

            for (int col = 0; col < 16; col++)
            {
                if (col > 0)
                {
                    buffer[pos++] = ' ';
                    buffer[pos++] = ' ';
                }

                char hex = (char)(col < 10 ? '0' + col : 'A' + col - 10);
                buffer[pos++] = 'C';
                buffer[pos++] = hex;
            }

            for (int i = 0; i < nlLen; i++) buffer[pos++] = nl[i];

            for (int line = 0; line < lines; line++)
            {
                int offset = line << 4;
                int remaining = Math.Min(16, size - offset);

                int temp = line;
                buffer[pos++] = 'L';
                for (int j = width - 1; j >= 0; j--)
                {
                    int digit = temp & 0xF;
                    buffer[pos + j] = (char)(digit < 10 ? '0' + digit : 'A' + digit - 10);
                    temp >>= 4;
                }
                pos += width;
                buffer[pos++] = '.';
                buffer[pos++] = ' ';

                int idx = offset;
                if (remaining > 0)
                {
                    byte value = span[idx++];
                    buffer[pos++] = fmt[value >> 4];
                    buffer[pos++] = fmt[value & 0xF];
                    for (int i = 1; i < remaining; i++)
                    {
                        buffer[pos++] = ' ';
                        buffer[pos++] = ' ';
                        value = span[idx++];
                        buffer[pos++] = fmt[value >> 4];
                        buffer[pos++] = fmt[value & 0xF];
                    }
                }

                if (line < lines - 1) for (int i = 0; i < nlLen; i++) buffer[pos++] = nl[i];
            }

            return new string(buffer, 0, pos);
        }

        /// <summary>
        /// Releases the native memory held by this instance.
        /// </summary>
        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        private void Dispose(bool _)
        {
            if (_ptr == null) return;

            NativeMemory.Free(_ptr);
            _ptr = null;
        }
    }
}
