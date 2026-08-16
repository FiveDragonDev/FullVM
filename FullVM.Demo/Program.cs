using FullVM.Core;
using FullVM.Core.VM;

namespace FullVM.Demo
{
    internal sealed class Program
    {
        private static unsafe void Main(string[] args)
        {
            const int initialDP = 0x40;
            const int initialSP = 0x80;
            const int initialCSP = 0xA0;
            const int initialIP = 0xC0;

            using CancellationTokenSource cts = new();
            Task.Factory.StartNew(() => { while (true) { if (Console.KeyAvailable && Console.ReadKey(true).Key == ConsoleKey.Escape) cts.Cancel(); } });

            using ByteMemory memory = new(0x200);
            using VMState state = new(memory, initialSP, initialCSP, initialIP);

            var printByte = state.RegisterSystemCall(&PrintByteCall);
            var printChar = state.RegisterSystemCall(&PrintCharCall);
            var printString = state.RegisterSystemCall(&PrintStrCall);

            var dp = initialDP;

            ReadOnlySpan<byte> text = Console.OutputEncoding.GetBytes("Hello, World!\n\0");
            memory.WriteSpan(dp, text);
            dp += text.Length;

            ReadOnlySpan<byte> program = [
                (byte)OpCode.Push, initialDP, 0, 0,
                (byte)OpCode.SysCall, (byte)printString, (byte)(printString >> 8), 0,

                (byte)OpCode.Halt, 0, 0, 0,
            ];

            memory.WriteSpan(initialIP, program);

            Console.WriteLine("Program:");
            for (int i = 0; i < program.Length; i += 4)
            {
                var buffer = program.Slice(i, 4);
                Console.WriteLine($"{(OpCode)buffer[0]} {buffer[1]:x2}, {buffer[2]:x2} {buffer[2]:x2}");
            }
            Console.WriteLine();

            try
            {
                VM vm = new(state);

                Console.WriteLine("Execution output:");
                vm.Execute(cts.Token);

                Console.WriteLine($"\nMemory dump:\nDP Start = 0x{initialDP:x}\nSP Start = 0x{initialSP:x}\nCSP Start = 0x{initialCSP:x}\nIP Start = 0x{initialIP:x}\n\n{memory}");
            }
            finally
            {
                InstructionsHandler.Free();
            }
        }

        private static unsafe void PrintByteCall(VMState s) => Console.Write(s.Memory.GetRawPointer()[--s.SP]);
        private static unsafe void PrintCharCall(VMState s) => Console.Write((char)s.Memory.GetRawPointer()[--s.SP]);
        private static unsafe void PrintStrCall(VMState s)
        {
            byte* memPtr = s.Memory.GetRawPointer();
            byte addr = memPtr[--s.SP];
            var output = Console.OpenStandardOutput();

            while (true)
            {
                byte c = *(memPtr + addr++);
                if (c == 0) break;
                output.WriteByte(c);
            }
        }
    }
}
