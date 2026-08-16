using System.Runtime.CompilerServices;

namespace FullVM.Core.VM
{
    /// <summary>
    /// A lightweight, unmanaged-backed virtual machine dispatcher.
    /// </summary>
    public sealed unsafe class VM
    {
        /// <summary>
        /// Gets the <see cref="VMState"/> instance that this VM will operate on.
        /// </summary>
        public VMState State => _state;

        private VMState _state;

        /// <summary>
        /// Initializes a new instance of the <see cref="VM"/> class bound to the supplied state.
        /// </summary>
        /// <param name="state">The VM state (memory, registers, stack pointer, etc.) that the VM will operate on.</param>
        public VM(VMState state) => _state = state;

        /// <summary>
        /// Executes VM instructions from memory starting at the current instruction pointer.
        /// </summary>
        /// <param name="ct">
        /// A <see cref="CancellationToken"/> that can be used to cooperatively cancel execution.
        /// Execution also stops when the VM requests a halt via <see cref="VMState.Halt"/> (observed through
        /// <see cref="VMState.IsHaltRequested"/>).
        /// </param>
        [SkipLocalsInit, MethodImpl(MethodImplOptions.AggressiveOptimization)]
        public void Execute(CancellationToken ct)
        {
            var handlers = InstructionsHandler.GetHandlersPtr();
            var memoryPtr = _state.Memory.GetRawPointer();
            ref var ip = ref _state.IP;
            ref var state = ref _state;

            while (!state.IsHaltRequested && !ct.IsCancellationRequested)
            {
                Fetch(memoryPtr, ref ip, out var code, out var a, out var b, out var c);
                handlers[code](state, in a, in b, in c);
            }
        }

        [SkipLocalsInit, MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void Fetch(byte* memoryPtr, ref int ip, out byte code, out byte a, out byte b, out byte c)
        {
            var i = Unsafe.ReadUnaligned<uint>(memoryPtr + ip);
            ip += 4;
            code = (byte)i;
            a = (byte)(i >> 8);
            b = (byte)(i >> 16);
            c = (byte)(i >> 24);
        }
    }
}
