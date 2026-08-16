using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace FullVM.Core.VM
{
    public static unsafe class InstructionsHandler
    {
        private static delegate* managed<VMState, in byte, in byte, in byte, void>* _handlers;

        static InstructionsHandler()
        {
            _handlers = (delegate* managed<VMState, in byte, in byte, in byte, void>*)NativeMemory.Alloc(256 * (nuint)nuint.Size);

            delegate* managed<VMState, in byte, in byte, in byte, void> invalid = &InvalidOpCode;
            for (int i = 0; i < 256; i++) _handlers[i] = invalid;

            _handlers[(int)OpCode.Nop] = &Nop;
            _handlers[(int)OpCode.Halt] = &Halt;

            _handlers[(int)OpCode.PushInd] = &PushInd;
            _handlers[(int)OpCode.Push] = &Push;
            _handlers[(int)OpCode.Pop] = &Pop;
            _handlers[(int)OpCode.Peek] = &Peek;
            _handlers[(int)OpCode.Dup] = &Dup;
            _handlers[(int)OpCode.Over] = &Over;
            _handlers[(int)OpCode.Rot] = &Rot;

            // _handlers[(int)OpCode.Set] = &Set;
            _handlers[(int)OpCode.Move] = &Move;

            _handlers[(int)OpCode.Store] = &Store;
            _handlers[(int)OpCode.Load] = &Load;

            _handlers[(int)OpCode.Jump] = &Jump;

            _handlers[(int)OpCode.Call] = &Call;
            _handlers[(int)OpCode.CallInd] = &CallInd;
            _handlers[(int)OpCode.Ret] = &Ret;

            _handlers[(int)OpCode.SysCall] = &SysCall;
        }

        /// <summary>
        /// Releases the unmanaged buffer that stores the VM instruction handler function pointers.
        /// </summary>
        public static void Free()
        {
            if (_handlers == null) return;

            NativeMemory.Free(_handlers);
            _handlers = null;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)] public static delegate* managed<VMState, in byte, in byte, in byte, void>* GetHandlersPtr() => _handlers;

        [MethodImpl(MethodImplOptions.AggressiveInlining)] private static void InvalidOpCode(VMState s, in byte __, in byte ___, in byte ____) => s.Halt();

        [MethodImpl(MethodImplOptions.AggressiveInlining)] private static void Nop(VMState _, in byte __, in byte ___, in byte ____) { }
        [MethodImpl(MethodImplOptions.AggressiveInlining)] private static void Halt(VMState s, in byte __, in byte ___, in byte ____) => s.Halt();

        [MethodImpl(MethodImplOptions.AggressiveInlining)] private static void PushInd(VMState s, in byte a, in byte b, in byte ____) => s.Memory.WriteByte(s.SP++, s.Memory.ReadByte(U16(a, b)));
        [MethodImpl(MethodImplOptions.AggressiveInlining)] private static void Push(VMState s, in byte a, in byte ___, in byte ____) => s.Memory.WriteByte(s.SP++, a);
        [MethodImpl(MethodImplOptions.AggressiveInlining)] private static void Pop(VMState s, in byte a, in byte b, in byte ____) => s.Memory.WriteByte(U16(a, b), s.Memory.ReadByte(--s.SP));
        [MethodImpl(MethodImplOptions.AggressiveInlining)] private static void Peek(VMState s, in byte a, in byte b, in byte ____) => s.Memory.WriteByte(U16(a, b), s.Memory.ReadByte(s.SP - 1));
        [MethodImpl(MethodImplOptions.AggressiveInlining)] private static void Dup(VMState s, in byte __, in byte ___, in byte ____) => s.Memory.WriteByte(s.SP, s.Memory.ReadByte(s.SP++ - 1));
        [MethodImpl(MethodImplOptions.AggressiveInlining)] private static void Over(VMState s, in byte __, in byte ___, in byte ____) => s.Memory.WriteByte(s.SP, s.Memory.ReadByte(s.SP++ - 2));
        [SkipLocalsInit, MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void Rot(VMState s, in byte __, in byte ___, in byte ____)
        {
            var temp = s.Memory.ReadByte(s.SP - 3);
            s.Memory.WriteByte(s.SP - 3, s.Memory.ReadByte(s.SP - 2));
            s.Memory.WriteByte(s.SP - 2, s.Memory.ReadByte(s.SP - 1));
            s.Memory.WriteByte(s.SP - 1, temp);
        }

        // [MethodImpl(MethodImplOptions.AggressiveInlining)] private static void Set(VMState s, in byte a, in byte b, in byte ____) => s.Memory.WriteByte(a, b);
        [MethodImpl(MethodImplOptions.AggressiveInlining)] private static void Move(VMState s, in byte a, in byte b, in byte ____) => s.Memory.WriteByte(a, s.Memory.ReadByte(b));

        [MethodImpl(MethodImplOptions.AggressiveInlining)] private static void Store(VMState s, in byte a, in byte b, in byte ____) => s.Memory.WriteByte(s.Memory.ReadByte(b), s.Memory.ReadByte(a));
        [MethodImpl(MethodImplOptions.AggressiveInlining)] private static void Load(VMState s, in byte a, in byte b, in byte ____) => s.Memory.WriteByte(a, s.Memory.ReadByte(s.Memory.ReadByte(b)));

        [MethodImpl(MethodImplOptions.AggressiveInlining)] private static void Jump(VMState s, in byte a, in byte b, in byte ____) => s.IP = U16(a, b);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void Call(VMState s, in byte a, in byte b, in byte ____)
        {
            s.Memory.WriteType(s.CSP, s.IP);
            s.CSP += 4;
            s.IP = U16(a, b);
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void CallInd(VMState s, in byte a, in byte b, in byte ____)
        {
            s.Memory.WriteType(s.CSP, s.IP);
            s.CSP += 4;
            s.IP = s.Memory.ReadByte(U16(a, b));
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void Ret(VMState s, in byte a, in byte b, in byte ____)
        {
            s.CSP -= 4;
            s.IP = s.Memory.ReadType<int>(s.CSP);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)] private static void SysCall(VMState s, in byte a, in byte b, in byte ____) => s.SysCall(U16(a, b));

        private static ushort U16(byte lower, byte upper) => (ushort)(lower | (upper << 8));
    }
}
