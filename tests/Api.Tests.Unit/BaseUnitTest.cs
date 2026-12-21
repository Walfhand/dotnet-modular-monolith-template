using Bogus;

namespace Api.Tests.Unit;

public abstract class BaseUnitTest
{
    protected Faker Fake { get; } = new() { Random = new Randomizer(42) };
}
