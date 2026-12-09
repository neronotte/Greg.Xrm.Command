using Greg.Xrm.Command.Model;

namespace Greg.Xrm.Command.Commands.EnvironmentVariable
{
	[TestClass]
	public class ListCommandExecutorTest : EnvironmentVariableCommandExecutorTestBase
	{
		[TestMethod]
		public async Task ExecuteAsync_ListsDefinitionsAndReturnsCount()
		{
			var definitions = new[] { CreateDefinition(), CreateDefinition("ava_Second") };
			EnvironmentVariableRepositoryMock
				.Setup(repository => repository.GetDefinitionsAsync(OrganizationServiceMock.Object, null))
				.ReturnsAsync(definitions);

			var executor = new ListCommandExecutor(Output, OrganizationServiceRepositoryMock.Object, SolutionRepositoryMock.Object, EnvironmentVariableRepositoryMock.Object);
			var result = await executor.ExecuteAsync(new ListCommand(), CancellationToken.None);

			Assert.IsTrue(result.IsSuccess, result.ErrorMessage);
			Assert.AreEqual(2, result["Count"]);
		}

		[TestMethod]
		public async Task ExecuteAsync_FailsWhenRequestedSolutionIsMissing()
		{
			var executor = new ListCommandExecutor(Output, OrganizationServiceRepositoryMock.Object, SolutionRepositoryMock.Object, EnvironmentVariableRepositoryMock.Object);
			var result = await executor.ExecuteAsync(new ListCommand { SolutionName = "Missing" }, CancellationToken.None);

			Assert.IsFalse(result.IsSuccess);
			EnvironmentVariableRepositoryMock.Verify(repository => repository.GetDefinitionsAsync(It.IsAny<Microsoft.PowerPlatform.Dataverse.Client.IOrganizationServiceAsync2>(), It.IsAny<Guid?>()), Times.Never);
		}
	}
}