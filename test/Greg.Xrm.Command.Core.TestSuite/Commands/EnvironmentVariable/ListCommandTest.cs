namespace Greg.Xrm.Command.Commands.EnvironmentVariable
{
	[TestClass]
	public class ListCommandTest
	{
		[TestMethod]
		public void ParseOptionalSolutionWithLongAndShortNames()
		{
			var longName = Utility.TestParseCommand<ListCommand>("envvar", "list", "--solution", "MySolution");
			var shortName = Utility.TestParseCommand<ListCommand>("envvar", "list", "-s", "MySolution");
			var omitted = Utility.TestParseCommand<ListCommand>("envvar", "list");

			Assert.AreEqual("MySolution", longName.SolutionName);
			Assert.AreEqual(longName.SolutionName, shortName.SolutionName);
			Assert.IsNull(omitted.SolutionName);
		}
	}
}