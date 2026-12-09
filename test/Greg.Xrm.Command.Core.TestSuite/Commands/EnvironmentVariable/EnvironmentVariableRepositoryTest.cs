using Greg.Xrm.Command.Model;
using Microsoft.PowerPlatform.Dataverse.Client;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Messages;
using Microsoft.Xrm.Sdk.Query;

namespace Greg.Xrm.Command.Commands.EnvironmentVariable
{
	[TestClass]
	public class EnvironmentVariableRepositoryTest
	{
		[TestMethod]
		public async Task GetDefinitionsAsync_FiltersBySolutionAndMapsDefinitions()
		{
			var solutionId = Guid.NewGuid();
			QueryExpression? capturedQuery = null;
			var entity = new Entity(EnvironmentVariableDefinition.LogicalName)
			{
				Id = Guid.NewGuid(),
				["schemaname"] = "ava_Variable",
				["displayname"] = "Variable",
				["type"] = new OptionSetValue(100000003),
				["isrequired"] = true
			};
			var crm = new Mock<IOrganizationServiceAsync2>();
			crm.Setup(service => service.RetrieveMultipleAsync(It.IsAny<QueryExpression>(), It.IsAny<CancellationToken>()))
				.Callback<QueryBase, CancellationToken>((query, _) => capturedQuery = (QueryExpression)query)
				.ReturnsAsync(new EntityCollection([entity]));

			var repository = new EnvironmentVariableRepository();
			var result = await repository.GetDefinitionsAsync(crm.Object, solutionId);

			Assert.AreEqual(1, result.Count);
			Assert.AreEqual("ava_Variable", result[0].schemaname);
			Assert.AreEqual("Variable", result[0].displayname);
			Assert.AreEqual(100000003, result[0].type.Value);
			Assert.IsTrue(result[0].isrequired);
			Assert.IsNotNull(capturedQuery);
			Assert.AreEqual("solutioncomponent", capturedQuery.LinkEntities.Single().LinkToEntityName);
			Assert.IsTrue(capturedQuery.LinkEntities.Single().LinkCriteria.Conditions.Any(condition => condition.AttributeName == "solutionid" && Equals(condition.Values[0], solutionId)));
		}

		[TestMethod]
		public async Task GetDefinitionsAsync_RetrievesAllPages()
		{
			var firstPage = new EntityCollection([new Entity(EnvironmentVariableDefinition.LogicalName) { ["schemaname"] = "ava_First" }])
			{
				MoreRecords = true,
				PagingCookie = "page-cookie"
			};
			var secondPage = new EntityCollection([new Entity(EnvironmentVariableDefinition.LogicalName) { ["schemaname"] = "ava_Second" }]);
			var requests = new List<(int PageNumber, string? Cookie)>();
			var crm = new Mock<IOrganizationServiceAsync2>();
			crm.Setup(service => service.RetrieveMultipleAsync(It.IsAny<QueryExpression>(), It.IsAny<CancellationToken>()))
				.ReturnsAsync((QueryBase query, CancellationToken _) =>
				{
					var pageInfo = ((QueryExpression)query).PageInfo;
					requests.Add((pageInfo.PageNumber, pageInfo.PagingCookie));
					return pageInfo.PageNumber == 1 ? firstPage : secondPage;
				});

			var repository = new EnvironmentVariableRepository();
			var result = await repository.GetDefinitionsAsync(crm.Object);

			CollectionAssert.AreEqual(new[] { "ava_First", "ava_Second" }, result.Select(definition => definition.schemaname).ToArray());
			CollectionAssert.AreEqual(new[] { (1, (string?)null), (2, (string?)"page-cookie") }, requests);
		}

		[TestMethod]
		public async Task CreateDefinitionAsyncWritesDefinitionFields()
		{
			Entity? capturedEntity = null;
			CreateRequest? capturedRequest = null;
			var expectedId = Guid.NewGuid();
			var crm = new Mock<IOrganizationServiceAsync2>();
			crm.Setup(service => service.ExecuteAsync(It.IsAny<OrganizationRequest>(), It.IsAny<CancellationToken>()))
				.Callback<OrganizationRequest, CancellationToken>((request, _) =>
				{
					capturedRequest = (CreateRequest)request;
					capturedEntity = capturedRequest.Target;
				})
				.ReturnsAsync(() =>
				{
					var response = new CreateResponse();
					response.Results["id"] = expectedId;
					return response;
				});

			var repository = new EnvironmentVariableRepository();
			var result = await repository.CreateDefinitionAsync(crm.Object, "ava_Variable", "Variable", "Description", 100000003, "{}", true, "TestSolution", CancellationToken.None);

			Assert.AreEqual(expectedId, result);
			Assert.IsNotNull(capturedRequest);
			Assert.AreEqual("TestSolution", capturedRequest.Parameters["SolutionUniqueName"]);
			Assert.IsNotNull(capturedEntity);
			Assert.AreEqual("ava_Variable", capturedEntity["schemaname"]);
			Assert.AreEqual("Variable", capturedEntity["displayname"]);
			Assert.AreEqual("Description", capturedEntity["description"]);
			Assert.AreEqual(100000003, ((OptionSetValue)capturedEntity["type"]).Value);
			Assert.AreEqual("{}", capturedEntity["defaultvalue"]);
			Assert.AreEqual(true, capturedEntity["isrequired"]);
		}

		[TestMethod]
		public async Task UpdateDefinitionAsyncAssociatesUpdateWithSolutionInSameRequest()
		{
			UpdateRequest? capturedRequest = null;
			var definitionId = Guid.NewGuid();
			var crm = new Mock<IOrganizationServiceAsync2>();
			crm.Setup(service => service.ExecuteAsync(It.IsAny<OrganizationRequest>(), It.IsAny<CancellationToken>()))
				.Callback<OrganizationRequest, CancellationToken>((request, _) => capturedRequest = (UpdateRequest)request)
				.ReturnsAsync(new UpdateResponse());

			await new EnvironmentVariableRepository().UpdateDefinitionAsync(
				crm.Object, definitionId, "Updated", null, null, null, "TestSolution", CancellationToken.None);

			Assert.IsNotNull(capturedRequest);
			Assert.AreEqual(definitionId, capturedRequest.Target.Id);
			Assert.AreEqual("TestSolution", capturedRequest.Parameters["SolutionUniqueName"]);
			Assert.AreEqual("Updated", capturedRequest.Target["displayname"]);
		}

		[TestMethod]
		public async Task GetValueAsyncReturnsFirstAssociatedRow()
		{
			var definitionId = Guid.NewGuid();
			QueryExpression? capturedQuery = null;
			var crm = new Mock<IOrganizationServiceAsync2>();
			crm.Setup(service => service.RetrieveMultipleAsync(It.IsAny<QueryExpression>(), It.IsAny<CancellationToken>()))
				.Callback<QueryBase, CancellationToken>((query, _) => capturedQuery = (QueryExpression)query)
				.ReturnsAsync(new EntityCollection([new Entity(EnvironmentVariableValue.LogicalName) { Id = Guid.NewGuid(), ["value"] = "current" }]));

			var value = await new EnvironmentVariableRepository().GetValueAsync(crm.Object, definitionId, CancellationToken.None);

			Assert.AreEqual("current", value?.value);
			Assert.IsNotNull(capturedQuery);
			Assert.IsTrue(capturedQuery.Criteria.Conditions.Any(condition => condition.AttributeName == "environmentvariabledefinitionid" && Equals(condition.Values[0], definitionId)));
		}

		[TestMethod]
		public async Task SetValueAsyncCreatesValueWhenNoneExists()
		{
			var definitionId = Guid.NewGuid();
			var expectedId = Guid.NewGuid();
			Entity? capturedEntity = null;
			var crm = new Mock<IOrganizationServiceAsync2>();
			crm.Setup(service => service.RetrieveMultipleAsync(It.IsAny<QueryExpression>(), It.IsAny<CancellationToken>()))
				.ReturnsAsync(new EntityCollection());
			crm.Setup(service => service.CreateAsync(It.IsAny<Entity>(), It.IsAny<CancellationToken>()))
				.Callback<Entity, CancellationToken>((entity, _) => capturedEntity = entity)
				.ReturnsAsync(expectedId);

			var result = await new EnvironmentVariableRepository().SetValueAsync(crm.Object, definitionId, "ava_Variable", "new value", CancellationToken.None);

			Assert.AreEqual(expectedId, result);
			Assert.IsNotNull(capturedEntity);
			Assert.AreEqual(EnvironmentVariableValue.LogicalName, capturedEntity.LogicalName);
			Assert.AreEqual("ava_Variable", capturedEntity["schemaname"]);
			Assert.AreEqual("new value", capturedEntity["value"]);
			Assert.AreEqual(definitionId, ((EntityReference)capturedEntity["environmentvariabledefinitionid"]).Id);
		}

		[TestMethod]
		public async Task SetValueAsyncUpdatesExistingValue()
		{
			var valueId = Guid.NewGuid();
			Entity? capturedEntity = null;
			var crm = new Mock<IOrganizationServiceAsync2>();
			crm.Setup(service => service.RetrieveMultipleAsync(It.IsAny<QueryExpression>(), It.IsAny<CancellationToken>()))
				.ReturnsAsync(new EntityCollection([new Entity(EnvironmentVariableValue.LogicalName) { Id = valueId, ["value"] = "old value" }]));
			crm.Setup(service => service.UpdateAsync(It.IsAny<Entity>(), It.IsAny<CancellationToken>()))
				.Callback<Entity, CancellationToken>((entity, _) => capturedEntity = entity)
				.Returns(Task.CompletedTask);

			var result = await new EnvironmentVariableRepository().SetValueAsync(crm.Object, Guid.NewGuid(), "ava_Variable", "updated", CancellationToken.None);

			Assert.AreEqual(valueId, result);
			Assert.IsNotNull(capturedEntity);
			Assert.AreEqual(valueId, capturedEntity.Id);
			Assert.AreEqual("updated", capturedEntity["value"]);
			crm.Verify(service => service.CreateAsync(It.IsAny<Entity>(), It.IsAny<CancellationToken>()), Times.Never);
		}

		[TestMethod]
		public async Task ClearValueAsyncDeletesExistingValue()
		{
			var valueId = Guid.NewGuid();
			var crm = new Mock<IOrganizationServiceAsync2>();
			crm.Setup(service => service.RetrieveMultipleAsync(It.IsAny<QueryExpression>(), It.IsAny<CancellationToken>()))
				.ReturnsAsync(new EntityCollection([new Entity(EnvironmentVariableValue.LogicalName) { Id = valueId, ["value"] = "current" }]));
			crm.Setup(service => service.DeleteAsync(EnvironmentVariableValue.LogicalName, valueId, It.IsAny<CancellationToken>()))
				.Returns(Task.CompletedTask);

			var result = await new EnvironmentVariableRepository().ClearValueAsync(crm.Object, Guid.NewGuid(), CancellationToken.None);

			Assert.IsTrue(result);
			crm.Verify(service => service.DeleteAsync(EnvironmentVariableValue.LogicalName, valueId, It.IsAny<CancellationToken>()), Times.Once);
		}

		[TestMethod]
		public async Task ClearValueAsyncReturnsFalseWhenNoValueExists()
		{
			var crm = new Mock<IOrganizationServiceAsync2>();
			crm.Setup(service => service.RetrieveMultipleAsync(It.IsAny<QueryExpression>(), It.IsAny<CancellationToken>()))
				.ReturnsAsync(new EntityCollection());

			var result = await new EnvironmentVariableRepository().ClearValueAsync(crm.Object, Guid.NewGuid(), CancellationToken.None);

			Assert.IsFalse(result);
			crm.Verify(service => service.DeleteAsync(It.IsAny<string>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
		}
	}
}
