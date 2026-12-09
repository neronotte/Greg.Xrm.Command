namespace Greg.Xrm.Command.Commands.EnvironmentVariable
{
	[TestClass]
	public class HelpTest
	{
		[TestMethod]
		public void DescribesEnvironmentVariableCommandGroup()
		{
			var help = new Help();

			CollectionAssert.AreEqual(new[] { "envvar" }, help.Verbs);
			StringAssert.Contains(help.GetHelp(), "environment variable definitions");
			StringAssert.Contains(help.GetHelp(), "current values");
			StringAssert.Contains(help.GetHelp(), "settings JSON");
		}
	}
}