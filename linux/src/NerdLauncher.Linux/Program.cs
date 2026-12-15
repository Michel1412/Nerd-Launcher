using Avalonia;
using NerdLauncher.Core;
using NerdLauncher.Core.Game;
using NerdLauncher.Core.Platform;

namespace NerdLauncher.Linux;

public static class Program
{
    public static Launcher? Core;
    public static SingleInstanceLock? Lock;

    [STAThread]
    public static int Main(string[] args)
    {
        if (args.Contains("--version")) { Console.WriteLine("Nerd Launcher " + ProductInfo.Version); return 0; }
        if (args.Contains("--self-test")) return SelfTest.Run(Console.WriteLine) == 0 ? 0 : 1;
        if (args.Contains("--paths")) { Console.WriteLine("Dados:  " + LinuxPaths.DataRoot); Console.WriteLine("Config: " + LinuxPaths.ConfigRoot); return 0; }
        if (args.Length > 0 && args[0] == "--prepare") return Cli.Prepare(args).GetAwaiter().GetResult();
        if (args.Contains("--help") || args.Contains("-h")) { Cli.Help(); return 0; }

        Core = new Launcher();
        Lock = SingleInstanceLock.TryAcquire(Core.Root);
        var app = BuildAvaloniaApp();
        return app.StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>().UsePlatformDetect().WithInterFont().LogToTrace();
}

/// <summary>Modo texto: útil para testes em Docker/CI local e diagnóstico no Ubuntu.</summary>
static class Cli
{
    public static void Help()
    {
        Console.WriteLine("""
            Nerd Launcher (Linux) — uso:
              nerd-launcher                      abre a interface
              nerd-launcher --self-test          roda os autotestes offline
              nerd-launcher --paths              mostra as pastas de dados/configuração
              nerd-launcher --prepare <versão> [--loader fabric|quilt] [--loader-version X] [--nick Nome] [--memory 4096] [--launch]
                                                 baixa/verifica tudo e mostra o comando de lançamento (token mascarado);
                                                 com --launch, inicia o jogo em modo offline
            """);
    }

    static string? Opt(string[] a, string name) { int i = Array.IndexOf(a, name); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }

    public static async Task<int> Prepare(string[] a)
    {
        try
        {
            var version = a.Length > 1 && !a[1].StartsWith("--") ? a[1] : ProductInfo.DefaultGameVersion;
            var loader = Opt(a, "--loader");
            var loaderVersion = Opt(a, "--loader-version");
            if (loader != null && loaderVersion == null) loaderVersion = (await LoaderProfiles.Versions(loader, version))[0];
            var core = new Launcher();
            var plan = await core.Installer.Prepare(new LaunchRequest
            {
                Nickname = Opt(a, "--nick") ?? "NerdPlayer", GameVersion = version, Loader = loader, LoaderVersion = loaderVersion,
                Memory = int.Parse(Opt(a, "--memory") ?? "4096"), InstanceId = Opt(a, "--instance") ?? "c11c11c11c11c11c11c11c11c11c11c1"
            }, m => Console.WriteLine("[preparo] " + m));
            Console.WriteLine("[java] " + plan.Java + " (Java " + plan.JavaMajor + ")");
            Console.WriteLine("[classpath] " + plan.Classpath.Split(':').Length + " entradas, separador ':'");
            Console.WriteLine("[comando] " + plan.Display());
            if (!a.Contains("--launch")) return 0;
            var process = Launcher.Start(plan, line => Console.WriteLine("[jogo] " + line));
            await process.WaitForExitAsync();
            Console.WriteLine("[jogo] encerrado com código " + process.ExitCode);
            return process.ExitCode;
        }
        catch (Exception ex) { Console.Error.WriteLine("Erro: " + ex.Message); return 2; }
    }
}
