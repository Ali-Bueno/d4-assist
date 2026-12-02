using System.Text;
using D4Memory.SceneRoute;

namespace D4Memory.Tests;

public class CodeSignaturesTests
{
    // A function that reports a missing RActor: mov rax, [rip+G]; mov rcx, [rax+0xB70]; ...; lea rdx, [rip+message].
    private const long GRva = 0x3665EF8;

    [Fact]
    public void The_container_offset_is_read_after_the_G_load_near_the_message()
    {
        var image = new byte[0x4000];
        int message = 0x3000;
        Encoding.ASCII.GetBytes("RActor with ID %d was not found!\0").CopyTo(image, message);
        var code = new byte[0x4000];
        int at = 0x100;
        Emit(code, ref at, [0x48, 0x8B, 0x05], (int)(GRva - (at + 7)));          // mov rax, [rip+G]
        Emit(code, ref at, [0x48, 0x8B, 0x88], 0xB70);                            // mov rcx, [rax+0xB70]
        at += 0x20;
        Emit(code, ref at, [0x48, 0x8D, 0x15], message - (at + 7));               // lea rdx, [rip+message]

        var found = CodeSignatures.ContainerOffsets(code, image, GRva);

        Assert.Equal([(0xB70L, 1)], found["RActors"]);
        Assert.Empty(found["Scenes"]);
    }

    [Fact]
    public void A_load_through_another_register_than_G_is_not_taken()
    {
        var image = new byte[0x4000];
        int message = 0x3000;
        Encoding.ASCII.GetBytes("RActor with ID %d was not found!\0").CopyTo(image, message);
        var code = new byte[0x4000];
        int at = 0x100;
        Emit(code, ref at, [0x48, 0x8B, 0x05], (int)(GRva - (at + 7)));          // mov rax, [rip+G]
        Emit(code, ref at, [0x48, 0x8B, 0x89], 0xB70);                            // mov rcx, [rcx+0xB70]: not G
        Emit(code, ref at, [0x48, 0x8D, 0x15], message - (at + 7));

        Assert.Empty(CodeSignatures.ContainerOffsets(code, image, GRva)["RActors"]);
    }

    private static void Emit(byte[] code, ref int at, byte[] opcode, int value)
    {
        opcode.CopyTo(code, at);
        BitConverter.GetBytes(value).CopyTo(code, at + opcode.Length);
        at += opcode.Length + 4;
    }
}
