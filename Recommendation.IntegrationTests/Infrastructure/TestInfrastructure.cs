using Neo4j.Driver;
using RabbitMQ.Client;
using Recommendation.Persistence;
using Testcontainers.Neo4j;
using Testcontainers.RabbitMq;

namespace Recommendation.IntegrationTests.Infrastructure;

public static class TestInfrastructure
{
    private const string Username = "test";
    private const string Password = "testpassword";

    private static RabbitMqContainer _rabbit = null!;
    private static Neo4jContainer _neo4j = null!;

    public static IDriver Driver { get; private set; } = null!;
    public static GraphRepository Repository { get; private set; } = null!;
    public static IConnection RabbitConnection { get; private set; } = null!;

    // Exposed so the consumer test can build its configuration.
    public static string RabbitHost => _rabbit.Hostname;
    public static int RabbitPort => _rabbit.GetMappedPublicPort(5672);
    public static string RabbitUsername => Username;
    public static string RabbitPassword => Password;

    public static async Task InitializeAsync()
    {
        _rabbit = new RabbitMqBuilder()
            .WithImage("rabbitmq:4-management")
            .WithUsername(Username)
            .WithPassword(Password)
            .Build();

        _neo4j = new Neo4jBuilder()
            .WithImage("neo4j:5")
            .WithEnvironment("NEO4J_AUTH", $"neo4j/{Password}")   // username is "neo4j"
            .Build();

        // Start both containers in parallel.
        await Task.WhenAll(_rabbit.StartAsync(), _neo4j.StartAsync());

        Driver = GraphDatabase.Driver(
            _neo4j.GetConnectionString(),
            AuthTokens.Basic("neo4j", Password));

        await Driver.VerifyConnectivityAsync();

        Repository = new GraphRepository(Driver);

        var factory = new ConnectionFactory
        {
            HostName = RabbitHost,
            Port = RabbitPort,
            UserName = Username,
            Password = Password
        };

        RabbitConnection = await factory.CreateConnectionAsync();
    }

    public static async Task ClearDatabaseAsync()
    {
        await using var session = Driver.AsyncSession();
        await session.RunAsync("MATCH (n) DETACH DELETE n");
    }

    public static async Task CleanupAsync()
    {
        if (RabbitConnection is not null)
            await RabbitConnection.DisposeAsync();

        if (Driver is not null)
            await Driver.DisposeAsync();

        if (_rabbit is not null)
            await _rabbit.DisposeAsync();

        if (_neo4j is not null)
            await _neo4j.DisposeAsync();
    }
}