namespace TowerDominion.Toolkit.Modules;

/// <summary>Named local command files, executed through the canonical grammar.</summary>
public sealed class CommandScripts
{
    private readonly string directory;
    private readonly CanonicalCommandExecutor executor;
    private readonly Action<string> log;
    private bool executing;
    public CommandScripts(string directory, CommandGrammar grammar, Action<string> log)
    {
        this.directory = directory;
        executor = new CanonicalCommandExecutor(grammar);
        this.log = log;
        Directory.CreateDirectory(directory);
    }
    private string StartupPath => Path.Combine(directory, "startup-selection.txt");
    private static bool ValidName(string name) => name.Length is > 0 and <= 80 && name.All(c => (c is >= 'a' and <= 'z' or >= 'A' and <= 'Z' or >= '0' and <= '9') || c is '-' or '_');
    public IReadOnlyList<string> Names() => Directory.EnumerateFiles(directory, "*.tdscript").Select(Path.GetFileNameWithoutExtension).OfType<string>().Where(ValidName).OrderBy(n => n, StringComparer.Ordinal).ToArray();
    public string Startup => File.Exists(StartupPath) ? File.ReadAllText(StartupPath).Trim() : "off";
    public CommandOutcome SelectStartup(string name)
    {
        if (name.Equals("off", StringComparison.OrdinalIgnoreCase)) { File.Delete(StartupPath); return CommandOutcome.Ok("Startup script: off"); }
        if (!ValidName(name) || !File.Exists(Path.Combine(directory, name + ".tdscript"))) return CommandOutcome.Failure("Unknown script: " + name);
        File.WriteAllText(StartupPath + ".tmp", name + Environment.NewLine);
        File.Move(StartupPath + ".tmp", StartupPath, true);
        return CommandOutcome.Ok("Startup script: " + name + " (next launch)");
    }
    public CommandOutcome Run(string name)
    {
        if (executing) return CommandOutcome.Failure("Nested script execution is not supported.");
        if (!ValidName(name)) return CommandOutcome.Failure("Invalid script name.");
        string path = Path.Combine(directory, name + ".tdscript");
        if (!File.Exists(path)) return CommandOutcome.Failure("Unknown script: " + name);
        executing = true;
        try
        {
            var info = new FileInfo(path);
            if (info.Length > 65536) return CommandOutcome.Failure("Script exceeds 64 KiB.");
            string[] lines = File.ReadAllLines(path);
            if (lines.Length > 500) return CommandOutcome.Failure("Script exceeds 500 lines.");
            int count = 0;
            for (int i = 0; i < lines.Length; i++)
            {
                string command = lines[i].Trim();
                if (command.Length == 0 || command.StartsWith('#')) continue;
                var result = executor.ExecuteDetailed(command);
                log($"{name}:{i + 1}: {command} => {result.Message}");
                if (!result.Success) return CommandOutcome.Failure($"Script {name} stopped at line {i + 1}: {result.Message}. Earlier commands remain applied.");
                count++;
            }
            return CommandOutcome.Ok($"Script {name}: {count} commands completed.");
        }
        finally { executing = false; }
    }
    public void Register(CommandGrammar grammar)
    {
        grammar.RegisterDomain(new("script", "Local Toolkit command scripts"));
        grammar.RegisterDomain(new("startup script", "Automatically run a script once at launch"));
        grammar.Register(new("list", "script", "List available scripts", Array.Empty<ArgumentDefinition>(), Handler: _ => CommandOutcome.Ok(string.Join("\n", Names()))));
        grammar.Register(new("load", "script", "Execute a named script", new[] { new ArgumentDefinition("name", "Script name", Completion: ArgumentCompletion.Preset, CatalogProvider: Names) }, Handler: i => Run(i.Arguments[0])));
        grammar.Register(new("set", "startup script", "Select a script or off for next launch", new[] { new ArgumentDefinition("name", "Script name or off", Completion: ArgumentCompletion.Preset, CatalogProvider: () => Names().Append("off").ToArray()) }, Handler: i => SelectStartup(i.Arguments[0])));
        grammar.Register(new("status", "startup script", "Show startup script selection", Array.Empty<ArgumentDefinition>(), Handler: _ => CommandOutcome.Ok("Startup script: " + Startup)));
    }
}
