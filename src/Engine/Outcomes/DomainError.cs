namespace Engine.Outcomes;

public abstract record DomainError
{
    protected DomainError(string code) => Code = code;

    public string Code { get; }
}
