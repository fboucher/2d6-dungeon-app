using System.Reflection;
using System.Reflection.Emit;

namespace c5m._2d6Dungeon.UI.Tests;

public class AppVersionTests
{
    private static Assembly Host(string version, string? informationalVersion)
    {
        var name = new AssemblyName("Host") { Version = new Version(version) };
        var attributes = informationalVersion is null
            ? []
            : new[]
            {
                new CustomAttributeBuilder(
                    typeof(AssemblyInformationalVersionAttribute).GetConstructor([typeof(string)])!,
                    [informationalVersion]),
            };

        return AssemblyBuilder.DefineDynamicAssembly(name, AssemblyBuilderAccess.RunAndCollect, attributes);
    }

    [Theory]
    [InlineData("0.6.5+0123456789abcdef", "v0.6.5+01234")]
    [InlineData("0.6.5+abc", "v0.6.5+abc")]
    [InlineData("0.6.5 (build 42)", "v0.6.5 (build 42)")]
    public void The_version_shown_is_the_hosts_informational_version(string informational, string expected)
    {
        Assert.Equal(expected, AppVersion.From(Host("9.9.9.0", informational)));
    }

    [Fact]
    public void Without_an_informational_version_the_assembly_version_is_shown()
    {
        Assert.Equal("v1.2.3", AppVersion.From(Host("1.2.3.4", null)));
    }
}
