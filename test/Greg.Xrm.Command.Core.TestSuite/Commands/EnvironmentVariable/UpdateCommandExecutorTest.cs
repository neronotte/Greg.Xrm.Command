using Greg.Xrm.Command.Model;
using Microsoft.Crm.Sdk.Messages;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;

namespace Greg.Xrm.Command.Commands.EnvironmentVariable
{
	[TestClass]
	public class UpdateCommandExecutorTest : EnvironmentVariableCommandExecutorTestBase
	{
		[TestMethod]
		public async Task ExecuteAsync_UpdatesDefinitionAndAddsItToSolution()
		{
			SetupSolution();
			OrganizationServiceRepositoryMock.Setup(repository => repository.GetCurrentDefaultSolutionAsync()).ReturnsAsync("TestSolution");
			var definition = CreateDefinition();
			EnvironmentVariableRepositoryMock
				.Setup(repository => repository.GetDefinitionBySchemaNameAsync(OrganizationServiceMock.Object, definition.schemaname))
				.ReturnsAsync(definition);
			EnvironmentVariableRepositoryMock
				.Setup(repository => repository.UpdateDefinitionAsync(OrganizationServiceMock.Object, definition.Id, "Updated", null, null, null, "TestSolution", It.IsAny<CancellationToken>()))
				.Returns(Task.CompletedTask);

			var executor = new UpdateCommandExecutor(Output, OrganizationServiceRepositoryMock.Object, SolutionRepositoryMock.Object, EnvironmentVariableRepositoryMock.Object);
			var result = await executor.ExecuteAsync(new UpdateCommand { SchemaName = definition.schemaname, DisplayName = "Updated" }, CancellationToken.None);

			Assert.IsTrue(result.IsSuccess, result.ErrorMessage);
			EnvironmentVariableRepositoryMock.Verify(repository => repository.UpdateDefinitionAsync(OrganizationServiceMock.Object, definition.Id, "Updated", null, null, null, "TestSolution", It.IsAny<CancellationToken>()), Times.Once);
		}

		[TestMethod]
		public async Task ExecuteAsync_FailsWhenDefinitionIsMissing()
		{
			SetupSolution();
			OrganizationServiceRepositoryMock.Setup(repository => repository.GetCurrentDefaultSolutionAsync()).ReturnsAsync("TestSolution");
			EnvironmentVariableRepositoryMock
				.Setup(repository => repository.GetDefinitionBySchemaNameAsync(OrganizationServiceMock.Object, "missing"))
				.ReturnsAsync((EnvironmentVariableDefinition?)null);

			var executor = new UpdateCommandExecutor(Output, OrganizationServiceRepositoryMock.Object, SolutionRepositoryMock.Object, EnvironmentVariableRepositoryMock.Object);
			var result = await executor.ExecuteAsync(new UpdateCommand { SchemaName = "missing", DisplayName = "Updated" }, CancellationToken.None);

			Assert.IsFalse(result.IsSuccess);
			EnvironmentVariableRepositoryMock.Verify(repository => repository.UpdateDefinitionAsync(It.IsAny<Microsoft.PowerPlatform.Dataverse.Client.IOrganizationServiceAsync2>(), It.IsAny<Guid>(), It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<bool?>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
		}
	}
}