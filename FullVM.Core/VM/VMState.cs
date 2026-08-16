using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace FullVM.Core.VM
{
    /// <summary>
    /// Represents the runtime state of the virtual machine.
    /// Holds a reference to the VM's linear <see cref="ByteMemory"/>, and exposes the
    /// instruction pointer (IP) and stack pointer (SP) as direct, unsafe references into that memory.
    /// Also tracks whether a halt has been requested.
    /// </summary>
    public sealed unsafe class VMState : IDisposable
    {
        [Flags]
        public enum VMFlags : byte
        {
            None = 0,

            // arithmetics

            Halted = 1 << 4,
        }

        /// <summary>
        /// Offset (in bytes) within <see cref="Memory"/> where the 32-bit instruction pointer (IP) is stored.
        /// </summary>
        public const int IPPtr = 0;

        /// <summary>
        /// Offset (in bytes) within <see cref="Memory"/> where the 32-bit stack pointer (SP) is stored.
        /// </summary>
        public const int SPPtr = 4;

        /// <summary>
        /// Offset (in bytes) within <see cref="Memory"/> where the 8-bit flags is stored.
        /// </summary>
        public const int CSPPtr = 8;

        /// <summary>
        /// Offset (in bytes) within <see cref="Memory"/> where the 8-bit flags is stored.
        /// </summary>
        public const int FlagsPtr = 12;

        /// <summary>
        /// The backing linear memory for the VM. IP and SP are stored within this memory at fixed offsets.
        /// </summary>
        public ByteMemory Memory { get; }

        /// <summary>
        /// A by-reference accessor to the 32-bit instruction pointer stored at offset <see cref="IPPtr"/>.
        /// This is unsafe and returns a direct reference into <see cref="Memory"/>; consumers must ensure
        /// accesses remain within valid memory bounds.
        /// </summary>
        public ref int IP => ref Unsafe.AsRef<int>(Memory.GetRawPointer() + IPPtr);

        /// <summary>
        /// A by-reference accessor to the 32-bit call stack pointer stored at offset <see cref="CSPPtr"/>.
        /// This is unsafe and returns a direct reference into <see cref="Memory"/>; consumers must ensure
        /// accesses remain within valid memory bounds.
        /// </summary>
        public ref int CSP => ref Unsafe.AsRef<int>(Memory.GetRawPointer() + CSPPtr);

        /// <summary>
        /// A by-reference accessor to the 32-bit stack pointer stored at offset <see cref="SPPtr"/>.
        /// This is unsafe and returns a direct reference into <see cref="Memory"/>; consumers must ensure
        /// accesses remain within valid memory bounds.
        /// </summary>
        public ref int SP => ref Unsafe.AsRef<int>(Memory.GetRawPointer() + SPPtr);

        /// <summary>
        /// A by-reference accessor to the 8-bit flags stored at offset <see cref="FlagsPtr"/>.
        /// This is unsafe and returns a direct reference into <see cref="Memory"/>; consumers must ensure
        /// accesses remain within valid memory bounds.
        /// </summary>
        public ref VMFlags Flags => ref Unsafe.AsRef<VMFlags>(Memory.GetRawPointer() + FlagsPtr);

        /// <summary>
        /// True if a halt was requested via <see cref="Halt"/>; otherwise false.
        /// The setter is private — callers should use <see cref="Halt"/> to signal termination.
        /// </summary>
        public bool IsHaltRequested => (Flags & VMFlags.Halted) != 0;

        private delegate* managed<VMState, void>* _sysCalls;
        private ushort _sysCallsCount;
        private int _sysCallsCapacity = 8;

        /// <summary>
        /// Initializes a new instance of <see cref="VMState"/>.
        /// Validates that the provided <paramref name="memory"/> is large enough and that the initial
        /// pointer values fall within acceptable ranges.
        /// </summary>
        /// <param name="memory">The backing <see cref="ByteMemory"/> for the VM. Must be at least 8 bytes.</param>
        /// <param name="initialSP">Initial stack pointer value. Must be > 0 and &lt;= <paramref name="memory"/>.Size.</param>
        /// <param name="initialIP">Initial instruction pointer value. Must be > 0 and &lt;= <paramref name="memory"/>.Size - 4.</param>
        /// <exception cref="ArgumentOutOfRangeException">
        /// Thrown when <paramref name="memory"/>.Size is less than 8, or when either pointer is out of the permitted range.
        /// </exception>
        public VMState(ByteMemory memory, int initialSP, int initialCSP, int initialIP)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(memory.Size, 13);

            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(initialSP);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(initialSP, memory.Size);

            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(initialCSP);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(initialCSP, memory.Size);

            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(initialIP);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(initialIP, memory.Size - 4);

            Memory = memory;
            SP = initialSP;
            CSP = initialCSP;
            IP = initialIP;
            Flags = VMFlags.None;

            _sysCalls = (delegate* managed<VMState, void>*)NativeMemory.AllocZeroed((nuint)(_sysCallsCapacity * nuint.Size));
            delegate* managed<VMState, void> invalid = &InvalidSysCall;
            for (int i = 0; i < _sysCallsCapacity; i++) _sysCalls[i] = invalid;
        }
        ~VMState() => Dispose(false);

        /// <summary>
        /// Requests the VM to halt by setting <see cref="IsHaltRequested"/> to <c>true</c>.
        /// Marked for aggressive inlining for performance-sensitive call sites.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)] public void Halt() => Flags = VMFlags.Halted;
        [MethodImpl(MethodImplOptions.AggressiveInlining)] public void SysCall(ushort id) => _sysCalls[id](this);

        public ushort RegisterSystemCall(delegate* managed<VMState, void> function)
        {
            EnsureSysCallsCapacity();
            _sysCalls[_sysCallsCount] = function;
            return _sysCallsCount++;
        }

        private void EnsureSysCallsCapacity()
        {
            if (_sysCallsCount < _sysCallsCapacity) return;

            nuint byteCount = (nuint)(_sysCallsCapacity * nuint.Size);
            var @new = (delegate* managed<VMState, void>*)NativeMemory.Alloc(byteCount * 2);
            NativeMemory.Copy(_sysCalls, @new, byteCount);
            NativeMemory.Free(_sysCalls);
            _sysCalls = @new;
            _sysCallsCapacity *= 2;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)] private static void InvalidSysCall(VMState s) => s.Halt();

        public void Dispose()
        {
            Dispose(disposing: true);
            GC.SuppressFinalize(this);
        }

        private void Dispose(bool disposing)
        {
            if (_sysCalls == null) return;

            NativeMemory.Free(_sysCalls);
            _sysCalls = null;
        }
    }
}
