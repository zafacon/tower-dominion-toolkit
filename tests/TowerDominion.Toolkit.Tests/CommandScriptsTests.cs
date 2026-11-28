using TowerDominion.Toolkit.Modules;

namespace TowerDominion.Toolkit.Tests;

public sealed class CommandScriptsTests
{
    [Fact]
    public void LoadsThroughCanonicalGrammarAndStopsOnError()
    {
        string dir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        try
        {
            int count = 0;
            var grammar = new CommandGrammar();
            grammar.RegisterDomain(new("probe", "test"));
            grammar.Register(new("set", "probe", "test", Array.Empty<ArgumentDefinition>(), Handler: _ => { count++; return CommandOutcome.Ok("ok"); }));
            var scripts = new CommandScripts(dir, grammar, _ => { });
            scripts.Register(grammar);
            File.WriteAllText(Path.Combine(dir, "test.tdscript"), "# comment\n\nset probe\nunknown\nset probe\n");
            var exec = new CanonicalCommandExecutor(grammar);
            Assert.False(exec.ExecuteDetailed("load script test").Success);
            Assert.Equal(1, count);
            Assert.True(exec.ExecuteDetailed("set startup script test").Success);
            Assert.Equal("test", new CommandScripts(dir, grammar, _ => { }).Startup);
            Assert.True(exec.ExecuteDetailed("set startup script off").Success);
            Assert.Equal("off", scripts.Startup);
            Assert.False(scripts.Run("../test").Success);
            File.WriteAllText(Path.Combine(dir, "nested.tdscript"), "load script nested\n");
            Assert.False(scripts.Run("nested").Success);
        }
        finally { Directory.Delete(dir, true); }
    }
}
