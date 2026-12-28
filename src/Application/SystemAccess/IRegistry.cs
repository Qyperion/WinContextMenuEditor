using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.SystemAccess;

public interface IRegistry
{
    /// <returns>Null when there is no such key.</returns>
    /// <exception cref="UnauthorizedAccessException">The key exists, but this user may not read it.</exception>
    RegistryKeyContent? Read(RegistryLocation location);

    /// <summary>The owner and the access list of the key, as the text Windows writes them in (SDDL).</summary>
    /// <returns>Null when there is no such key, or this user may not read its rights.</returns>
    string? ReadRights(RegistryLocation location);

    /// <summary>When something right in the key was changed last: a value, or a key that is new there. Neither what is written deeper counts nor a
    /// value that is written as it is already.</summary>
    /// <returns>Null when there is no such key, or nobody can say.</returns>
    DateTimeOffset? WrittenAt(RegistryLocation location);
}

/// <summary>The smallest changes to the registry. They check nothing: see <see cref="Changes.ChangeWriter"/>.</summary>
/// <remarks>Each method fails with an <see cref="UnauthorizedAccessException"/> or an <see cref="IOException"/>.</remarks>
public interface IRegistryEditor : IRegistry
{
    void SetValue(RegistryLocation key, string name, RegistryValue value);

    void DeleteValue(RegistryLocation key, string name);

    /// <summary>Creates a key in one that exists.</summary>
    /// <param name="rights">As <see cref="IRegistry.ReadRights"/> gave them; null for those of the key above.</param>
    void CreateKey(RegistryLocation key, string? rights);

    /// <summary>Changes who may do what with a key of the user, but not whose it is.</summary>
    void SetRights(RegistryLocation key, string rights);

    /// <summary>Deletes a key that has no other keys in it.</summary>
    void DeleteKey(RegistryLocation key);
}
