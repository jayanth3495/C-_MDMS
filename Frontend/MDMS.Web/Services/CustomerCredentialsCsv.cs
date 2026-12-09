using System.Globalization;
using System.Text;
using MDMS.Web.ViewModels;

namespace MDMS.Web.Services;

/// <summary>
/// Builds the one-time customer credentials CSV from a single provisioning response.
/// The content is never written to disk or cached by the server; the browser saves it.
/// </summary>
public static class CustomerCredentialsCsv
{
    public const string FileName = "Customer-Login-Credentials.csv";
    public static readonly IReadOnlyList<string> Columns = ["CustomerId", "CustomerNumber", "CustomerName", "Email", "TemporaryPassword"];

    public static string Build(IEnumerable<ProvisionedCredentialViewModel> credentials)
    {
        var csv = new StringBuilder();
        csv.Append(string.Join(',', Columns.Select(Quote))).Append("\r\n");
        foreach (var item in credentials)
        {
            csv.Append(string.Join(',',
                Quote(item.CustomerId.ToString(CultureInfo.InvariantCulture)),
                Quote(GuardFormula(item.CustomerNumber)),
                Quote(GuardFormula(item.FullName)),
                Quote(GuardFormula(item.Email)),
                // Passwords are generated to start with a letter or digit, so they are never
                // altered here: a changed password would no longer work.
                Quote(item.TemporaryPassword)))
               .Append("\r\n");
        }
        return csv.ToString();
    }

    private static string GuardFormula(string value) =>
        value.Length > 0 && value[0] is '=' or '+' or '-' or '@' or '\t' or '\r' ? "'" + value : value;

    private static string Quote(string value) => '"' + value.Replace("\"", "\"\"", StringComparison.Ordinal) + '"';
}
