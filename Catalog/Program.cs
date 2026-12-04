using Library.Security;
using Catalog.GraphQL;
using Catalog.Messaging;
using Catalog.Persistence.Read;
using Catalog.Persistence.Write;
using Catalog.Services;
using Catalog.Workers;
using Microsoft.EntityFrameworkCore;
using MongoDB.Driver;
using Pomelo.EntityFrameworkCore.MySql.Infrastructure;



var builder = WebApplication.CreateBuilder(args);

builder.Services.AddLibraryAuthentication(builder.Configuration, builder.Environment);
builder.Services.AddDirectFrontendCors();

//SQL stuff
var connectionString = builder.Configuration
    .GetConnectionString("CatalogWrite")
    ?? throw new InvalidOperationException(
        "Catalog MySQL connection string is missing");

builder.Services.AddDbContext<CatalogWriteDbContext>(
    options => options.UseMySql(
        connectionString,
        new MySqlServerVersion(new Version(8, 4, 0))));



// ---------------------------------------
// MongoDB - CQRS READ DATABASE
// ---------------------------------------

// Read connection settings
var mongoConnectionString =
    builder.Configuration["Mongo:ConnectionString"]
    ?? throw new InvalidOperationException(
        "MongoDB connection string is missing");

var mongoDatabaseName =
    builder.Configuration["Mongo:DatabaseName"]
    ?? "catalog_read";

var mongoCollectionName =
    builder.Configuration["Mongo:CollectionName"]
    ?? "items";

// Register MongoClient as a singleton
builder.Services.AddSingleton<IMongoClient>(
    _ => new MongoClient(mongoConnectionString));

// Register the database
builder.Services.AddSingleton<IMongoDatabase>(sp =>
{
    var client = sp.GetRequiredService<IMongoClient>();

    return client.GetDatabase(mongoDatabaseName);
});

// Register the Catalog items collection
builder.Services.AddSingleton<
    IMongoCollection<CatalogItemDocument>>(sp =>
    {
        var database =
            sp.GetRequiredService<IMongoDatabase>();

        return database.GetCollection<CatalogItemDocument>(
            mongoCollectionName);
    });

//graphql stuff
builder.Services
    .AddGraphQLServer()
    .AddAuthorization()
    .AddQueryType<Query>()
    .AddMutationType<Mutation>();


//command service
builder.Services.AddScoped<CatalogCommandService>();
builder.Services.AddScoped<CatalogItemSnapshotFactory>();

//RabbitMQ event publisher
builder.Services.AddSingleton<CatalogEventPublisher>();

// Background worker for outbox processing.
if (builder.Configuration.GetValue<bool>(
    "Catalog:EnableOutboxWorker", true))
{
    builder.Services.AddHostedService<CatalogOutboxWorker>();
}

// Add services to the container.

var app = builder.Build();

app.UseHttpsRedirection();
app.UseRouting();
if (app.Environment.IsDevelopment() &&
    app.Configuration.GetValue<bool>("Frontend:EnableDirectCors"))
    app.UseCors("DirectFrontend");
app.UseAuthentication();
app.UseAuthorization();


//more graphql stuff
app.MapGraphQL("/graphql");

//health check endpoint
app.MapGet("/health", () =>
    Results.Ok(new { status = "ok", service = "catalog" }));


app.Run();


