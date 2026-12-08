using System.ComponentModel.DataAnnotations;
using Greg.Xrm.Command.Parsing;
using Greg.Xrm.Command.Services;

namespace Greg.Xrm.Command.Commands.EnvironmentVariable
{
	public enum SettingsJsonFormat
	{
		Pac,
		Deployment
	}

	[Command("envvar", "settingsJson", HelpText = "Generates a settings JSON object for one environment variable.")]
	public class SettingsJsonCommand : ICanProvideUsageExample, IValidatableObject
	{
		[Option("schemaName", "sn", Order = 1, HelpText = "Schema name of the environment variable.")]
		[Required]
		public string? SchemaName { get; set; }

		[Option("format", "f", Order = 2, HelpText = "Output shape: Pac for extended metadata or Deployment for SchemaName and Value.", DefaultValue = SettingsJsonFormat.Pac)]
		public SettingsJsonFormat Format { get; set; } = SettingsJsonFormat.Pac;

		[Option("value", "v", Order = 3, HelpText = "Target environment value to include. Defaults to an empty string.")]
		public string? Value { get; set; }

		public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
		{
			if (!Enum.IsDefined(typeof(SettingsJsonFormat), Format))
				yield return new ValidationResult($"Unsupported settings JSON format '{(int)Format}'.", [nameof(Format)]);
		}

		public void WriteUsageExamples(MarkdownWriter writer)
		{
			writer.WriteParagraph("Write the extended PAC settings object:");
			writer.WriteCodeBlock("pacx envvar settingsJson --schemaName new_Configuration --format Pac", "Powershell");

			writer.WriteParagraph("Write the deployment settings entry with a target environment value:");
			writer.WriteCodeBlock(
				"pacx envvar settingsJson --schemaName new_Configuration --format Deployment --value '{\"Url\":\"https://example.com\"}'",
				"Powershell");
		}
	}
}