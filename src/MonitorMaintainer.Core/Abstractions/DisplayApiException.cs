using System.Globalization;

namespace MonitorMaintainer.Core.Abstractions;

/// <summary>A Windows display API call failed.</summary>
public sealed class DisplayApiException : Exception
{
    public DisplayApiException()
        : this("unbekannt", 0)
    {
    }

    public DisplayApiException(string message)
        : base(message)
    {
        Operation = "unbekannt";
    }

    public DisplayApiException(string message, Exception innerException)
        : base(message, innerException)
    {
        Operation = "unbekannt";
    }

    public DisplayApiException(string operation, int errorCode)
        : base(string.Create(CultureInfo.InvariantCulture, $"{operation} ist fehlgeschlagen (Fehlercode {errorCode})."))
    {
        Operation = operation;
        ErrorCode = errorCode;
    }

    public string Operation { get; }

    public int ErrorCode { get; }
}
