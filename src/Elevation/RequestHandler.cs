using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Infrastructure.Windows.Elevation;

namespace WinContextMenuEditor.Elevation;

/// <summary>Decides what of a request may be written, and writes it.</summary>
/// <param name="registry">The one the writer writes to.</param>
internal sealed class RequestHandler(IRegistry registry, IChangeWriter writer)
{
    public WriteReply Handle(WriteRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        try
        {
            // All are checked before the first is written.
            if (!MenuKeys.Allow(registry, request.Writes))
                return new WriteReply(WriteOutcome.Refused);

            writer.Write(request.Writes.Select(WithSafeRights).ToList());
            return new WriteReply(WriteOutcome.Done);
        }
        catch (IncompleteChangeException exception)
        {
            return new WriteReply(WriteOutcome.Incomplete, exception.Message);
        }
        catch (ChangeConflictException exception)
        {
            return new WriteReply(WriteOutcome.Conflict, exception.Message, exception.Place);
        }
        catch (UnauthorizedAccessException exception)
        {
            return new WriteReply(WriteOutcome.Denied, exception.Message);
        }
        catch (IOException exception)
        {
            return new WriteReply(WriteOutcome.Failed, exception.Message);
        }
    }

    private static RegistryWrite WithSafeRights(RegistryWrite write) =>
        write is KeyWrite { After: { } tree } key ? key with { After = WithSafeRights(tree) } : write;

    /// <summary>Where the rights would let somebody without administrator rights change the key, it gets those of the key above.</summary>
    private static RegistryTree WithSafeRights(RegistryTree tree) => tree with
    {
        Rights = KeyRights.KeepOthersOut(tree.Rights) ? tree.Rights : null,
        SubKeys = tree.SubKeys.Select(key => key with { Tree = WithSafeRights(key.Tree) }).ToList(),
    };
}
