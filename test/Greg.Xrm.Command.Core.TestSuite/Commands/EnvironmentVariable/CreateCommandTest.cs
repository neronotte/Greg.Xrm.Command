using Greg.Xrm.Command.Model;

namespace Greg.Xrm.Command.Commands.EnvironmentVariable
{
	[TestClass]
	public class CreateCommandTest
	{
		[TestMethod]
		public void ParseAllOptionsWithLongAndShortNames()
		{
			var longName = Utility.TestParseCommand<CreateCommand>("envvar", "create",
				"--schemaName", "ava_Variable", "--displayName", "Variable", "--type", "Json",
				"--description", "Description", "--defaultValue", "{}", "--isRequired", "--solution", "MySolution");
			var shortName = Utility.TestParseCommand<CreateCommand>("envvar", "create",
				"-sn", "ava_Variable", "-dn", "Variable", "-t", "Json",
				"-d", "Description", "-dv", "{}", "-r", "-s", "MySolution");

			Assert.AreEqual("ava_Variable", longName.SchemaName);
			Assert.AreEqual("Variable", longName.DisplayName);
			Assert.AreEqual(EnvironmentVariableType.Json, longName.Type);
			Assert.AreEqual("Description", longName.Description);
			Assert.AreEqual("{}", longName.DefaultValue);
			Assert.IsTrue(longName.IsRequired);
			Assert.AreEqual("MySolution", longName.SolutionName);
			Assert.AreEqual(longName.SchemaName, shortName.SchemaName);
			Assert.AreEqual(longName.DisplayName, shortName.DisplayName);
			Assert.AreEqual(longName.Type, shortName.Type);
			Assert.AreEqual(longName.Description, shortName.Description);
			Assert.AreEqual(longName.DefaultValue, shortName.DefaultValue);
			Assert.AreEqual(longName.IsRequired, shortName.IsRequired);
			Assert.AreEqual(longName.SolutionName, shortName.SolutionName);
		}

		[TestMethod]
		public void OptionalOptionsDefaultToNullAndFalse()
		{
			var command = Utility.TestParseCommand<CreateCommand>("envvar", "create",
				"--schemaName", "ava_Variable", "--displayName", "Variable", "--type", "String");

			Assert.IsNull(command.Description);
			Assert.IsNull(command.DefaultValue);
			Assert.IsNull(command.SolutionName);
			Assert.IsFalse(command.IsRequired);
		}
	}
}