using Microsoft.PowerPlatform.Dataverse.Client;

namespace Greg.Xrm.Command.Model
{
	public interface IEnvironmentVariableRepository
	{
		Task<IReadOnlyList<EnvironmentVariableDefinition>> GetDefinitionsAsync(IOrganizationServiceAsync2 crm, Guid? solutionId = null);
		Task<EnvironmentVariableDefinition?> GetDefinitionBySchemaNameAsync(IOrganizationServiceAsync2 crm, string schemaName);
		Task<Guid> CreateDefinitionAsync(IOrganizationServiceAsync2 crm, string schemaName, string displayName, string? description, int type, string? defaultValue, bool isRequired, string solutionUniqueName, CancellationToken cancellationToken);
		Task UpdateDefinitionAsync(IOrganizationServiceAsync2 crm, Guid definitionId, string? displayName, string? description, string? defaultValue, bool? isRequired, string solutionUniqueName, CancellationToken cancellationToken);
		Task DeleteDefinitionAsync(IOrganizationServiceAsync2 crm, Guid definitionId, CancellationToken cancellationToken);
		Task<IReadOnlyList<EnvironmentVariableValue>> GetValuesAsync(IOrganizationServiceAsync2 crm, Guid definitionId, CancellationToken cancellationToken);
		Task<Guid> SetValueAsync(IOrganizationServiceAsync2 crm, Guid definitionId, string schemaName, string value, CancellationToken cancellationToken);
		Task<bool> ClearValueAsync(IOrganizationServiceAsync2 crm, Guid definitionId, CancellationToken cancellationToken);
		Task<int?> GetOrganizationLanguageCodeAsync(IOrganizationServiceAsync2 crm, CancellationToken cancellationToken);
	}
}