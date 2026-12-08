using System.ComponentModel.DataAnnotations;
using Greg.Xrm.Command.Model;
using Greg.Xrm.Command.Parsing;
using Greg.Xrm.Command.Services;

namespace Greg.Xrm.Command.Commands.EnvironmentVariable
{
	[Command("envvar", "create", HelpText = "Creates an environment variable definition and adds it to an unmanaged solution.")]
	public class CreateCommand : ICanProvideUsageExample, IValidatableObject
	{
		[Option("schemaName", "sn", Order = 1, HelpText = "Unique schema name, including the publisher prefix.")]
		[Required]
		public string? SchemaName { get; set; }

		[Option("displayName", "dn", Order = 2, HelpText = "Display name for the environment variable.")]
		[Required]
		public string? DisplayName { get; set; }

		[Option("type", "t", Order = 3, HelpText = "Type: String, Number, Boolean, or Json.")]
		[Required]
		public EnvironmentVariableType Type { get; set; }

		[Option("description", "d", Order = 10, HelpText = "Optional description.")]
		public string? Description { get; set; }

		[Option("defaultValue", "dv", Order = 11, HelpText = "Optional default value (maximum 2000 characters).")]
		public string? DefaultValue { get; set; }

		[Option("isRequired", "r", Order = 12, HelpText = "Marks the variable as required.", DefaultValue = false)]
		public bool IsRequired { get; set; }

		[Option("solution", "s", Order = 50, HelpText = "Unmanaged solution name. Uses the configured default solution if omitted.")]
		public string? SolutionName { get; set; }

		public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
		{
			if (!Enum.IsDefined(typeof(EnvironmentVariableType), Type))
				yield return new ValidationResult($"Unsupported environment variable type '{(int)Type}'.", [nameof(Type)]);
		}

		public void WriteUsageExamples(MarkdownWriter writer)
		{
			writer.WriteParagraph("Create a string environment variable with a default value and add its definition to a solution:");
			writer.WriteCodeBlock(
				"pacx envvar create --schemaName new_ServiceUrl --displayName ServiceUrl --type String --defaultValue \"https://api.example.com\" --solution MySolution",
				"Powershell");
		}
	}
}