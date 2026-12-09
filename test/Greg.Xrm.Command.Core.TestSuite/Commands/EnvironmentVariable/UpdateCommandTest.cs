namespace Greg.Xrm.Command.Commands.EnvironmentVariable
{
	[TestClass]
	public class UpdateCommandTest
	{
		[TestMethod]
		public void ParseOptionsWithLongAndShortNames()
		{
			var longName = Utility.TestParseCommand<UpdateCommand>("envvar", "update",
				"--schemaName", "ava_Variable", "--displayName", "New name", "--description", "New description", "--defaultValue", "new", "--solution", "MySolution");
			var shortName = Utility.TestParseCommand<UpdateCommand>("envvar", "update",
				"-sn", "ava_Variable", "-dn", "New name", "-d", "New description", "-dv", "new", "-s", "MySolution");

			Assert.AreEqual("ava_Variable", longName.SchemaName);
			Assert.AreEqual("New name", longName.DisplayName);
			Assert.AreEqual("New description", longName.Description);
			Assert.AreEqual("new", longName.DefaultValue);
			Assert.AreEqual("MySolution", longName.SolutionName);
			Assert.AreEqual(longName.SchemaName, shortName.SchemaName);
			Assert.AreEqual(longName.DisplayName, shortName.DisplayName);
			Assert.AreEqual(longName.Description, shortName.Description);
			Assert.AreEqual(longName.DefaultValue, shortName.DefaultValue);
			Assert.AreEqual(longName.SolutionName, shortName.SolutionName);
		}

		[TestMethod]
		public void ValidateRequiresAtLeastOneProperty()
		{
			var command = new UpdateCommand { SchemaName = "ava_Variable" };
			var results = command.Validate(new System.ComponentModel.DataAnnotations.ValidationContext(command)).ToList();

			Assert.AreEqual(1, results.Count);
		}
	}
}