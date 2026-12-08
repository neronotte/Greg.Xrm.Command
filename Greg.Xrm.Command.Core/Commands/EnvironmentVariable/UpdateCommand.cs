using System.ComponentModel.DataAnnotations;
using Greg.Xrm.Command.Parsing;
using Greg.Xrm.Command.Services;

namespace Greg.Xrm.Command.Commands.EnvironmentVariable
{
	[Command("envvar", "update", HelpText = "Updates definition metadata and adds the definition to an unmanaged solution.")]
	public class UpdateCommand : ICanProvideUsageExample, IValidatableObject
	{
		[Option("schemaName", "sn", Order = 1, HelpText = "Schema name of the environment variable.")]
		[Required]
		public string? SchemaName { get; set; }

		[Option("displayName", "dn", Order = 10, HelpText = "New display name.")]
		public string? DisplayName { get; set; }

		[Option("description", "d", Order = 11, HelpText = "New description. Use an empty string to clear it.", DefaultValue = "")]
		public string? Description { get; set; }

		[Option("defaultValue", "dv", Order = 12, HelpText = "New default value. Use an empty string to clear it.", DefaultValue = "")]
		public string? DefaultValue { get; set; }

		[Option("solution", "s", Order = 50, HelpText = "Unmanaged solution name. Uses the configured default solution if omitted.")]
		public string? SolutionName { get; set; }

		public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
		{
			if (DisplayName == null && Description == null && DefaultValue == null)
				yield return new ValidationResult("Specify at least one definition property to update.", [nameof(DisplayName), nameof(Description), nameof(DefaultValue)]);
		}

		public void WriteUsageExamples(MarkdownWriter writer)
		{
			writer.WriteParagraph("Update a definition's default value and include it in a solution:");
			writer.WriteCodeBlock(
				"pacx envvar update --schemaName new_ServiceUrl --defaultValue \"https://api.example.com\" --solution MySolution",
				"Powershell");
		}
	}
}