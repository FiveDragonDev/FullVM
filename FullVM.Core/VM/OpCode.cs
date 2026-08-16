namespace FullVM.Core.VM
{
    /// <summary>
    /// Operation codes supported by the VM. Backed by <see cref="byte"/>.
    /// Each opcode defines how the operand bytes (A, B, C) are interpreted.
    /// </summary>
    public enum OpCode : byte
    {
        Halt = 0, // halt execution
        Nop, // no operation

        PushInd, // push *u16(a, b)
        Push, // push a
        Pop, // *u16(a, b) = pop
        Peek, // *u16(a, b) = peek
        Dup, // a -> a a
        Over, // a b -> a b a
        Rot, // a b c -> b c a

        Move, // *a = *b

        Store, // **b = *a
        Load, // *a = **b

        Jump, // ip = u16(a, b)

        Call, // push ip to call stack, ip = u16(a, b)
        CallInd, // push ip to call stack, ip = *u16(a, b)
        Ret, // ip = pop from call stack

        SysCall, // syscall id = u16(a, b)
    }
}
