using System.Security.Cryptography;
using System.Text;
using Microsoft.PowerPlatform.Dataverse.Client;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Messages;
using Microsoft.Xrm.Sdk.Query;

namespace Greg.Xrm.Command.Model
{
	public class EnvironmentVariableRepository : IEnvironmentVariableRepository
	{
		private static readonly string[] DefinitionColumns =
		[
			"schemaname",
			"displayname",
			"description",
			"defaultvalue",
			"type",
			"isrequired"
		];

		public async Task<IReadOnlyList<EnvironmentVariableDefinition>> GetDefinitionsAsync(IOrganizationServiceAsync2 crm, Guid? solutionId = null)
		{
			var query = new QueryExpression(EnvironmentVariableDefinition.LogicalName)
			{
				ColumnSet = new ColumnSet(DefinitionColumns),
				NoLock = true
			};
			query.AddOrder("schemaname", OrderType.Ascending);

			if (solutionId.HasValue)
			{
				var componentLink = query.AddLink("solutioncomponent", "environmentvariabledefinitionid", "objectid");
				componentLink.LinkCriteria.AddCondition("solutionid", ConditionOperator.Equal, solutionId.Value);
				componentLink.LinkCriteria.AddCondition("componenttype", ConditionOperator.Equal, EnvironmentVariableDefinition.ComponentType);
			}

			return await crm.RetrieveAllAsync(query, entity => new EnvironmentVariableDefinition(entity));
		}

		public async Task<EnvironmentVariableDefinition?> GetDefinitionBySchemaNameAsync(IOrganizationServiceAsync2 crm, string schemaName)
		{
			var query = new QueryExpression(EnvironmentVariableDefinition.LogicalName)
			{
				ColumnSet = new ColumnSet(DefinitionColumns),
				NoLock = true,
				TopCount = 1
			};
			query.Criteria.AddCondition("schemaname", ConditionOperator.Equal, schemaName);

			var results = await crm.RetrieveMultipleAsync(query);
			var entity = results.Entities.FirstOrDefault();
			return entity == null ? null : new EnvironmentVariableDefinition(entity);
		}

		public async Task<Guid> CreateDefinitionAsync(IOrganizationServiceAsync2 crm, string schemaName, string displayName, string? description, int type, string? defaultValue, bool isRequired, CancellationToken cancellationToken)
		{
			var entity = new Entity(EnvironmentVariableDefinition.LogicalName)
			{
				["schemaname"] = schemaName,
				["displayname"] = displayName,
				["type"] = new OptionSetValue(type),
				["isrequired"] = isRequired
			};

			if (description != null) entity["description"] = description;
			if (defaultValue != null) entity["defaultvalue"] = defaultValue;

			return await crm.CreateAsync(entity, cancellationToken);
		}

		public async Task UpdateDefinitionAsync(IOrganizationServiceAsync2 crm, Guid definitionId, string? displayName, string? description, string? defaultValue, bool? isRequired, CancellationToken cancellationToken)
		{
			var entity = new Entity(EnvironmentVariableDefinition.LogicalName) { Id = definitionId };
			if (displayName != null) entity["displayname"] = displayName;
			if (description != null) entity["description"] = description;
			if (defaultValue != null) entity["defaultvalue"] = defaultValue;
			if (isRequired.HasValue) entity["isrequired"] = isRequired.Value;

			await crm.UpdateAsync(entity, cancellationToken);
		}

		public Task DeleteDefinitionAsync(IOrganizationServiceAsync2 crm, Guid definitionId, CancellationToken cancellationToken)
		{
			return crm.DeleteAsync(EnvironmentVariableDefinition.LogicalName, definitionId, cancellationToken);
		}

		public async Task<EnvironmentVariableValue?> GetValueAsync(IOrganizationServiceAsync2 crm, Guid definitionId)
		{
			var query = new QueryExpression(EnvironmentVariableValue.LogicalName)
			{
				ColumnSet = new ColumnSet("value", "environmentvariabledefinitionid"),
				NoLock = true,
				TopCount = 1
			};
			query.Criteria.AddCondition("environmentvariabledefinitionid", ConditionOperator.Equal, definitionId);

			var results = await crm.RetrieveMultipleAsync(query);
			var entity = results.Entities.FirstOrDefault();
			return entity == null ? null : new EnvironmentVariableValue(entity);
		}

		public async Task<Guid> SetValueAsync(IOrganizationServiceAsync2 crm, Guid definitionId, string schemaName, string value, CancellationToken cancellationToken)
		{
			var existing = await GetValueAsync(crm, definitionId);
			if (existing == null)
			{
				var entity = new Entity(EnvironmentVariableValue.LogicalName, CreateValueId(definitionId))
				{
					["schemaname"] = schemaName,
					["value"] = value,
					["environmentvariabledefinitionid"] = new EntityReference(EnvironmentVariableDefinition.LogicalName, definitionId)
				};
				var response = (UpsertResponse)await crm.ExecuteAsync(new UpsertRequest { Target = entity }, cancellationToken);
				return response.Target.Id;
			}

			var update = new Entity(EnvironmentVariableValue.LogicalName, existing.Id)
			{
				["value"] = value
			};
			await crm.UpdateAsync(update, cancellationToken);
			return existing.Id;
		}

		private static Guid CreateValueId(Guid definitionId)
		{
			var identity = Encoding.UTF8.GetBytes($"Greg.Xrm.Command.EnvironmentVariableValue:{definitionId:D}");
			var hash = SHA256.HashData(identity);
			var valueId = new Guid(hash.AsSpan(0, 16));
			if (valueId == definitionId)
			{
				hash[0] ^= 1;
				valueId = new Guid(hash.AsSpan(0, 16));
			}

			return valueId;
		}

		public async Task<bool> ClearValueAsync(IOrganizationServiceAsync2 crm, Guid definitionId, CancellationToken cancellationToken)
		{
			var query = new QueryExpression(EnvironmentVariableValue.LogicalName)
			{
				ColumnSet = new ColumnSet(false),
				NoLock = true
			};
			query.Criteria.AddCondition("environmentvariabledefinitionid", ConditionOperator.Equal, definitionId);

			var values = await crm.RetrieveAllAsync(query, entity => entity.Id, cancellationToken);
			foreach (var valueId in values)
			{
				await crm.DeleteAsync(EnvironmentVariableValue.LogicalName, valueId, cancellationToken);
			}
			return values.Length > 0;
		}

		public async Task<int?> GetOrganizationLanguageCodeAsync(IOrganizationServiceAsync2 crm, CancellationToken cancellationToken)
		{
			var query = new QueryExpression("organization")
			{
				ColumnSet = new ColumnSet("languagecode"),
				NoLock = true,
				TopCount = 1
			};
			var results = await crm.RetrieveMultipleAsync(query, cancellationToken);
			return results.Entities.FirstOrDefault()?.GetAttributeValue<int?>("languagecode");
		}
	}
}