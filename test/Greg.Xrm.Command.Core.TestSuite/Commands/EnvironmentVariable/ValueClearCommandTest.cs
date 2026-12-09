namespace Greg.Xrm.Command.Commands.EnvironmentVariable
{
	[TestClass]
	public class ValueClearCommandTest
	{
		[TestMethod]
		public void ParseSchemaNameWithLongAndShortNames()
		{
			var longName = Utility.TestParseCommand<ValueClearCommand>("envvar", "value", "clear", "--schemaName", "ava_Variable");
			var shortName = Utility.TestParseCommand<ValueClearCommand>("envvar", "value", "clear", "-sn", "ava_Variable");

			Assert.AreEqual("ava_Variable", longName.SchemaName);
			Assert.AreEqual(longName.SchemaName, shortName.SchemaName);
		}
	}
}