namespace MonitorMaintainer.IntegrationTests;

/// <summary>
/// xUnit trait values. ReadOnly runs everywhere (incl. CI); Invasive and Tv
/// change the real display/audio configuration and only run locally on request.
/// </summary>
internal static class TestCategories
{
    public const string Name = "Category";
    public const string ReadOnly = "ReadOnly";
    public const string Invasive = "Invasive";
    public const string Tv = "Tv";

    public const string InvasiveVariable = "MM_INVASIVE";
    public const string TvVariable = "MM_TV";

    public static bool IsEnabled(string variable) =>
        string.Equals(Environment.GetEnvironmentVariable(variable), "1", StringComparison.Ordinal);
}
