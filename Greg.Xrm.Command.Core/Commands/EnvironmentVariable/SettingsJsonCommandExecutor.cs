using System.Globalization;
using System.ServiceModel;
using Greg.Xrm.Command.Model;
using Greg.Xrm.Command.Services.Connection;
using Greg.Xrm.Command.Services.Output;
using Microsoft.Xrm.Sdk;
using Newtonsoft.Json;

namespace Greg.Xrm.Command.Commands.EnvironmentVariable
{
	public class SettingsJsonCommandExecutor(
		IOutput output,
		IOrganizationServiceRepository organizationServiceRepository,
		ISolutionRepository solutionRepository,
		IEnvironmentVariableRepository environmentVariableRepository)
		: EnvironmentVariableCommandExecutorBase(output, organizationServiceRepository, solutionRepository, environmentVariableRepository), ICommandExecutor<SettingsJsonCommand>
	{
		public async Task<CommandResult> ExecuteAsync(SettingsJsonCommand command, CancellationToken cancellationToken)
		{
			var crm = await OrganizationServiceRepository.GetCurrentConnectionAsync();
			try
			{
				var definition = await EnvironmentVariableRepository.GetDefinitionBySchemaNameAsync(crm, command.SchemaName!);
				if (definition == null) return CommandResult.Fail($"Environment variable '{command.SchemaName}' was not found.");

				object payload;
				switch (command.Format)
				{
					case SettingsJsonFormat.Deployment:
						payload = new DeploymentSettingsEntry(definition.schemaname, command.Value ?? string.Empty);
						break;
					case SettingsJsonFormat.Pac:
						var languageCode = await EnvironmentVariableRepository.GetOrganizationLanguageCodeAsync(crm, cancellationToken);
						var localizedName = languageCode.HasValue
							? new Dictionary<string, string> { [languageCode.Value.ToString(CultureInfo.InvariantCulture)] = definition.displayname }
							: new Dictionary<string, string>();
						payload = new PacSettingsEntry(
							definition.schemaname,
							command.Value ?? string.Empty,
							definition.defaultvalue,
							new PacSettingsName(definition.displayname, localizedName),
							definition.type?.Value ?? 100000000,
							definition.isrequired);
						break;
					default:
						return CommandResult.Fail($"Unsupported settings JSON format '{(int)command.Format}'.");
				}

				Output.WriteRawLine(JsonConvert.SerializeObject(payload, Formatting.Indented));
				return CommandResult.Success();
			}
			catch (FaultException<OrganizationServiceFault> ex)
			{
				return CommandResult.Fail($"Could not generate settings JSON for '{command.SchemaName}': {ex.Message}", ex);
			}
		}

		private sealed record DeploymentSettingsEntry(string SchemaName, string Value);
		private sealed record PacSettingsEntry(string SchemaName, string Value, string? DefaultValue, PacSettingsName Name, int TypeId, bool IsRequired);
		private sealed record PacSettingsName(string Default, IReadOnlyDictionary<string, string> ByLcid);
	}
}