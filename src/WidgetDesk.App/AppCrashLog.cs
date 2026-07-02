using System.IO;

namespace WidgetDesk.App;

public static class AppCrashLog
{
    public static string Path => System.IO.Path.Combine(AppContext.BaseDirectory, "widgetdesk-crash.log");

    public static Task WriteAsync(Exception exception)
    {
        var text = $"""
[{DateTimeOffset.Now:O}]
{exception}

""";
        return File.AppendAllTextAsync(Path, text);
    }
}
