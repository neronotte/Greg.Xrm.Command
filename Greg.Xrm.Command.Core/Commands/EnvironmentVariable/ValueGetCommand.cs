using System.ComponentModel.DataAnnotations;
using Greg.Xrm.Command.Parsing;
using Greg.Xrm.Command.Services;

namespace Greg.Xrm.Command.Commands.EnvironmentVariable
{
	[Command("envvar", "value", "get", HelpText = "Shows the current and default values of an environment variable.")]
	public class ValueGetCommand : ICanProvideUsageExample
	{
		[Option("schemaName", "sn", Order = 1, HelpText = "Schema name of the environment variable.")]
		[Required]
		public string? SchemaName { get; set; }

		public void WriteUsageExamples(MarkdownWriter writer)
		{
			writer.WriteParagraph("Show the current and default values:");
			writer.WriteCodeBlock("pacx envvar value get --schemaName new_ServiceUrl", "Powershell");
		}
	}
}