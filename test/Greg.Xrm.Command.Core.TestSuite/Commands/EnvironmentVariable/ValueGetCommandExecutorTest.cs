using Greg.Xrm.Command.Model;

namespace Greg.Xrm.Command.Commands.EnvironmentVariable
{
	[TestClass]
	public class ValueGetCommandExecutorTest : EnvironmentVariableCommandExecutorTestBase
	{
		[TestMethod]
		public async Task ExecuteAsync_ReturnsCurrentAndDefaultValues()
		{
			var definition = CreateDefinition(defaultValue: "default");
			EnvironmentVariableRepositoryMock
				.Setup(repository => repository.GetDefinitionBySchemaNameAsync(OrganizationServiceMock.Object, definition.schemaname))
				.ReturnsAsync(definition);
			EnvironmentVariableRepositoryMock
				.Setup(repository => repository.GetValuesAsync(OrganizationServiceMock.Object, definition.Id, It.IsAny<CancellationToken>()))
				.ReturnsAsync(new[] { CreateValue(definition.Id, "current") });

			var executor = new ValueGetCommandExecutor(Output, OrganizationServiceRepositoryMock.Object, SolutionRepositoryMock.Object, EnvironmentVariableRepositoryMock.Object);
			var result = await executor.ExecuteAsync(new ValueGetCommand { SchemaName = definition.schemaname }, CancellationToken.None);

			Assert.IsTrue(result.IsSuccess, result.ErrorMessage);
			Assert.AreEqual("current", result["CurrentValue"]);
			Assert.AreEqual("default", result["DefaultValue"]);
			StringAssert.Contains(Output.ToString(), "Current value: current");
		}

		[TestMethod]
		public async Task ExecuteAsync_FailsWhenMultipleCurrentValuesExist()
		{
			var definition = CreateDefinition();
			EnvironmentVariableRepositoryMock
				.Setup(repository => repository.GetDefinitionBySchemaNameAsync(OrganizationServiceMock.Object, definition.schemaname))
				.ReturnsAsync(definition);
			EnvironmentVariableRepositoryMock
				.Setup(repository => repository.GetValuesAsync(OrganizationServiceMock.Object, definition.Id, It.IsAny<CancellationToken>()))
				.ReturnsAsync(new[] { CreateValue(definition.Id, "first"), CreateValue(definition.Id, "second") });

			var executor = new ValueGetCommandExecutor(Output, OrganizationServiceRepositoryMock.Object, SolutionRepositoryMock.Object, EnvironmentVariableRepositoryMock.Object);
			var result = await executor.ExecuteAsync(new ValueGetCommand { SchemaName = definition.schemaname }, CancellationToken.None);

			Assert.IsFalse(result.IsSuccess);
			StringAssert.Contains(result.ErrorMessage, "multiple current values");
		}

		[TestMethod]
		public async Task ExecuteAsync_FailsWhenDefinitionIsMissing()
		{
			EnvironmentVariableRepositoryMock
				.Setup(repository => repository.GetDefinitionBySchemaNameAsync(OrganizationServiceMock.Object, "missing"))
				.ReturnsAsync((EnvironmentVariableDefinition?)null);

			var executor = new ValueGetCommandExecutor(Output, OrganizationServiceRepositoryMock.Object, SolutionRepositoryMock.Object, EnvironmentVariableRepositoryMock.Object);
			var result = await executor.ExecuteAsync(new ValueGetCommand { SchemaName = "missing" }, CancellationToken.None);

			Assert.IsFalse(result.IsSuccess);
		}
	}
}