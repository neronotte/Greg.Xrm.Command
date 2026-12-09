using Greg.Xrm.Command.Model;

namespace Greg.Xrm.Command.Commands.EnvironmentVariable
{
	[TestClass]
	public class ValueSetCommandExecutorTest : EnvironmentVariableCommandExecutorTestBase
	{
		[TestMethod]
		public async Task ExecuteAsync_SetsCurrentValueWithoutAddingSolutionComponent()
		{
			var definition = CreateDefinition();
			var valueId = Guid.NewGuid();
			EnvironmentVariableRepositoryMock
				.Setup(repository => repository.GetDefinitionBySchemaNameAsync(OrganizationServiceMock.Object, definition.schemaname))
				.ReturnsAsync(definition);
			EnvironmentVariableRepositoryMock
				.Setup(repository => repository.SetValueAsync(OrganizationServiceMock.Object, definition.Id, definition.schemaname, "current", It.IsAny<CancellationToken>()))
				.ReturnsAsync(valueId);

			var executor = new ValueSetCommandExecutor(Output, OrganizationServiceRepositoryMock.Object, SolutionRepositoryMock.Object, EnvironmentVariableRepositoryMock.Object);
			var result = await executor.ExecuteAsync(new ValueSetCommand { SchemaName = definition.schemaname, Value = "current" }, CancellationToken.None);

			Assert.IsTrue(result.IsSuccess, result.ErrorMessage);
			Assert.AreEqual(valueId, result["Id"]);
			SolutionRepositoryMock.Verify(repository => repository.GetByUniqueNameAsync(It.IsAny<Microsoft.PowerPlatform.Dataverse.Client.IOrganizationServiceAsync2>(), It.IsAny<string>()), Times.Never);
		}

		[TestMethod]
		public async Task ExecuteAsync_FailsWhenDefinitionIsMissing()
		{
			EnvironmentVariableRepositoryMock
				.Setup(repository => repository.GetDefinitionBySchemaNameAsync(OrganizationServiceMock.Object, "missing"))
				.ReturnsAsync((EnvironmentVariableDefinition?)null);

			var executor = new ValueSetCommandExecutor(Output, OrganizationServiceRepositoryMock.Object, SolutionRepositoryMock.Object, EnvironmentVariableRepositoryMock.Object);
			var result = await executor.ExecuteAsync(new ValueSetCommand { SchemaName = "missing", Value = "value" }, CancellationToken.None);

			Assert.IsFalse(result.IsSuccess);
			EnvironmentVariableRepositoryMock.Verify(repository => repository.SetValueAsync(It.IsAny<Microsoft.PowerPlatform.Dataverse.Client.IOrganizationServiceAsync2>(), It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
		}
	}
}