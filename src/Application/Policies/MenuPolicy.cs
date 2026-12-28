using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Application.Policies;

/// <summary>What Windows leaves out of a menu when an administrator says so. There is no other setting for either, and only an
/// administrator may write to these keys, those of the user included, so it is set for all.</summary>
public enum MenuPolicy
{
    /// <summary>No drives in "Send to".</summary>
    NoDrivesInSendTo,

    /// <summary>No offer to look for an app in the Store in "Open with".</summary>
    NoStoreInOpenWith,
}

public static class MenuPolicies
{
    extension(MenuPolicy policy)
    {
        /// <summary>What is set for all users comes before what is set for one.</summary>
        /// <exception cref="UnauthorizedAccessException"/>
        public bool IsSetIn(IRegistry registry)
        {
            ArgumentNullException.ThrowIfNull(registry);

            return new[] { Hive.LocalMachine, Hive.CurrentUser }.Select(hive => registry.Read(policy.KeyIn(hive))?.Values.GetValueOrDefault(policy.Value)?.Number)
                .FirstOrDefault(number => number is not null) is not (null or 0);
        }

        public ChangePlan Set(IRegistry registry, bool isSet)
        {
            // The user may only read what is set for them, so a value for all outdoes it.
            var isSetForUser = registry.Read(policy.KeyIn(Hive.CurrentUser))?.Values.GetValueOrDefault(policy.Value)?.Number is not (null or 0);
            var writes = new WriteList(registry);
            writes.Set(policy.KeyIn(Hive.LocalMachine), policy.Value, isSet ? RegistryValue.OfNumber(1) : isSetForUser ? RegistryValue.OfNumber(0) : null);

            return new ChangePlan(
                (policy, isSet) switch
                {
                    (MenuPolicy.NoDrivesInSendTo, true) => ChangeKind.HideDrives,
                    (MenuPolicy.NoDrivesInSendTo, false) => ChangeKind.ShowDrives,
                    (_, true) => ChangeKind.HideStore,
                    _ => ChangeKind.OfferStore,
                },
                Subject: "", Items: [], writes.Writes, AlsoAffected: []);
        }

        internal RegistryLocation KeyIn(Hive hive) => new(hive, policy is MenuPolicy.NoDrivesInSendTo
            ? @"Software\Microsoft\Windows\CurrentVersion\Policies\Explorer"
            : @"Software\Policies\Microsoft\Windows\Explorer");

        internal string Value => policy is MenuPolicy.NoDrivesInSendTo ? "NoDrivesInSendToMenu" : "NoUseStoreOpenWith";
    }
}
