using System.ComponentModel.DataAnnotations;
using Greg.Xrm.Command.Parsing;
using Greg.Xrm.Command.Services;

namespace Greg.Xrm.Command.Commands.EnvironmentVariable
{
	[Command("envvar", "get", HelpText = "Shows an environment variable definition, including its default and current values.")]
	public class GetCommand : ICanProvideUsageExample
	{
		[Option("schemaName", "sn", Order = 1, HelpText = "Schema name of the environment variable.")]
		[Required]
		public string? SchemaName { get; set; }

		public void WriteUsageExamples(MarkdownWriter writer)
		{
			writer.WriteParagraph("Show a definition and its current value by schema name:");
			writer.WriteCodeBlock("pacx envvar get --schemaName new_ServiceUrl", "Powershell");
		}
	}
}