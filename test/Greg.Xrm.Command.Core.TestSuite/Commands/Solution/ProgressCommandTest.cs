using System.ComponentModel.DataAnnotations;
using Greg.Xrm.Command.Parsing;

namespace Greg.Xrm.Command.Commands.Solution
{
	[TestClass]
	public class ProgressCommandTest
	{
		[TestMethod]
		public void DefaultsShouldMonitorLatestImportForTwoHours()
		{
			var command = Utility.TestParseCommand<ProgressCommand>("solution", "progress");
			Assert.IsNull(command.SolutionName);
			Assert.IsFalse(command.Instant);
			Assert.IsFalse(command.Utc);
			Assert.AreEqual(0, command.Skip);
			Assert.AreEqual(120, command.MaxAsyncWaitTime);
			Assert.IsEmpty(command.Validate(new ValidationContext(command)));
		}

		[TestMethod]
		[DataRow("--solution", "--max-async-wait-time")]
		[DataRow("-s", "-wt")]
		public void LongAndShortOptionsShouldParse(string solutionOption, string waitOption)
		{
			var command = Utility.TestParseCommand<ProgressCommand>("solution", "progress", solutionOption, "MySolution", waitOption, "30");
			Assert.AreEqual("MySolution", command.SolutionName);
			Assert.AreEqual(30, command.MaxAsyncWaitTime);
		}

		[TestMethod]
		[DataRow("--instant")]
		[DataRow("-i")]
		public void InstantFlagShouldNotConflictWithImplicitDefault(string option)
		{
			var command = Utility.TestParseCommand<ProgressCommand>("solution", "progress", option);
			Assert.IsTrue(command.Instant);
			Assert.AreEqual(120, command.MaxAsyncWaitTime);
			Assert.IsEmpty(command.Validate(new ValidationContext(command)));
		}

		[TestMethod]
		[DataRow(true, 120)]
		[DataRow(true, 30)]
		[DataRow(false, 30)]
		public void ExplicitWaitTimeShouldOnlyConflictWithInstantTrue(bool instant, int minutes)
		{
			var command = Utility.TestParseCommand<ProgressCommand>("solution", "progress", "--instant", instant.ToString(), "--max-async-wait-time", minutes.ToString());
			Assert.AreEqual(instant, command.Instant);
			var errors = command.Validate(new ValidationContext(command)).ToList();
			Assert.AreEqual(instant ? 1 : 0, errors.Count);
			if (instant)
				CollectionAssert.AreEquivalent(new[] { nameof(ProgressCommand.Instant), nameof(ProgressCommand.MaxAsyncWaitTime) }, errors[0].MemberNames.ToArray());
		}

		[TestMethod]
		public void SolutionShouldBeFirstOptionInHelp()
		{
			var definition = new CommandDefinition(new CommandAttribute("solution", "progress"), typeof(ProgressCommand), typeof(ProgressCommandExecutor), []);
			Assert.AreEqual("solution", definition.Options.First().Option.LongName);
		}

		[TestMethod]
		[DataRow("--skip", "1", 1)]
		[DataRow("-skip", "2", 2)]
		[DataRow("--skip", "0", 0)]
		public void SkipShouldParse(string option, string value, int expected)
		{
			var command = Utility.TestParseCommand<ProgressCommand>("solution", "progress", option, value);
			Assert.AreEqual(expected, command.Skip);
		}

		[TestMethod]
		[DataRow("--utc")]
		[DataRow("-u")]
		public void UtcFlagShouldParse(string option)
		{
			var command = Utility.TestParseCommand<ProgressCommand>("solution", "progress", option);
			Assert.IsTrue(command.Utc);
		}

		[TestMethod]
		[DataRow("true", true)]
		[DataRow("false", false)]
		public void UtcShouldAcceptExplicitBoolean(string value, bool expected)
		{
			var command = Utility.TestParseCommand<ProgressCommand>("solution", "progress", "--utc", value);
			Assert.AreEqual(expected, command.Utc);
		}

		[TestMethod]
		[DataRow(-1, false)]
		[DataRow(0, true)]
		[DataRow(1, true)]
		[DataRow(int.MaxValue, true)]
		public void SkipMustNotBeNegative(int skip, bool expectedValid)
		{
			var command = new ProgressCommand { Skip = skip };
			var errors = new List<ValidationResult>();
			Assert.AreEqual(expectedValid, Validator.TryValidateObject(command, new ValidationContext(command), errors, true));
		}

		[TestMethod]
		[DataRow(0, false)]
		[DataRow(-1, false)]
		[DataRow(1, true)]
		[DataRow(int.MaxValue, true)]
		public void WaitTimeMustBePositive(int minutes, bool expectedValid)
		{
			var command = new ProgressCommand { MaxAsyncWaitTime = minutes };
			var errors = new List<ValidationResult>();
			Assert.AreEqual(expectedValid, Validator.TryValidateObject(command, new ValidationContext(command), errors, true));
		}
	}
}
