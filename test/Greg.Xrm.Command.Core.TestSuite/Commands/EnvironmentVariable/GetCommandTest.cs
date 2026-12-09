namespace Greg.Xrm.Command.Commands.EnvironmentVariable
{
	[TestClass]
	public class GetCommandTest
	{
		[TestMethod]
		public void ParseSchemaNameWithLongAndShortNames()
		{
			var longName = Utility.TestParseCommand<GetCommand>("envvar", "get", "--schemaName", "ava_Variable");
			var shortName = Utility.TestParseCommand<GetCommand>("envvar", "get", "-sn", "ava_Variable");

			Assert.AreEqual("ava_Variable", longName.SchemaName);
			Assert.AreEqual(longName.SchemaName, shortName.SchemaName);
		}
	}
}