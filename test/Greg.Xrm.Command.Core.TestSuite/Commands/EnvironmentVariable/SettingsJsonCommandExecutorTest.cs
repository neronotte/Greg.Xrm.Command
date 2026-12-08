using Greg.Xrm.Command.Model;
using Newtonsoft.Json.Linq;

namespace Greg.Xrm.Command.Commands.EnvironmentVariable
{
	[TestClass]
	public class SettingsJsonCommandExecutorTest : EnvironmentVariableCommandExecutorTestBase
	{
		[TestMethod]
		public async Task ExecuteAsync_PacFormatEmitsExtendedSingleObjectAndEscapesValues()
		{
			var definition = CreateDefinition(type: 100000003, defaultValue: "{\"Produttore\":\"hera_ulpid\"}", isRequired: true);
			EnvironmentVariableRepositoryMock
				.Setup(repository => repository.GetDefinitionBySchemaNameAsync(OrganizationServiceMock.Object, definition.schemaname))
				.ReturnsAsync(definition);
			EnvironmentVariableRepositoryMock
				.Setup(repository => repository.GetOrganizationLanguageCodeAsync(OrganizationServiceMock.Object, It.IsAny<CancellationToken>()))
				.ReturnsAsync(1033);
			var executor = new SettingsJsonCommandExecutor(Output, OrganizationServiceRepositoryMock.Object, SolutionRepositoryMock.Object, EnvironmentVariableRepositoryMock.Object);

			var result = await executor.ExecuteAsync(new SettingsJsonCommand { SchemaName = definition.schemaname }, CancellationToken.None);

			Assert.IsTrue(result.IsSuccess, result.ErrorMessage);
			var json = JObject.Parse(Output.ToString());
			Assert.AreEqual(definition.schemaname, (string?)json["SchemaName"]);
			Assert.AreEqual(string.Empty, (string?)json["Value"]);
			Assert.AreEqual(definition.defaultvalue, (string?)json["DefaultValue"]);
			Assert.AreEqual(100000003, (int?)json["TypeId"]);
			Assert.AreEqual(true, (bool?)json["IsRequired"]);
			Assert.AreEqual(definition.displayname, (string?)json["Name"]?["ByLcid"]?["1033"]);
			Assert.AreEqual(6, json.Properties().Count());
		}

		[TestMethod]
		public async Task ExecuteAsync_DeploymentFormatEmitsOnlySchemaAndTargetValue()
		{
			var definition = CreateDefinition();
			EnvironmentVariableRepositoryMock
				.Setup(repository => repository.GetDefinitionBySchemaNameAsync(OrganizationServiceMock.Object, definition.schemaname))
				.ReturnsAsync(definition);
			var executor = new SettingsJsonCommandExecutor(Output, OrganizationServiceRepositoryMock.Object, SolutionRepositoryMock.Object, EnvironmentVariableRepositoryMock.Object);

			var result = await executor.ExecuteAsync(new SettingsJsonCommand
			{
				SchemaName = definition.schemaname,
				Format = SettingsJsonFormat.Deployment,
				Value = "{\"url\":\"https://example.test/a\"}"
			}, CancellationToken.None);

			Assert.IsTrue(result.IsSuccess, result.ErrorMessage);
			var json = JObject.Parse(Output.ToString());
			Assert.AreEqual(definition.schemaname, (string?)json["SchemaName"]);
			Assert.AreEqual("{\"url\":\"https://example.test/a\"}", (string?)json["Value"]);
			Assert.AreEqual(2, json.Properties().Count());
			EnvironmentVariableRepositoryMock.Verify(repository => repository.GetOrganizationLanguageCodeAsync(It.IsAny<Microsoft.PowerPlatform.Dataverse.Client.IOrganizationServiceAsync2>(), It.IsAny<CancellationToken>()), Times.Never);
		}

		[TestMethod]
		public async Task ExecuteAsync_FailsWhenDefinitionIsMissing()
		{
			EnvironmentVariableRepositoryMock
				.Setup(repository => repository.GetDefinitionBySchemaNameAsync(OrganizationServiceMock.Object, "missing"))
				.ReturnsAsync((EnvironmentVariableDefinition?)null);

			var executor = new SettingsJsonCommandExecutor(Output, OrganizationServiceRepositoryMock.Object, SolutionRepositoryMock.Object, EnvironmentVariableRepositoryMock.Object);
			var result = await executor.ExecuteAsync(new SettingsJsonCommand { SchemaName = "missing" }, CancellationToken.None);

			Assert.IsFalse(result.IsSuccess);
			Assert.AreEqual(string.Empty, Output.ToString());
		}

		[TestMethod]
		public async Task ExecuteAsync_RejectsUndefinedFormatValue()
		{
			var definition = CreateDefinition();
			EnvironmentVariableRepositoryMock
				.Setup(repository => repository.GetDefinitionBySchemaNameAsync(OrganizationServiceMock.Object, definition.schemaname))
				.ReturnsAsync(definition);

			var executor = new SettingsJsonCommandExecutor(Output, OrganizationServiceRepositoryMock.Object, SolutionRepositoryMock.Object, EnvironmentVariableRepositoryMock.Object);
			var result = await executor.ExecuteAsync(new SettingsJsonCommand
			{
				SchemaName = definition.schemaname,
				Format = (SettingsJsonFormat)12345
			}, CancellationToken.None);

			Assert.IsFalse(result.IsSuccess);
			StringAssert.Contains(result.ErrorMessage, "Unsupported settings JSON format");
			Assert.AreEqual(string.Empty, Output.ToString());
		}
	}
}