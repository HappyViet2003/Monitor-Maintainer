using MonitorMaintainer.Core.Abstractions;

namespace MonitorMaintainer.Core.Tests.Diagnostics;

public class DisplayApiExceptionTests
{
    [Fact]
    public void Operation_constructor_formats_message()
    {
        var ex = new DisplayApiException("SetDisplayConfig", 87);

        ex.Message.ShouldBe("SetDisplayConfig ist fehlgeschlagen (Fehlercode 87).");
        ex.Operation.ShouldBe("SetDisplayConfig");
        ex.ErrorCode.ShouldBe(87);
    }

    [Fact]
    public void Standard_constructors_are_supported()
    {
        new DisplayApiException().Operation.ShouldBe("unbekannt");
        new DisplayApiException("Text").Message.ShouldBe("Text");
        var inner = new InvalidOperationException();
        var wrapped = new DisplayApiException("Text", inner);
        wrapped.InnerException.ShouldBe(inner);
        wrapped.Operation.ShouldBe("unbekannt");
    }
}
