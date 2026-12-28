using WinContextMenuEditor.Application.SystemAccess;

namespace WinContextMenuEditor.Infrastructure.Windows;

/// <summary>Waits for what Windows does with a package. It does not always tell that it is through: a package whose commands a menu had shown was seen to be
/// taken out within a second, and the call never came back. So it is looked at as well.</summary>
/// <param name="toTell">How long Windows may take to tell of what can be seen already.</param>
/// <param name="toFinish">How long it may take at all. Others may come before, such as an update of the Store.</param>
internal sealed class PackageWait(TimeSpan toTell, TimeSpan toFinish, TimeSpan betweenLooks)
{
    public static PackageWait Usual { get; } = new(toTell: TimeSpan.FromSeconds(3), toFinish: TimeSpan.FromMinutes(2), betweenLooks: TimeSpan.FromMilliseconds(300));

    /// <param name="isDone">Looks whether what was asked for is so.</param>
    /// <returns>Null when Windows did not tell, but it is done.</returns>
    /// <exception cref="PackagesBusyException"/>
    public T? For<T>(Task<T> task, Func<bool> isDone)
        where T : class
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        TimeSpan? seen = null;
        while (Task.WaitAny([task], betweenLooks) < 0)
        {
            seen ??= isDone() ? clock.Elapsed : null;
            if (clock.Elapsed - seen > toTell)
                return null;
            if (clock.Elapsed > toFinish)
                throw new PackagesBusyException();
        }

        return task.GetAwaiter().GetResult();
    }
}
