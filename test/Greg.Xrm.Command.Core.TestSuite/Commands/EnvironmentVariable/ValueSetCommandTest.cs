namespace Greg.Xrm.Command.Commands.EnvironmentVariable
{
	[TestClass]
	public class ValueSetCommandTest
	{
		[TestMethod]
		public void ParseOptionsWithLongAndShortNames()
		{
			var longName = Utility.TestParseCommand<ValueSetCommand>("envvar", "value", "set", "--schemaName", "ava_Variable", "--value", "some value");
			var shortName = Utility.TestParseCommand<ValueSetCommand>("envvar", "value", "set", "-sn", "ava_Variable", "-v", "some value");

			Assert.AreEqual("ava_Variable", longName.SchemaName);
			Assert.AreEqual("some value", longName.Value);
			Assert.AreEqual(longName.SchemaName, shortName.SchemaName);
			Assert.AreEqual(longName.Value, shortName.Value);
		}
	}
}