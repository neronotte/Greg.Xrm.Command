using System.ComponentModel.DataAnnotations;
using Greg.Xrm.Command.Parsing;
using Greg.Xrm.Command.Services;

namespace Greg.Xrm.Command.Commands.EnvironmentVariable
{
	[Command("envvar", "value", "set", HelpText = "Sets the environment-specific current value without adding it to a solution.")]
	public class ValueSetCommand : ICanProvideUsageExample
	{
		[Option("schemaName", "sn", Order = 1, HelpText = "Schema name of the environment variable.")]
		[Required]
		public string? SchemaName { get; set; }

		[Option("value", "v", Order = 2, HelpText = "Current value to set.")]
		[Required]
		public string? Value { get; set; }

		public void WriteUsageExamples(MarkdownWriter writer)
		{
			writer.WriteParagraph("Set the environment-specific current value:");
			writer.WriteCodeBlock(
				"pacx envvar value set --schemaName new_ServiceUrl --value \"https://api.example.com\"",
				"Powershell");
		}
	}
}