namespace IdxMenu.Platform;

/// <summary>
/// Where Platform code reports errors it swallows on background threads (the app writes them to error.log).
/// An exception left unhandled there would end the whole process.
/// </summary>
public static class ErrorSink
{
    /// <summary>Set once by the app at start.</summary>
    public static Action<Exception>? Report { get; set; }

    /// <summary>Reports <paramref name="exception"/>; never throws.</summary>
    public static void Log(Exception exception)
    {
        try
        {
            Report?.Invoke(exception);
        }
        catch
        {
            // Logging must never take the process down.
        }
    }

    /// <summary>Runs <paramref name="action"/> and reports instead of rethrowing (for thread pool work).</summary>
    public static void Guard(Action action)
    {
        try
        {
            action();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            Log(ex);
        }
    }
}
