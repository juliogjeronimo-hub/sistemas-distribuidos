using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;

namespace AgroLens.Climate.Infrastructure.Influx;

public sealed partial class InfluxOptionsValidator : IValidateOptions<InfluxOptions>
{
    [GeneratedRegex("^[A-Za-z0-9_.-]+$")]
    private static partial Regex SafeIdentifier();

    public ValidateOptionsResult Validate(string? name, InfluxOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        var failures = new List<string>();

        if (!Uri.TryCreate(options.Url, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            failures.Add("Influx:Url must be an absolute http(s) URL.");
        }

        if (options.ApiVersion != 2)
        {
            failures.Add("Influx:ApiVersion must be 2; other versions are not supported.");
        }

        if (string.IsNullOrWhiteSpace(options.Org))
        {
            failures.Add("Influx:Org is required.");
        }

        if (string.IsNullOrWhiteSpace(options.Token))
        {
            failures.Add("Influx:Token is required.");
        }

        if (options.TimeoutSeconds is < 1 or > 60)
        {
            failures.Add("Influx:TimeoutSeconds must be between 1 and 60.");
        }

        ValidateIdentifier(failures, "Influx:Bucket", options.Bucket);
        ValidateIdentifier(failures, "Influx:Measurement", options.Measurement);
        ValidateIdentifier(failures, "Influx:Field", options.Field);
        ValidateIdentifier(failures, "Influx:SensorTag", options.SensorTag);

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }

    private static void ValidateIdentifier(List<string> failures, string key, string value)
    {
        if (!SafeIdentifier().IsMatch(value))
        {
            failures.Add($"{key} must match ^[A-Za-z0-9_.-]+$.");
        }
    }
}
