using System.ComponentModel.DataAnnotations;
using Greg.Xrm.Command.Parsing;
using Greg.Xrm.Command.Services;

namespace Greg.Xrm.Command.Commands.EnvironmentVariable
{
	[Command("envvar", "delete", HelpText = "Deletes an environment variable definition and its current value.")]
	public class DeleteCommand : ICanProvideUsageExample
	{
		[Option("schemaName", "sn", Order = 1, HelpText = "Schema name of the environment variable to delete.")]
		[Required]
		public string? SchemaName { get; set; }

		public void WriteUsageExamples(MarkdownWriter writer)
		{
			writer.WriteParagraph("Delete a definition and its current value by schema name:");
			writer.WriteCodeBlock("pacx envvar delete --schemaName new_ServiceUrl", "Powershell");
		}
	}
}