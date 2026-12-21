namespace Engine.Outcomes;

public readonly record struct Outcome<TSuccess>(TSuccess Value);

public union Outcome<TSuccess, TError>(TSuccess, TError);
