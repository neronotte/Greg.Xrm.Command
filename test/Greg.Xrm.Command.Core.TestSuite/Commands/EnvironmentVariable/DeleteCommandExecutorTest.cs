using Greg.Xrm.Command.Model;

namespace Greg.Xrm.Command.Commands.EnvironmentVariable
{
	[TestClass]
	public class DeleteCommandExecutorTest : EnvironmentVariableCommandExecutorTestBase
	{
		[TestMethod]
		public async Task ExecuteAsync_DeletesDefinition()
		{
			var definition = CreateDefinition();
			EnvironmentVariableRepositoryMock
				.Setup(repository => repository.GetDefinitionBySchemaNameAsync(OrganizationServiceMock.Object, definition.schemaname))
				.ReturnsAsync(definition);
			EnvironmentVariableRepositoryMock
				.Setup(repository => repository.DeleteDefinitionAsync(OrganizationServiceMock.Object, definition.Id, It.IsAny<CancellationToken>()))
				.Returns(Task.CompletedTask);

			var executor = new DeleteCommandExecutor(Output, OrganizationServiceRepositoryMock.Object, SolutionRepositoryMock.Object, EnvironmentVariableRepositoryMock.Object);
			var result = await executor.ExecuteAsync(new DeleteCommand { SchemaName = definition.schemaname }, CancellationToken.None);

			Assert.IsTrue(result.IsSuccess, result.ErrorMessage);
			EnvironmentVariableRepositoryMock.Verify(repository => repository.DeleteDefinitionAsync(OrganizationServiceMock.Object, definition.Id, It.IsAny<CancellationToken>()), Times.Once);
		}

		[TestMethod]
		public async Task ExecuteAsync_FailsWhenDefinitionIsMissing()
		{
			EnvironmentVariableRepositoryMock
				.Setup(repository => repository.GetDefinitionBySchemaNameAsync(OrganizationServiceMock.Object, "missing"))
				.ReturnsAsync((EnvironmentVariableDefinition?)null);

			var executor = new DeleteCommandExecutor(Output, OrganizationServiceRepositoryMock.Object, SolutionRepositoryMock.Object, EnvironmentVariableRepositoryMock.Object);
			var result = await executor.ExecuteAsync(new DeleteCommand { SchemaName = "missing" }, CancellationToken.None);

			Assert.IsFalse(result.IsSuccess);
			EnvironmentVariableRepositoryMock.Verify(repository => repository.DeleteDefinitionAsync(It.IsAny<Microsoft.PowerPlatform.Dataverse.Client.IOrganizationServiceAsync2>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
		}
	}
}