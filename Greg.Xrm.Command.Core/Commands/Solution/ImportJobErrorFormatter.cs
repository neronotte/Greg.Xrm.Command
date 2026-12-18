using System.Xml;
using System.Xml.Linq;

namespace Greg.Xrm.Command.Commands.Solution
{
	internal static class ImportJobErrorFormatter
	{
		public static string Format(string? data)
		{
			const string prefix = "Solution import failed.";
			if (string.IsNullOrWhiteSpace(data))
				return prefix + " The import job data field is empty; no error details are available.";

			try
			{
				using var text = new StringReader(data);
				using var reader = XmlReader.Create(text, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
				var document = XDocument.Load(reader);
				var errors = document.Descendants().Select(element =>
				{
					var message = Attribute(element, "errortext") ?? Attribute(element, "errormessage");
					if (string.IsNullOrWhiteSpace(message) && !element.HasElements &&
						(element.Name.LocalName.Equals("errortext", StringComparison.OrdinalIgnoreCase) ||
						 element.Name.LocalName.Equals("errormessage", StringComparison.OrdinalIgnoreCase) ||
						 element.Name.LocalName.Equals("error", StringComparison.OrdinalIgnoreCase) ||
						 element.Name.LocalName.Equals("message", StringComparison.OrdinalIgnoreCase)))
						message = element.Value;
					if (string.IsNullOrWhiteSpace(message)) return null;
					var code = Attribute(element, "errorcode");
					return string.IsNullOrWhiteSpace(code) ? message.Trim() : $"[{code}] {message.Trim()}";
				}).Where(message => message != null).Distinct().ToArray();

				return prefix + Environment.NewLine + (errors.Length == 0
					? "Import job data:" + Environment.NewLine + data
					: string.Join(Environment.NewLine, errors));
			}
			catch (XmlException ex)
			{
				return prefix + Environment.NewLine + $"Unable to parse import job error XML: {ex.Message}" +
					Environment.NewLine + "Raw import job data:" + Environment.NewLine + data;
			}
		}

		private static string? Attribute(XElement element, string name) => element.Attributes()
			.FirstOrDefault(attribute => attribute.Name.LocalName.Equals(name, StringComparison.OrdinalIgnoreCase))?.Value;
	}
}
