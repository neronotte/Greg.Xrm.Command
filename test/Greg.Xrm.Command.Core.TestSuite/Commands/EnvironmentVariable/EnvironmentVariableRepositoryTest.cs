using Greg.Xrm.Command.Model;
using Microsoft.PowerPlatform.Dataverse.Client;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Messages;
using Microsoft.Xrm.Sdk.Query;
using System.Collections.Concurrent;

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
			var expectedId = Guid.NewGuid();
			var crm = new Mock<IOrganizationServiceAsync2>();
			crm.Setup(service => service.CreateAsync(It.IsAny<Entity>(), It.IsAny<CancellationToken>()))
				.Callback<Entity, CancellationToken>((entity, _) => capturedEntity = entity)
				.ReturnsAsync(expectedId);

			var repository = new EnvironmentVariableRepository();
			var result = await repository.CreateDefinitionAsync(crm.Object, "ava_Variable", "Variable", "Description", 100000003, "{}", true, CancellationToken.None);

			Assert.AreEqual(expectedId, result);
			Assert.IsNotNull(capturedEntity);
			Assert.AreEqual("ava_Variable", capturedEntity["schemaname"]);
			Assert.AreEqual("Variable", capturedEntity["displayname"]);
			Assert.AreEqual("Description", capturedEntity["description"]);
			Assert.AreEqual(100000003, ((OptionSetValue)capturedEntity["type"]).Value);
			Assert.AreEqual("{}", capturedEntity["defaultvalue"]);
			Assert.AreEqual(true, capturedEntity["isrequired"]);
		}

		[TestMethod]
		public async Task SetValueAsyncCreatesValueWhenNoneExists()
		{
			var definitionId = Guid.NewGuid();
			Entity? capturedEntity = null;
			var crm = new Mock<IOrganizationServiceAsync2>();
			crm.Setup(service => service.RetrieveMultipleAsync(It.IsAny<QueryExpression>()))
				.ReturnsAsync(new EntityCollection());
			crm.Setup(service => service.ExecuteAsync(It.IsAny<OrganizationRequest>(), It.IsAny<CancellationToken>()))
				.Callback<OrganizationRequest, CancellationToken>((request, _) => capturedEntity = ((UpsertRequest)request).Target)
				.ReturnsAsync((OrganizationRequest request, CancellationToken _) =>
				{
					var target = ((UpsertRequest)request).Target;
					var response = new UpsertResponse();
					response.Results["Target"] = new EntityReference(EnvironmentVariableValue.LogicalName, target.Id);
					return response;
				});

			var repository = new EnvironmentVariableRepository();
			var result = await repository.SetValueAsync(crm.Object, definitionId, "ava_Variable", "new value", CancellationToken.None);

			Assert.IsNotNull(capturedEntity);
			Assert.AreEqual(EnvironmentVariableValue.LogicalName, capturedEntity.LogicalName);
			Assert.AreEqual(result, capturedEntity.Id);
			Assert.AreNotEqual(definitionId, capturedEntity.Id);
			Assert.AreEqual("ava_Variable", capturedEntity["schemaname"]);
			Assert.AreEqual("new value", capturedEntity["value"]);
			Assert.AreEqual(definitionId, ((EntityReference)capturedEntity["environmentvariabledefinitionid"]).Id);
		}

		[TestMethod]
		public async Task SetValueAsyncConcurrentFirstWritesUseSameUpsertId()
		{
			var definitionId = Guid.NewGuid();
			var targets = new ConcurrentBag<Entity>();
			var crm = new Mock<IOrganizationServiceAsync2>();
			crm.Setup(service => service.RetrieveMultipleAsync(It.IsAny<QueryExpression>()))
				.ReturnsAsync(new EntityCollection());
			crm.Setup(service => service.ExecuteAsync(It.IsAny<OrganizationRequest>(), It.IsAny<CancellationToken>()))
				.ReturnsAsync((OrganizationRequest request, CancellationToken _) =>
				{
					var target = ((UpsertRequest)request).Target;
					targets.Add(target);
					var response = new UpsertResponse();
					response.Results["Target"] = new EntityReference(EnvironmentVariableValue.LogicalName, target.Id);
					return response;
				});

			var repository = new EnvironmentVariableRepository();
			var results = await Task.WhenAll(
				repository.SetValueAsync(crm.Object, definitionId, "ava_Variable", "first", CancellationToken.None),
				repository.SetValueAsync(crm.Object, definitionId, "ava_Variable", "second", CancellationToken.None));

			Assert.AreEqual(1, results.Distinct().Count());
			Assert.AreNotEqual(definitionId, results[0]);
			Assert.AreEqual(2, targets.Count);
			Assert.IsTrue(targets.All(target => target.Id == results[0]));
			Assert.IsTrue(targets.All(target => target.GetAttributeValue<string>("schemaname") == "ava_Variable"));
			crm.Verify(service => service.ExecuteAsync(It.IsAny<OrganizationRequest>(), It.IsAny<CancellationToken>()), Times.Exactly(2));
			crm.Verify(service => service.CreateAsync(It.IsAny<Entity>(), It.IsAny<CancellationToken>()), Times.Never);
		}

		[TestMethod]
		public async Task SetValueAsyncUpdatesExistingValue()
		{
			var valueId = Guid.NewGuid();
			var definitionId = Guid.NewGuid();
			Entity? capturedEntity = null;
			var existingValue = new Entity(EnvironmentVariableValue.LogicalName)
			{
				Id = valueId,
				["value"] = "old value",
				["environmentvariabledefinitionid"] = new EntityReference(EnvironmentVariableDefinition.LogicalName, definitionId)
			};
			var crm = new Mock<IOrganizationServiceAsync2>();
			crm.Setup(service => service.RetrieveMultipleAsync(It.IsAny<QueryExpression>()))
				.ReturnsAsync(new EntityCollection([existingValue]));
			crm.Setup(service => service.UpdateAsync(It.IsAny<Entity>(), It.IsAny<CancellationToken>()))
				.Callback<Entity, CancellationToken>((entity, _) => capturedEntity = entity)
				.Returns(Task.CompletedTask);

			var repository = new EnvironmentVariableRepository();
			var result = await repository.SetValueAsync(crm.Object, definitionId, "ava_Variable", "updated", CancellationToken.None);

			Assert.AreEqual(valueId, result);
			Assert.IsNotNull(capturedEntity);
			Assert.AreEqual(valueId, capturedEntity.Id);
			Assert.AreEqual("updated", capturedEntity["value"]);
		}

		[TestMethod]
		public async Task ClearValueAsyncDeletesExistingCurrentValue()
		{
			var valueId = Guid.NewGuid();
			var definitionId = Guid.NewGuid();
			var existingValue = new Entity(EnvironmentVariableValue.LogicalName)
			{
				Id = valueId,
				["value"] = "current",
				["environmentvariabledefinitionid"] = new EntityReference(EnvironmentVariableDefinition.LogicalName, definitionId)
			};
			var crm = new Mock<IOrganizationServiceAsync2>();
			crm.Setup(service => service.RetrieveMultipleAsync(It.IsAny<QueryExpression>(), It.IsAny<CancellationToken>()))
				.ReturnsAsync(new EntityCollection([existingValue]));
			crm.Setup(service => service.DeleteAsync(EnvironmentVariableValue.LogicalName, valueId, It.IsAny<CancellationToken>()))
				.Returns(Task.CompletedTask);

			var repository = new EnvironmentVariableRepository();
			var result = await repository.ClearValueAsync(crm.Object, definitionId, CancellationToken.None);

			Assert.IsTrue(result);
			crm.Verify(service => service.DeleteAsync(EnvironmentVariableValue.LogicalName, valueId, It.IsAny<CancellationToken>()), Times.Once);
		}

		[TestMethod]
		public async Task ClearValueAsyncDeletesValuesFromAllPages()
		{
			var definitionId = Guid.NewGuid();
			var firstId = Guid.NewGuid();
			var secondId = Guid.NewGuid();
			var firstPage = new EntityCollection([new Entity(EnvironmentVariableValue.LogicalName, firstId)])
			{
				MoreRecords = true,
				PagingCookie = "page-cookie"
			};
			var secondPage = new EntityCollection([new Entity(EnvironmentVariableValue.LogicalName, secondId)]);
			var requests = new List<(int PageNumber, string? Cookie)>();
			using var cancellation = new CancellationTokenSource();
			var crm = new Mock<IOrganizationServiceAsync2>();
			crm.Setup(service => service.RetrieveMultipleAsync(It.IsAny<QueryExpression>()))
				.ReturnsAsync(firstPage);
			crm.Setup(service => service.RetrieveMultipleAsync(It.IsAny<QueryExpression>(), cancellation.Token))
				.ReturnsAsync((QueryBase query, CancellationToken _) =>
				{
					var expression = (QueryExpression)query;
					Assert.AreEqual(EnvironmentVariableValue.LogicalName, expression.EntityName);
					Assert.IsNull(expression.TopCount);
					Assert.IsTrue(expression.Criteria.Conditions.Any(condition => condition.AttributeName == "environmentvariabledefinitionid" && Equals(condition.Values[0], definitionId)));
					requests.Add((expression.PageInfo.PageNumber, expression.PageInfo.PagingCookie));
					return expression.PageInfo.PageNumber == 1 ? firstPage : secondPage;
				});
			crm.Setup(service => service.DeleteAsync(EnvironmentVariableValue.LogicalName, It.IsAny<Guid>(), cancellation.Token))
				.Returns(Task.CompletedTask);

			var result = await new EnvironmentVariableRepository().ClearValueAsync(crm.Object, definitionId, cancellation.Token);

			Assert.IsTrue(result);
			CollectionAssert.AreEqual(new[] { (1, (string?)null), (2, (string?)"page-cookie") }, requests);
			crm.Verify(service => service.DeleteAsync(EnvironmentVariableValue.LogicalName, firstId, cancellation.Token), Times.Once);
			crm.Verify(service => service.DeleteAsync(EnvironmentVariableValue.LogicalName, secondId, cancellation.Token), Times.Once);
		}

		[TestMethod]
		public async Task ClearValueAsyncReturnsFalseWhenNoValuesExist()
		{
			var crm = new Mock<IOrganizationServiceAsync2>();
			crm.Setup(service => service.RetrieveMultipleAsync(It.IsAny<QueryExpression>(), It.IsAny<CancellationToken>()))
				.ReturnsAsync(new EntityCollection());

			var result = await new EnvironmentVariableRepository().ClearValueAsync(crm.Object, Guid.NewGuid(), CancellationToken.None);

			Assert.IsFalse(result);
			crm.Verify(service => service.DeleteAsync(It.IsAny<string>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
		}

		[TestMethod]
		public async Task ClearValueAsyncPropagatesDeleteFailure()
		{
			var valueId = Guid.NewGuid();
			var crm = new Mock<IOrganizationServiceAsync2>();
			crm.Setup(service => service.RetrieveMultipleAsync(It.IsAny<QueryExpression>(), It.IsAny<CancellationToken>()))
				.ReturnsAsync(new EntityCollection([new Entity(EnvironmentVariableValue.LogicalName, valueId)]));
			crm.Setup(service => service.DeleteAsync(EnvironmentVariableValue.LogicalName, valueId, It.IsAny<CancellationToken>()))
				.ThrowsAsync(new InvalidOperationException("Cannot delete managed value"));

			await Assert.ThrowsExactlyAsync<InvalidOperationException>(() =>
				new EnvironmentVariableRepository().ClearValueAsync(crm.Object, Guid.NewGuid(), CancellationToken.None));
		}
	}
}