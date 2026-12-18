using Microsoft.PowerPlatform.Dataverse.Client;

namespace Greg.Xrm.Command.Model
{
	public interface ISolutionHistoryRepository
	{
		Task<IReadOnlyList<SolutionHistory>> GetAsync(IOrganizationServiceAsync2 crm, string? solutionName, int skip, int take, CancellationToken cancellationToken);
	}
}
