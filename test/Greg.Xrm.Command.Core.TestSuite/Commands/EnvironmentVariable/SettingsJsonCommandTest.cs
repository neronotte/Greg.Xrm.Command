namespace Greg.Xrm.Command.Commands.EnvironmentVariable
{
	[TestClass]
	public class SettingsJsonCommandTest
	{
		[TestMethod]
		public void ParseOptionsWithLongAndShortNames()
		{
			var longName = Utility.TestParseCommand<SettingsJsonCommand>("envvar", "settingsJson",
				"--schemaName", "ava_Variable", "--format", "Deployment", "--value", "target");
			var shortName = Utility.TestParseCommand<SettingsJsonCommand>("envvar", "settingsJson",
				"-sn", "ava_Variable", "-f", "Deployment", "-v", "target");
			var defaults = Utility.TestParseCommand<SettingsJsonCommand>("envvar", "settingsJson", "--schemaName", "ava_Variable");

			Assert.AreEqual("ava_Variable", longName.SchemaName);
			Assert.AreEqual(SettingsJsonFormat.Deployment, longName.Format);
			Assert.AreEqual("target", longName.Value);
			Assert.AreEqual(longName.SchemaName, shortName.SchemaName);
			Assert.AreEqual(longName.Format, shortName.Format);
			Assert.AreEqual(longName.Value, shortName.Value);
			Assert.AreEqual(SettingsJsonFormat.Pac, defaults.Format);
			Assert.IsNull(defaults.Value);
		}

		[TestMethod]
		public void ValidateRejectsUndefinedFormatValue()
		{
			var command = new SettingsJsonCommand { SchemaName = "ava_Variable", Format = (SettingsJsonFormat)12345 };
			var results = command.Validate(new System.ComponentModel.DataAnnotations.ValidationContext(command)).ToList();

			Assert.AreEqual(1, results.Count);
			CollectionAssert.Contains(results[0].MemberNames.ToList(), nameof(SettingsJsonCommand.Format));
		}
	}
}