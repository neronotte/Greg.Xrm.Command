using System.ComponentModel.DataAnnotations;
using Greg.Xrm.Command.Parsing;
using Greg.Xrm.Command.Services;

namespace Greg.Xrm.Command.Commands.Solution.History
{
	[Command("solution", "history", "list", HelpText = "Lists solution history events, including imports, exports and uninstalls, newest first.")]
	public class ListCommand : ICanProvideUsageExample
	{
		[Option("solution", "s", Order = 1, HelpText = "Solution name to filter by. If omitted, includes all solutions, not the configured default solution.")]
		public string? SolutionName { get; set; }

		[Option("skip", "skip", Order = 10, DefaultValue = 0, HelpText = "Number of most recent matching history records to skip.")]
		[Range(0, int.MaxValue)]
		public int Skip { get; set; }

		[Option("take", "t", Order = 20, DefaultValue = 50, HelpText = "Maximum number of matching history records to show.")]
		[Range(1, int.MaxValue)]
		public int Take { get; set; } = 50;

		[Option("format", "f", Order = 30, DefaultValue = OutputFormat.Table, HelpText = "Output format: Table, CSV or Json. Use --nologo for CSV/JSON pipelines.")]
		[EnumDataType(typeof(OutputFormat))]
		public OutputFormat Format { get; set; } = OutputFormat.Table;

		public enum OutputFormat
		{
			Table,
			CSV,
			Json,
		}

		public void WriteUsageExamples(MarkdownWriter writer)
		{
			writer.WriteParagraph("Show the latest 50 solution history events across all solutions:");
			writer.WriteCodeBlock("pacx solution history list", "Powershell");
			writer.WriteParagraph("Show the next page of history for a solution:");
			writer.WriteCodeBlock("pacx solution history list --solution MySolution --skip 50 --take 50", "Powershell");
			writer.WriteParagraph("Export history as CSV or JSON without the PACX banner:");
			writer.WriteCodeBlock("pacx solution history list --take 100 --format CSV --nologo\npacx solution history list -s MySolution -f Json --nologo", "Powershell");
			writer.WriteParagraph("History is retrieved from the public msdyn_solutionhistory table, not the restricted solutionhistorydata API. Columns match the maker portal: Name, Start time, End time, Version, Publisher name, Operation, Suboperation, Result and Error code. Timestamps use local time with an explicit UTC offset. Records are ordered by start time descending; skip/take apply after the solution filter. Empty pages produce an empty JSON array or CSV headers only. CSV values that could be interpreted as spreadsheet formulas are escaped with an apostrophe.");
		}
	}
}
