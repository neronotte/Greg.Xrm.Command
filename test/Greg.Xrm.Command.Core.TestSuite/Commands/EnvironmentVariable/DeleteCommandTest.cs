namespace Greg.Xrm.Command.Commands.EnvironmentVariable
{
	[TestClass]
	public class DeleteCommandTest
	{
		[TestMethod]
		public void ParseSchemaNameWithLongAndShortNames()
		{
			var longName = Utility.TestParseCommand<DeleteCommand>("envvar", "delete", "--schemaName", "ava_Variable");
			var shortName = Utility.TestParseCommand<DeleteCommand>("envvar", "delete", "-sn", "ava_Variable");

			Assert.AreEqual("ava_Variable", longName.SchemaName);
			Assert.AreEqual(longName.SchemaName, shortName.SchemaName);
		}
	}
}