namespace Orux.Core;

internal interface ICommandCredentials
{
    CommandCredential? Issue(string run, EnvironmentAccess access);
}

internal sealed class CommandCredential(string token, Action revoke) : IDisposable
{
    internal string Token => token;

    public void Dispose() => revoke();
}
