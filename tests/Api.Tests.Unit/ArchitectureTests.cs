using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Api.Infrastructure.Persistence;
using Architecture = ArchUnitNET.Domain.Architecture;
using ArchLoader = ArchUnitNET.Loader.ArchLoader;
using ArchUnitNET.xUnit;
using DomainEssentials.Core.Abstractions;
using Engine.Core.Events;
using Engine.Outcomes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.EntityFrameworkCore;
using static ArchUnitNET.Fluent.ArchRuleDefinition;
using static ArchUnitNET.Fluent.Slices.SliceRuleDefinition;

namespace Api.Tests.Unit;

public sealed class ArchitectureTests
{
    // Discover the application prefix from the host, including after a template rename.
    private static readonly Assembly Host = typeof(AppDbContext).Assembly;
    private static readonly string Root = typeof(AppDbContext).Namespace!.Split(".Infrastructure.")[0];
    private static readonly string Module = Regex.Escape(Root) + @"\.Modules\.[^.]+";
    private static readonly string Domain = Module + @"\.Domain";
    private static readonly string Feature = Module + @"\.Features\.[^.]+\.[^.]+";
    private static readonly string Contract = Module + @"\.Contracts";
    private static readonly string Event = Contract + @"\.IntegrationEvents";
    private const string End = @"(?:\.|$)";
    private static readonly Architecture Graph = new ArchLoader()
        .LoadAssemblies(Host, typeof(Outcome<,>).Assembly).Build();

    private static bool Within(Type type, string pattern) =>
        Regex.IsMatch(type.Namespace ?? "", "^" + pattern + End);

    private static IEnumerable<string> Groups(string pattern) => Host.GetTypes()
        .Select(t => Regex.Match(t.Namespace ?? "", "^" + pattern + "(?=" + End + ")"))
        .Where(m => m.Success).Select(m => Regex.Escape(m.Value)).Distinct();

    private static void Forbid(string source, string dependency) =>
        Types().That().ResideInNamespaceMatching("^" + source + End)
            .Should().NotDependOnAny(Types().That().ResideInNamespaceMatching("^" + dependency + End))
            .WithoutRequiringPositiveResults().Check(Graph);

    [Fact]
    public void Aggregates_ShouldBelongToAModule_WhenTheApiIsBuilt()
    {
        var roots = Host.GetTypes().Where(t => t.IsAssignableTo(typeof(IAggregateRoot))).ToArray();
        roots.Should().NotBeEmpty().And.OnlyContain(t => Within(t, Domain));
        Host.GetTypes().Should().NotContain(t => Within(t, Regex.Escape(Root) + @"\.Domain"));
    }

    [Fact]
    public void Domain_ShouldStayIndependent_WhenReferencingApplicationTypes()
    {
        foreach (var domain in Groups(Domain))
            Forbid(domain, $@"(?!{domain}{End})(?:{Regex.Escape(Root)}|Engine\.(?:EFCore|Wolverine)|Microsoft\.AspNetCore|Microsoft\.EntityFrameworkCore|QuickApi|Wolverine)");
    }

    [Fact]
    public void Features_ShouldNotDependOnOtherSlices_WhenSharingCode()
    {
        var slices = Groups(Feature).ToArray();
        slices.Should().NotBeEmpty();
        foreach (var slice in slices) Forbid(slice, $"(?!{slice}{End}){Feature}");
    }

    [Fact]
    public void Modules_ShouldAccessOnlyContracts_WhenCrossingBoundaries()
    {
        foreach (var module in Groups(Module))
            Forbid(module, $"(?!(?:{module}|{Contract}){End}){Module}");
    }

    [Fact]
    public void Modules_ShouldRemainAcyclic_WhenDependingOnContracts() =>
        Slices().Matching(Root + ".Modules.(*)..").Should().BeFreeOfCycles().Check(Graph);

    [Fact]
    public void Contracts_ShouldHideImplementations_WhenExposingData()
    {
        Forbid(Contract, $@"(?!{Contract}{End}){Regex.Escape(Root)}\.(?:Modules|Infrastructure|Domain|Configuration)");
        foreach (var type in Host.GetTypes().Where(t => Within(t, Contract) && !Generated(t)))
        {
            type.IsVisible.Should().BeTrue($"{type.FullName} is a public contract");
            if (type.IsInterface) type.GetProperties().Should().OnlyContain(p => !p.CanWrite);
            foreach (var method in Operations(type))
            {
                type.IsInterface.Should().BeTrue($"{method} is behavior on a contract DTO");
                method.Name.Should().MatchRegex("^(Get|Find|Search|List|Exists|Count|Read|Is|Has)([A-Z]|$)");
                method.IsAbstract.Should().BeTrue();
                method.IsStatic.Should().BeFalse();
                new[] { typeof(void), typeof(Task), typeof(ValueTask) }.Should().NotContain(method.ReturnType);
            }
        }
    }

    [Fact]
    public void Events_ShouldBePublicData_WhenPublishedForIntegration()
    {
        var eventFiles = Sources.Where(t => t.FilePath.Contains("/Contracts/IntegrationEvents/"));
        var contracts = CSharpCompilation.Create("ContractSources", eventFiles);
        foreach (var type in Host.GetTypes().Where(t => !Generated(t) &&
                     (Within(t, Event) || t.IsAssignableTo(typeof(IIntegrationEvent)))))
        {
            Within(type, Event).Should().BeTrue();
            type.IsAssignableTo(typeof(IIntegrationEvent)).Should().BeTrue();
            type.IsVisible.Should().BeTrue();
            type.IsAbstract.Should().BeFalse();
            Operations(type).Should().BeEmpty();
            var module = type.Namespace![(Root.Length + ".Modules.".Length)..].Split('.')[0];
            var declaration = contracts.GetTypeByMetadataName(type.FullName!);
            declaration.Should().NotBeNull();
            declaration!.Locations.Should().Contain(location =>
                location.SourceTree!.FilePath.Contains($"/Modules/{module}/Contracts/IntegrationEvents/"));
        }
    }

    [Fact]
    public void Mappers_ShouldPublishOwnEvents_WhenForwardingDomainChanges()
    {
        foreach (var module in Groups(Module))
            Classes().That().ImplementInterface(typeof(IEventMapper)).And().ResideInNamespaceMatching("^" + module + End)
                .Should().NotDependOnAny(Types().That().ResideInNamespaceMatching($"^(?!{module}{End}){Event}{End}"))
                .WithoutRequiringPositiveResults().Check(Graph);
    }

    [Fact]
    public void Persistence_ShouldUseOneSchemaPerModule_WhenMappingAggregates()
    {
        using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql("Host=localhost;Database=model_only").UseSnakeCaseNamingConvention().Options);
        var entities = db.Model.GetEntityTypes().Where(e => Within(e.ClrType, Domain)).ToArray();
        entities.Should().NotBeEmpty();
        var schemas = new HashSet<string>();
        foreach (var module in entities.GroupBy(e => e.ClrType.Namespace![(Root.Length + ".Modules.".Length)..].Split('.')[0]))
        {
            var schema = module.Select(e => e.GetSchema()).Distinct().Should().ContainSingle().Which;
            schema.Should().NotBeNullOrWhiteSpace();
            new[] { "dbo", "public", "wolverine" }.Should().NotContain(schema);
            schemas.Add(schema!).Should().BeTrue($"schema {schema} must belong to one module");
            foreach (var fk in module.SelectMany(e => e.GetForeignKeys()))
                fk.PrincipalEntityType.GetSchema().Should().Be(schema);
        }
    }

    // Check source-level policies on the code compiled into this test run.
    private static readonly Microsoft.CodeAnalysis.SyntaxTree[] Sources = typeof(ArchitectureTests).Assembly
        .GetManifestResourceNames().Where(path => path.EndsWith(".cs")).Select(path =>
        {
            using var reader = new StreamReader(typeof(ArchitectureTests).Assembly.GetManifestResourceStream(path)!);
            return CSharpSyntaxTree.ParseText(reader.ReadToEnd(), path: path.Replace('\\', '/'));
        }).ToArray();

    [Fact]
    public void Slices_ShouldLetInfrastructureExceptionsReachMiddleware_WhenHandlingRequests()
    {
        var slices = Sources.Where(s => s.FilePath.Contains("/Features/")).ToArray();
        slices.Should().NotBeEmpty();
        foreach (var source in slices)
            source.GetRoot().DescendantNodes().OfType<CatchClauseSyntax>().Should().BeEmpty(source.FilePath);
    }

    [Fact]
    public void Modules_ShouldUseEfOperations_WhenReadingOrWritingData()
    {
        Sources.Should().NotBeEmpty();
        foreach (var source in Sources)
            foreach (var name in source.GetRoot().DescendantNodes().OfType<SimpleNameSyntax>())
                name.Identifier.ValueText.Should().NotMatchRegex(
                    "^(?:(?:ExecuteSql|FromSql|SqlQuery)(?:Raw|Interpolated)?(?:Async)?|ToSqlQuery)$", source.FilePath);
    }

    private static bool Generated(MemberInfo member) => member.IsDefined(typeof(CompilerGeneratedAttribute));
    private static IEnumerable<MethodInfo> Operations(Type type) => type
        .GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)
        .Where(m => !Generated(m) && (!m.IsSpecialName || m.Name.StartsWith("op_", StringComparison.Ordinal)));
}
