using System.ComponentModel.DataAnnotations;
using Greg.Xrm.Command.Parsing;
using Greg.Xrm.Command.Services;

namespace Greg.Xrm.Command.Commands.EnvironmentVariable
{
	[Command("envvar", "value", "clear", HelpText = "Removes the current value so Dataverse falls back to the default value.")]
	public class ValueClearCommand : ICanProvideUsageExample
	{
		[Option("schemaName", "sn", Order = 1, HelpText = "Schema name of the environment variable.")]
		[Required]
		public string? SchemaName { get; set; }

		public void WriteUsageExamples(MarkdownWriter writer)
		{
			writer.WriteParagraph("Remove the current value and fall back to the default value:");
			writer.WriteCodeBlock("pacx envvar value clear --schemaName new_ServiceUrl", "Powershell");
		}
	}
}