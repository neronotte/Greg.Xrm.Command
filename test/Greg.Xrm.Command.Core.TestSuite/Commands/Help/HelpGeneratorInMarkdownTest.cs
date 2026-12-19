using System.Reflection;
using Greg.Xrm.Command.Parsing;
using Greg.Xrm.Command.Services.Output;

namespace Greg.Xrm.Command.Commands.Help;

[TestClass]
public class HelpGeneratorInMarkdownTest
{
	[TestMethod]
	public async Task ExportWithExcludeToolsOmitsExternalToolCommands()
	{
		var sidebar = await GenerateExport(excludeTools: true);

		StringAssert.Contains(sidebar, "ai-translator status");
		Assert.IsFalse(sidebar.Contains("ai-translator translate", StringComparison.Ordinal));
	}

	[TestMethod]
	public async Task ExportWithoutExcludeToolsIncludesExternalToolCommands()
	{
		var sidebar = await GenerateExport(excludeTools: false);

		StringAssert.Contains(sidebar, "ai-translator status");
		StringAssert.Contains(sidebar, "ai-translator translate");
	}

	private static async Task<string> GenerateExport(bool excludeTools)
	{
		var exportPath = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
		var coreCommand = CreateCommandDefinition(typeof(CoreStatusCommand), pluginName: null);
		var externalToolCommand = CreateCommandDefinition(typeof(ExternalToolTranslateCommand), "Emd.Pacx.Plugins.AITranslator");
		var root = new VerbNode("ai-translator");
		root.Children.Add(new VerbNode("status", root) { Command = coreCommand });
		root.Children.Add(new VerbNode("translate", root) { Command = externalToolCommand });
		var options = new Dictionary<string, string> { ["--export"] = exportPath };
		if (excludeTools)
			options["--exclude-tools"] = string.Empty;

		try
		{
			var command = new HelpCommand([coreCommand, externalToolCommand], [root], options);
			var executor = new HelpCommandExecutor(new OutputToMemory());
			await executor.ExecuteAsync(command, CancellationToken.None);

			return File.ReadAllText(Path.Combine(exportPath, "_Sidebar.md"));
		}
		finally
		{
			if (Directory.Exists(exportPath))
				Directory.Delete(exportPath, recursive: true);
		}
	}

	private static CommandDefinition CreateCommandDefinition(Type commandType, string? pluginName)
	{
		var attribute = commandType.GetCustomAttribute<CommandAttribute>()!;
		return new CommandDefinition(attribute, commandType, typeof(object), [], pluginName);
	}

	[Command("ai-translator", "status", HelpText = "Core status command")]
	public class CoreStatusCommand;

	[Command("ai-translator", "translate", HelpText = "Plugin translate command")]
	public class ExternalToolTranslateCommand;
}