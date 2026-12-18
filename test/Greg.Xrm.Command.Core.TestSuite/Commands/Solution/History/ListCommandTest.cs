using System.ComponentModel.DataAnnotations;
using Greg.Xrm.Command.Parsing;
using Greg.Xrm.Command.Services;
using Microsoft.Extensions.Logging.Abstractions;

namespace Greg.Xrm.Command.Commands.Solution.History
{
	[TestClass]
	public class ListCommandTest
	{
		[TestMethod]
		public void DefaultsShouldShowFirstFiftyEventsAsTable()
		{
			var command = Utility.TestParseCommand<ListCommand>("solution", "history", "list");
			Assert.IsNull(command.SolutionName);
			Assert.AreEqual(0, command.Skip);
			Assert.AreEqual(50, command.Take);
			Assert.AreEqual(ListCommand.OutputFormat.Table, command.Format);
		}

		[TestMethod]
		[DataRow("--solution", "--skip", "--take", "--format")]
		[DataRow("-s", "-skip", "-t", "-f")]
		public void LongAndShortOptionsShouldParse(string solution, string skip, string take, string format)
		{
			var command = Utility.TestParseCommand<ListCommand>("solution", "history", "list", solution, "MySolution", skip, "25", take, "10", format, "CSV");
			Assert.AreEqual("MySolution", command.SolutionName);
			Assert.AreEqual(25, command.Skip);
			Assert.AreEqual(10, command.Take);
			Assert.AreEqual(ListCommand.OutputFormat.CSV, command.Format);
		}

		[TestMethod]
		[DataRow("Table", ListCommand.OutputFormat.Table)]
		[DataRow("csv", ListCommand.OutputFormat.CSV)]
		[DataRow("Json", ListCommand.OutputFormat.Json)]
		public void FormatShouldBeCaseInsensitive(string input, ListCommand.OutputFormat expected)
		{
			var command = Utility.TestParseCommand<ListCommand>("solution", "history", "list", "--format", input);
			Assert.AreEqual(expected, command.Format);
		}

		[TestMethod]
		[DataRow(0, 1, 0, true)]
		[DataRow(-1, 50, 0, false)]
		[DataRow(0, 0, 0, false)]
		[DataRow(0, -1, 0, false)]
		[DataRow(0, 50, 99, false)]
		[DataRow(int.MaxValue, int.MaxValue, 2, true)]
		public void OptionsShouldValidate(int skip, int take, int format, bool expected)
		{
			var command = new ListCommand { Skip = skip, Take = take, Format = (ListCommand.OutputFormat)format };
			Assert.AreEqual(expected, Validator.TryValidateObject(command, new ValidationContext(command), new List<ValidationResult>(), true));
		}

		[TestMethod]
		public void HistoryNamespaceHelperShouldBeDiscovered()
		{
			var registry = new CommandRegistry(NullLogger<CommandRegistry>.Instance, new OutputToMemory(), new Storage());
			registry.InitializeFromAssembly(typeof(ListCommand).Assembly);
			var solution = registry.Tree.Single(node => node.Verb == "solution");
			var history = solution.Children.Single(node => node.Verb == "history");
			Assert.IsNotNull(history);
			Assert.AreEqual("Commands to inspect Dataverse solution history", history.Help);
			Assert.IsTrue(history.Children.Any(node => node.Verb == "list"));
		}
	}
}
