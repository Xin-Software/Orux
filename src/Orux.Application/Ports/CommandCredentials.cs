namespace Orux.Application.Ports;

/// <summary>Defines the contract for command credentials.</summary>
public interface ICommandCredentials
{
    /// <summary>Issues a temporary credential for the run.</summary>
    CommandCredential? Issue(string run, EnvironmentAccess access);
}

/// <summary>Provides command credential operations.</summary>
public sealed class CommandCredential(string token, Action revoke) : IDisposable
{
    /// <summary>Gets the token.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public string Token => token;

    /// <inheritdoc />
    public void Dispose() => revoke();
}
