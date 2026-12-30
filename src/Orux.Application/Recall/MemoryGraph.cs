namespace Orux.Application.Recall;

/// <summary>Selects direct matches or traversal through related memories.</summary>
public enum GraphMode
{
    /// <summary>Returns direct matches only.</summary>
    Direct,
    /// <summary>Includes memories reached through relationships.</summary>
    Expand,
}
