using System.ComponentModel.DataAnnotations;
using Greg.Xrm.Command.Parsing;
using Greg.Xrm.Command.Services;

namespace Greg.Xrm.Command.Commands.EnvironmentVariable
{
	[Command("envvar", "list", HelpText = "Lists environment variable definitions, optionally filtered to a solution.")]
	public class ListCommand : ICanProvideUsageExample
	{
		[Option("solution", "s", Order = 1, HelpText = "Filter to definitions included in this solution.")]
		public string? SolutionName { get; set; }

		public void WriteUsageExamples(MarkdownWriter writer)
		{
			writer.WriteParagraph("List environment variable definitions in the current environment:");
			writer.WriteCodeBlock("pacx envvar list", "Powershell");

			writer.WriteParagraph("Filter definitions to a solution:");
			writer.WriteCodeBlock("pacx envvar list --solution MySolution", "Powershell");
		}
	}
}