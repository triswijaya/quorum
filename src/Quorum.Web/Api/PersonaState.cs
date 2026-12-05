namespace Quorum.Web.Api;

/// <summary>The persona selected in this browser tab. Scoped, so each Blazor circuit has its own.</summary>
public sealed class PersonaState
{
    public Persona? Current { get; private set; }

    /// <summary>Raised after the persona changes, so pages can reload their data.</summary>
    public event Action? Changed;

    public void Select(Persona persona)
    {
        Current = persona;
        Changed?.Invoke();
    }
}
