using NerdLauncher.Core;
using NerdLauncher.Core.Game;
using Xunit;
using Xunit.Abstractions;

namespace NerdLauncher.Core.Tests;

/// <summary>
/// Teste de integração com a rede (Mojang/Fabric). Só roda com NERD_NETWORK_TESTS=1 para não depender de
/// internet em todo build. Baixa de verdade o Vanilla 1.21.1 + Fabric, o Java oficial Linux e monta o comando.
/// </summary>
public class NetworkTests(ITestOutputHelper output)
{
    static bool Enabled => Environment.GetEnvironmentVariable("NERD_NETWORK_TESTS") == "1";

    [Fact]
    public async Task PreparaVanillaEFabric()
    {
        if (!Enabled) { output.WriteLine("Ignorado (defina NERD_NETWORK_TESTS=1)."); return; }
        var home = Environment.GetEnvironmentVariable("NERD_LAUNCHER_HOME") ?? Path.Combine(Path.GetTempPath(), "nerd-net-" + Guid.NewGuid().ToString("N"));
        var launcher = new Launcher(Path.Combine(home, "data"), Path.Combine(home, "config"));
        foreach (var (loader, version) in new[] { ((string?)null, (string?)null), ("fabric", (await LoaderProfiles.Versions("fabric", "1.21.1"))[0]) })
        {
            var plan = await launcher.Installer.Prepare(new LaunchRequest { Nickname = "NerdTest", GameVersion = "1.21.1", Loader = loader, LoaderVersion = version, InstanceId = new string('b', 32) }, output.WriteLine);
            Assert.Equal(21, plan.JavaMajor);
            Assert.True(File.Exists(plan.Java));
            Assert.Equal(21, JavaRuntime.JavaMajor(plan.Java));
            Assert.Contains(":", plan.Classpath);
            Assert.DoesNotContain(";", plan.Classpath);
            foreach (var jar in plan.Classpath.Split(':')) Assert.True(File.Exists(jar), jar);
            Assert.Contains(plan.Classpath.Split(':'), p => p.Contains("natives-linux"));
            Assert.DoesNotContain(plan.Classpath.Split(':'), p => p.Contains("natives-windows") || p.Contains("arm64"));
            output.WriteLine(plan.Display());
        }
    }
}
