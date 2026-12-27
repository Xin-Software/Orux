namespace Orux.Domain;

/// <summary>Determines when a run can safely release session ownership.</summary>
public static class Checkout
{
    /// <summary>Only a quiet suspension or terminal state can release an idle checkout.</summary>
    public static bool RequiresOwnership(string state, bool quiet, bool busy)
    {
        if (busy || state is "uncertain" or "running" or "resuming")
            return true;
        return state is "queued" or "cancelling" || (state == "suspended" && !quiet);
    }
}
