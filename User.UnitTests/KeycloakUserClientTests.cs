using Microsoft.Extensions.Configuration;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using UserService.Services;

namespace UserService.UnitTests;

[TestClass]
public class KeycloakUserClientTests
{
    private static KeycloakUserClient CreateClient(HttpClient http) => new(http,
        new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Keycloak:InternalBaseUrl"] = "http://keycloak.test",
            ["Keycloak:Authority"] = "http://localhost:8081/realms/Library",
            ["Keycloak:BackendClientId"] = "test-client",
            ["Keycloak:BackendClientSecret"] = "test-only"
        }).Build());

    [TestMethod]
    public async Task Provisioning_PreservesExistingAttributes_AndRetryDoesNotWriteAgain()
    {
        using var handler = new FakeKeycloak();
        using var http = new HttpClient(handler);
        var client = CreateClient(http);
        await client.SetLibraryUserIdAsync("test-subject", 42);
        await client.SetLibraryUserIdAsync("test-subject", 42);
        Assert.AreEqual(1, handler.PutCount);
        Assert.AreEqual("42", handler.User["attributes"]!["library_user_id"]![0]!.GetValue<string>());
        Assert.AreEqual("existing-test-value", handler.User["attributes"]!["other"]![0]!.GetValue<string>());
    }

    [TestMethod]
    public async Task Provisioning_RejectsConflictingMapping()
    {
        using var handler = new FakeKeycloak();
        handler.User["attributes"]!["library_user_id"] = new JsonArray(JsonValue.Create("73"));
        using var http = new HttpClient(handler);
        var client = CreateClient(http);
        try
        {
            await client.SetLibraryUserIdAsync("test-subject", 42);
            Assert.Fail("Expected a mapping conflict.");
        }
        catch (LibraryIdMappingConflictException) { }
        Assert.AreEqual(0, handler.PutCount);
    }

    private sealed class FakeKeycloak : HttpMessageHandler
    {
        public JsonObject User { get; private set; } = JsonNode.Parse("""
            {"username":"test","firstName":"Test","lastName":"Member","email":"test@example.invalid","attributes":{"other":["existing-test-value"]}}
            """)!.AsObject();
        public int PutCount { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var path = request.RequestUri!.AbsolutePath;
            if (request.Method == HttpMethod.Post && path.EndsWith("/token"))
                return Json("{\"access_token\":\"test-access-token\"}");
            if (request.Method == HttpMethod.Get && path.EndsWith("/users/test-subject"))
                return Json(User.ToJsonString());
            if (request.Method == HttpMethod.Put && path.EndsWith("/users/test-subject"))
            {
                PutCount++;
                User = JsonNode.Parse(await request.Content!.ReadAsStringAsync(cancellationToken))!.AsObject();
                return new HttpResponseMessage(HttpStatusCode.NoContent);
            }
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        }

        private static HttpResponseMessage Json(string body) => new(HttpStatusCode.OK)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json")
        };
    }
}
