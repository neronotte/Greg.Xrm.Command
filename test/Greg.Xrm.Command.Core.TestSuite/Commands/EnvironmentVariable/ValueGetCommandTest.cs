namespace Greg.Xrm.Command.Commands.EnvironmentVariable
{
	[TestClass]
	public class ValueGetCommandTest
	{
		[TestMethod]
		public void ParseSchemaNameWithLongAndShortNames()
		{
			var longName = Utility.TestParseCommand<ValueGetCommand>("envvar", "value", "get", "--schemaName", "ava_Variable");
			var shortName = Utility.TestParseCommand<ValueGetCommand>("envvar", "value", "get", "-sn", "ava_Variable");

			Assert.AreEqual("ava_Variable", longName.SchemaName);
			Assert.AreEqual(longName.SchemaName, shortName.SchemaName);
		}
	}
}