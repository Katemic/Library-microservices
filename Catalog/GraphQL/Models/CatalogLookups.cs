
namespace Catalog.GraphQL.Models;

public sealed record CatalogLookupOption(
    int Id,
    string Name
);

public sealed record CatalogLookups(
    List<CatalogLookupOption> Languages,
    List<CatalogLookupOption> Publishers,
    List<CatalogLookupOption> Creators,
    List<CatalogLookupOption> Genres,
    List<CatalogLookupOption> Tags
);

