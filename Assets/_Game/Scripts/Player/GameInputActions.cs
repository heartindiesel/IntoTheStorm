using System.Collections.Generic;
using UnityEngine.InputSystem;

public static class GameInputActions
{
    private sealed class Lease
    {
        public int readers;
        public bool enabledHere;
    }

    private static readonly Dictionary<InputAction, Lease> leases = new();

    public static InputAction Acquire(InputActionReference reference)
    {
        return AcquireAction(reference != null ? reference.action : null);
    }

    internal static InputAction AcquireAction(InputAction action)
    {
        if (action == null) return null;
        if (!leases.TryGetValue(action, out Lease lease))
        {
            lease = new Lease { enabledHere = !action.enabled };
            leases.Add(action, lease);
        }
        lease.readers++;
        action.Enable();
        return action;
    }

    public static void Release(InputAction action)
    {
        if (action == null || !leases.TryGetValue(action, out Lease lease)) return;
        if (--lease.readers > 0) return;
        leases.Remove(action);
        if (lease.enabledHere) action.Disable();
    }
}
