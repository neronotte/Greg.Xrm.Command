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

	[TestMethod]
	public async Task ExportWithExcludeToolsRetainsCoreCommandsBelowExcludedToolCommand()
	{
		var exportPath = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
		var externalToolCommand = CreateCommandDefinition(typeof(ExternalToolTableCommand), "ExternalTool");
		var coreCommand = CreateCommandDefinition(typeof(CoreTableCreateCommand), pluginName: null);
		var coreStatusCommand = CreateCommandDefinition(typeof(CoreStatusCommand), pluginName: null);
		var table = new VerbNode("table") { Command = externalToolCommand };
		table.Children.Add(new VerbNode("create", table) { Command = coreCommand });
		var aiTranslator = new VerbNode("ai-translator");
		aiTranslator.Children.Add(new VerbNode("status", aiTranslator) { Command = coreStatusCommand });
		var options = new Dictionary<string, string>
		{
			["--export"] = exportPath,
			["--exclude-tools"] = string.Empty
		};

		try
		{
			var command = new HelpCommand([externalToolCommand, coreCommand, coreStatusCommand], [table, aiTranslator], options);
			var executor = new HelpCommandExecutor(new OutputToMemory());
			await executor.ExecuteAsync(command, CancellationToken.None);

			var assemblyName = Assembly.GetEntryAssembly()?.GetName().Name ?? string.Empty;
			var sidebar = File.ReadAllText(Path.Combine(exportPath, "_Sidebar.md"));
			var tablePagePath = Path.Combine(exportPath, $"{assemblyName}-table.md");

			StringAssert.Contains(sidebar, "table create");
			Assert.IsTrue(File.Exists(tablePagePath), "The table namespace page should be generated for its core child command.");
			var tablePage = File.ReadAllText(tablePagePath);
			StringAssert.Contains(tablePage, "Core table create command");
			Assert.IsFalse(tablePage.Contains("External tool table command", StringComparison.Ordinal));
		}
		finally
		{
			if (Directory.Exists(exportPath))
				Directory.Delete(exportPath, recursive: true);
		}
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

	[Command("table", HelpText = "External tool table command")]
	public class ExternalToolTableCommand;

	[Command("table", "create", HelpText = "Core table create command")]
	public class CoreTableCreateCommand;
}