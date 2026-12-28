using System.Runtime.ExceptionServices;

namespace WinContextMenuEditor.Infrastructure.Windows;

internal static class ShellThread
{
    /// <summary>The objects of the shell live in a thread of a kind of their own, and the caller may be any.</summary>
    public static T Run<T>(Func<T> action)
    {
        T result = default!;
        ExceptionDispatchInfo? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                result = action();
            }
            catch (Exception exception)
            {
                failure = ExceptionDispatchInfo.Capture(exception);
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        failure?.Throw();
        return result;
    }
}
