using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Api.Tests.Integration.Infrastructure;

namespace Api.Tests.Integration;

public sealed class OrdersApiTests(IntegrationTestFixture fixture) : BaseIntegrationTest(fixture)
{
    private const string Orders = "/api/v1/orders";

    private static object Lines(int quantity) => new { orderLines = new[] { new { productId = 7, quantity } } };

    private static async Task<string> Create(HttpClient client)
    {
        using var created = await client.PostAsJsonAsync(Orders, Lines(2));
        created.StatusCode.Should().Be(HttpStatusCode.Created);
        var order = await created.Content.ReadFromJsonAsync<JsonElement>();
        var resource = $"{Orders}/{order.GetProperty("orderId").GetGuid()}";
        created.Headers.Location!.ToString().Should().EndWith(resource);
        return resource;
    }

    private static async Task<(string Tag, int Quantity)> Read(HttpClient client, string resource)
    {
        using var result = await client.GetAsync(resource);
        result.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await result.Content.ReadFromJsonAsync<JsonElement>();
        body.TryGetProperty("version", out _).Should().BeFalse();
        var rows = body.GetProperty("orderLines");
        rows.GetArrayLength().Should().Be(1);
        result.Headers.ETag.Should().NotBeNull();
        return (result.Headers.ETag!.Tag, rows[0].GetProperty("quantity").GetInt32());
    }

    private static async Task<HttpResponseMessage> Replace(HttpClient client, string resource, string? tag, int quantity)
    {
        using var patch = new HttpRequestMessage(HttpMethod.Patch, resource + "/lines") { Content = JsonContent.Create(Lines(quantity)) };
        if (tag != null) patch.Headers.TryAddWithoutValidation("If-Match", tag);
        return await client.SendAsync(patch);
    }

    private static async Task CheckProblem(HttpResponseMessage result, HttpStatusCode status, string code)
    {
        result.StatusCode.Should().Be(status);
        result.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var problem = await result.Content.ReadFromJsonAsync<JsonElement>();
        problem.GetProperty("code").GetString().Should().Be(code);
    }

    [Fact]
    public async Task ReplaceOrderLines_ShouldRejectStaleVersions_WhenOnlyAChildChanged()
    {
        using var client = Fixture.Factory.CreateClient();
        var url = await Create(client);
        var initial = await Read(client, url);
        using var saved = await Replace(client, url, initial.Tag, 8);
        saved.StatusCode.Should().Be(HttpStatusCode.NoContent);
        var current = await Read(client, url);
        current.Quantity.Should().Be(8);
        current.Tag.Should().NotBe(initial.Tag);
        saved.Headers.ETag!.Tag.Should().Be(current.Tag);
        using var stale = await Replace(client, url, initial.Tag, 10);
        await CheckProblem(stale, HttpStatusCode.PreconditionFailed, "http.concurrency_conflict");
        (await Read(client, url)).Should().Be(current);
    }

    [Fact]
    public async Task ReplaceOrderLines_ShouldKeepOriginal_WhenHeaderOrBusinessInputIsInvalid()
    {
        using var client = Fixture.Factory.CreateClient();
        var url = await Create(client);
        var before = await Read(client, url);
        using var malformed = await Replace(client, url, "not-a-version", 4);
        await CheckProblem(malformed, HttpStatusCode.BadRequest, "http.if_match_invalid");
        using var invalid = await Replace(client, url, before.Tag, 0);
        await CheckProblem(invalid, HttpStatusCode.UnprocessableEntity, "orders.invalid_quantity");
        (await Read(client, url)).Should().Be(before);
    }

    [Fact]
    public async Task ReplaceOrderLines_ShouldCommitOneWrite_WhenTwoClientsSubmitTheSameVersion()
    {
        using var client = Fixture.Factory.CreateClient();
        var url = await Create(client);
        var original = await Read(client, url);
        var writes = await Task.WhenAll(Replace(client, url, original.Tag, 10), Replace(client, url, original.Tag, 11));
        writes.Select(r => r.StatusCode).Should().BeEquivalentTo(new[] { HttpStatusCode.NoContent, HttpStatusCode.PreconditionFailed });
        var updated = await Read(client, url);
        updated.Quantity.Should().Be(writes[0].IsSuccessStatusCode ? 10 : 11);
        foreach (var response in writes) response.Dispose();
    }

    [Fact]
    public async Task GetOrder_ShouldReturnNotFound_WhenOrderDoesNotExist()
    {
        using var client = Fixture.Factory.CreateClient();
        using var response = await client.GetAsync($"{Orders}/{Fake.Random.Guid()}");
        await CheckProblem(response, HttpStatusCode.NotFound, "orders.order_not_found");
    }
}
