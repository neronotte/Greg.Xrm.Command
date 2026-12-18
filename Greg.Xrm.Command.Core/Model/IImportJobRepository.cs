using Microsoft.PowerPlatform.Dataverse.Client;

namespace Greg.Xrm.Command.Model
{
	public interface IImportJobRepository
	{
		Task<ImportJob?> GetLatestAsync(IOrganizationServiceAsync2 crm, string? solutionName, CancellationToken cancellationToken, int skip = 0);
		Task<ImportJob> GetByIdAsync(IOrganizationServiceAsync2 crm, Guid id, CancellationToken cancellationToken);
	}
}
