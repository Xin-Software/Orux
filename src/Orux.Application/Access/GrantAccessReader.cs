namespace Orux.Application.Access;

internal sealed class GrantAccessReader(
    IGrantReader grantData)
{
    internal Grant ActiveGrant(string id) => grantData.RequireActive(id);

    internal bool RunGrantCurrent(string run) =>
        grantData.Current(grantData.GrantForRun(run));
}
