using Balancer.Core.Rules;

namespace Balancer.Core.Tests.Rules;

public class BlockedProgramsTests
{
    [Theory]
    [InlineData(@"C:\Games\Minecraft\Minecraft.exe", ProgramProblem.None)]
    [InlineData(@"C:\Windows Games\Solitaire.exe", ProgramProblem.None)]
    [InlineData(@"C:\Windows\explorer.exe", ProgramProblem.Windows)]
    [InlineData(@"c:\WINDOWS\System32\notepad.exe", ProgramProblem.Windows)]
    [InlineData(@"C:\Games\..\Windows\explorer.exe", ProgramProblem.Windows)]
    [InlineData(@"D:\Apps\Balancer\balancer.exe", ProgramProblem.Balancer)]
    [InlineData(@"D:\Apps\Balancer\agent\Balancer.Agent.exe", ProgramProblem.Balancer)]
    [InlineData(@"C:\Program Files (x86)\Steam\steam.exe", ProgramProblem.Steam)]
    public void Balancer_steam_and_windows_cannot_be_added(string path, ProgramProblem problem)
    {
        Assert.Equal(problem, BlockedPrograms.Check(path, @"C:\Windows"));
        Assert.Equal(problem, BlockedPrograms.Check(path, @"C:\Windows\"));
    }
}
