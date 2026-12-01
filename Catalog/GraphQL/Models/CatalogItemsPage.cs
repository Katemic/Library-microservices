using Catalog.Persistence.Read;

namespace Catalog.GraphQL.Models;

public sealed record CatalogItemsPage(
    List<CatalogItemDocument> Items,
    bool HasMore,
    int? NextAfterId
);

