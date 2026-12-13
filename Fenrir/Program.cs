using System.Diagnostics;
using System.Runtime.Versioning;
using System.Security.Principal;
using Fenrir.Core.App;
using Fenrir.Core.Configuration;
using Fenrir.Core.Services;
using Fenrir.Core.Skills;

[assembly: SupportedOSPlatform("windows")]

Console.OutputEncoding = System.Text.Encoding.UTF8;

ConfigLoadResult configResult = ConfigLoader.Load(args);
FenrirConfig config = configResult.Config;

foreach (string warning in configResult.Warnings)
    Console.WriteLine($"⚠️ {warning}");

var pythonScriptPath = Path.Combine(AppContext.BaseDirectory, "python_stt", "listen.py");

if (args.Contains("--diagnose", StringComparer.OrdinalIgnoreCase))
{
    string pythonExe = RecognitionService.ResolvePythonExecutable(config.Recognition);

    Console.WriteLine($"⚙️ Config: {configResult.Path}");
    Console.WriteLine(
        configResult.WasCreated
            ? "   создан со значениями по умолчанию"
            : "   активная конфигурация");
    Console.WriteLine($"📦 Exe: {Environment.ProcessPath}");
    Console.WriteLine($"📁 Base directory: {AppContext.BaseDirectory}");
    Console.WriteLine($"🐍 Python script: {pythonScriptPath}");
    Console.WriteLine($"📁 Script exists: {File.Exists(pythonScriptPath)}");
    Console.WriteLine($"🐍 Python: {pythonExe}");
    Console.WriteLine($"🧠 Model: {config.Recognition.Model}");
    Console.WriteLine(
        $"💾 Cache: {config.Recognition.CacheDirectory ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Fenrir",
            "cache")}");
    Console.WriteLine(
        $"♻️ Persistent worker: {config.Recognition.UsePersistentWorker} " +
        $"(startup {config.Recognition.StartupTimeoutSeconds} с, " +
        $"request {config.Recognition.RequestTimeoutSeconds} с)");
    PrintPythonCheck(pythonExe);
    return;
}

IReadOnlyList<ISkill> skills = SkillCatalog.CreateDefault(config);

if (RouteDiagnostics.TryHandle(args, skills, Console.Out))
    return;

bool isAdmin = new WindowsPrincipal(WindowsIdentity.GetCurrent())
    .IsInRole(WindowsBuiltInRole.Administrator);

if (!isAdmin)
{
    Console.WriteLine("⚠️ Fenrir запущен без прав администратора.");
    Console.WriteLine("   Некоторые команды (диспетчер задач, выключение) могут не работать.\n");
}

var speech = new SpeechService(config.Speech);

Console.WriteLine($"📦 Exe: {Environment.ProcessPath}");
Console.WriteLine($"⚙️ Config: {configResult.Path}");
Console.WriteLine($"🐍 Python script path: {pythonScriptPath}");
Console.WriteLine($"📁 File exists: {File.Exists(pythonScriptPath)}");

await using var recognition = new RecognitionService(pythonScriptPath, config.Recognition);
var input = new ConsoleInputSource(recognition);
var loop = new CommandLoop(skills, input, speech, Console.Out);

speech.Speak("Фенрир запущен. Я готов к работе, сэр.");

Console.WriteLine("\n🤖 Фенрир запущен. Напишите 'выход' для завершения.");
Console.WriteLine("   Голос: зажмите Ctrl+Shift, говорите, отпустите — Fenrir выполнит команду.");
Console.WriteLine("   Текст: просто напишите команду и нажмите Enter.");
Console.WriteLine("   Команды: 'что ты умеешь' | 'очисти кэш амд' | 'генеральная уборка' | 'выход'\n");

using var shutdown = new CancellationTokenSource();

Console.CancelKeyPress += (_, eventArgs) =>
{
    eventArgs.Cancel = true;
    shutdown.Cancel();
};

await loop.RunAsync(shutdown.Token);

static void PrintPythonCheck(string pythonExe)
{
    try
    {
        var psi = new ProcessStartInfo
        {
            FileName = pythonExe,
            Arguments = "-c \"import faster_whisper, av; print(faster_whisper.__version__ + ', av ' + av.__version__)\"",
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            StandardOutputEncoding = System.Text.Encoding.UTF8,
            StandardErrorEncoding = System.Text.Encoding.UTF8
        };

        using var process = Process.Start(psi);
        if (process == null)
        {
            Console.WriteLine("❌ Не удалось запустить Python.");
            return;
        }

        string output = process.StandardOutput.ReadToEnd();
        string error = process.StandardError.ReadToEnd();
        process.WaitForExit();

        if (process.ExitCode == 0)
            Console.WriteLine($"✅ faster-whisper: {output.Trim()}");
        else
            Console.WriteLine($"❌ faster-whisper недоступен:\n{error.Trim()}");
    }
    catch (Exception ex)
    {
        Console.WriteLine($"❌ Ошибка запуска Python: {ex.Message}");
    }
}
