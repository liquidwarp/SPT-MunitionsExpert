using System.Reflection.PortableExecutable;
using NUnit.Framework;

namespace Liquidwarp.MunitionsExpert.Tests;

// Read the installed EFT 1.3.5.1.48982 x64 instructions as data. Verify their
// operation before using the operand so a changed layout cannot give a false pass.
[SetCulture("en-US")]
public sealed class GameCalculationTests
{
    private PEReader _game = null!; // Opened once before NUnit runs the fixture.

    [OneTimeSetUp]
    public void OpenGameAssembly()
    {
        var install = AppContext.GetData("SPTPath") as string ?? throw new InvalidOperationException("Missing SPTPath.");
        _game = new PEReader(File.OpenRead(Path.Combine(install, "GameAssembly.dll")));
    }

    [OneTimeTearDown]
    public void CloseGameAssembly() => _game?.Dispose();

    [Test]
    public void LooseRoundUsesTheTemplateQualityListDirectly()
    {
        const string review = "Review Ammo..ctor, GetCachedReadonlyQualities and Item.Attributes on this client.";
        const int constructor = 0x1098660;
        const int call = constructor + 0x29;
        var code = _game.GetSectionData(constructor).GetReader(0, 0x39);
        code.Offset = 0x14;
        // Save template in rdi and this in rbx, then call template.GetCachedReadonlyQualities().
        Assert.That(Convert.ToHexString(code.ReadBytes(6)), Is.EqualTo("498BF8488BD9"), review);
        code.Offset = 0x26;
        Assert.That(Convert.ToHexString(code.ReadBytes(4)), Is.EqualTo("488BCFE8"), review);
        Assert.That(call + 5 + code.ReadInt32(), Is.EqualTo(0x10963B0), review);
        // The write barrier check leaves rax untouched. Store the returned list at this + 0x70.
        Assert.That(code.ReadUInt16(), Is.EqualTo(0x3D83), review);
        code.ReadInt32();
        Assert.That(Convert.ToHexString(code.ReadBytes(5)), Is.EqualTo("0048894370"), review);
    }

    [Test]
    public void FragmentReadoutFormatsTheInstalledExplosionCap()
    {
        const string review = "Review the count clamp in ExplosionSharedMethods.Explosion in the selected GameAssembly.dll.";
        var code = _game.GetSectionData(0x8575E5).GetReader(0, 12);
        // mov edi,eax (requested count); mov eax,cap; cmp edi,eax; cmovg edi,eax
        Assert.That(Convert.ToHexString(code.ReadBytes(3)), Is.EqualTo("8BF8B8"), review);
        int cap = code.ReadInt32();
        Assert.That(Convert.ToHexString(code.ReadBytes(5)), Is.EqualTo("3BF80F4FF8"), review);
        Assert.That(cap, Is.Positive, review);
        Assert.That(Tooltips.FragmentsCount(cap), Does.Contain($"at most {cap} fragments"));

        foreach (int requested in new[] { cap - 1, cap, checked(cap + 1) })
        {
            int fired = Math.Min(requested, cap);
            string expected = requested == fired ? fired.ToString() : $"{fired} ({requested})";
            Assert.That(AmmoStats.FragmentCount(requested, cap), Is.EqualTo(expected), $"Template count {requested}");
        }
    }

    [Test]
    public void ArmorDamagePercentRepresentsThePortionUsedByTheGame()
    {
        const string review = "Review AmmoTemplate.get_ArmorDamagePortion in the selected GameAssembly.dll.";
        const int getter = 0x1096160;
        var code = _game.GetSectionData(getter).GetReader(0, 20);
        // Read ArmorDamage, convert the integer to float, then divide by the RIP-relative constant.
        Assert.That(Convert.ToHexString(code.ReadBytes(15)), Is.EqualTo("660F6E81C80100000F5BC0F30F5E05"), review);
        int divisorRva = checked(getter + 19 + code.ReadInt32());
        Assert.That(code.ReadByte(), Is.EqualTo(0xC3), review);
        float divisor = _game.GetSectionData(divisorRva).GetReader().ReadSingle();
        foreach (int templateValue in new[] { 0, 1, 37, 100, 125 })
        {
            float portion = templateValue / divisor;
            Assert.That(AmmoStats.ArmorDamage(templateValue), Is.EqualTo($"{portion * 100f:0.######}%"));
        }
    }
}
