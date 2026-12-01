
using Catalog.GraphQL.Models;
using Catalog.Persistence.Read;
using Catalog.Persistence.Write;
using HotChocolate;
using HotChocolate.Authorization;
using Microsoft.EntityFrameworkCore;
using MongoDB.Driver;

namespace Catalog.GraphQL;

public class Query
{
    [GraphQLDescription("Checks whether Catalog is running.")]
    public string Ping() => "Catalog is running!";


    // Legacy query retained for backward compatibility.
    [GraphQLDeprecated(
        "Use itemsPage for paginated Catalog browsing.")]
    public async Task<List<CatalogItemDocument>> GetItems(
        [Service] IMongoCollection<CatalogItemDocument> collection,
        CancellationToken ct)
    {
        return await collection
            .Find(x => x.IsDeleted != true)
            .Limit(50)
            .ToListAsync(ct);
    }


    // New paginated Catalog query.
    [GraphQLDescription(
        "Returns active Catalog items ordered by ID.")]
    public async Task<CatalogItemsPage> GetItemsPageAsync(
        [Service] IMongoCollection<CatalogItemDocument> collection,
        CancellationToken ct,
        int? afterId = null,
        int take = 20)
    {
        // Prevent excessively large page requests.
        var pageSize = Math.Clamp(take, 1, 50);

        var filter = Builders<CatalogItemDocument>.Filter
            .Where(x => x.IsDeleted != true);

        if (afterId.HasValue)
        {
            filter &= Builders<CatalogItemDocument>.Filter
                .Gt(x => x.Id, afterId.Value);
        }

        // Retrieve one extra record to determine
        // whether another page exists.
        var items = await collection
            .Find(filter)
            .SortBy(x => x.Id)
            .Limit(pageSize + 1)
            .ToListAsync(ct);

        var hasMore = items.Count > pageSize;

        if (hasMore)
        {
            items.RemoveAt(items.Count - 1);
        }

        int? nextAfterId =
            hasMore && items.Count > 0
                ? items[^1].Id
                : null;

        return new CatalogItemsPage(
            items,
            hasMore,
            nextAfterId);
    }


    // Retrieve a single active Catalog item.
    [GraphQLDescription(
        "Returns an active Catalog item by ID.")]
    public async Task<CatalogItemDocument?> GetItemByIdAsync(
        int id,
        [Service] IMongoCollection<CatalogItemDocument> collection,
        CancellationToken ct)
    {
        return await collection
            .Find(x => x.Id == id && x.IsDeleted != true)
            .FirstOrDefaultAsync(ct);
    }


    // Reference data for administrator forms.
    [Authorize(Policy = "AdminOnly")]
    [GraphQLDescription(
        "Returns reference data used when managing Catalog items.")]
    public async Task<CatalogLookups> GetCatalogLookupsAsync(
        [Service] CatalogWriteDbContext db,
        CancellationToken ct)
    {
        var languages = await db.Languages
            .AsNoTracking()
            .OrderBy(x => x.Language1)
            .Select(x => new CatalogLookupOption(
                x.Id,
                x.Language1))
            .ToListAsync(ct);

        var publishers = await db.Publishers
            .AsNoTracking()
            .OrderBy(x => x.Name)
            .Select(x => new CatalogLookupOption(
                x.Id,
                x.Name))
            .ToListAsync(ct);

        var creatorRows = await db.Creators
            .AsNoTracking()
            .OrderBy(x => x.LastName)
            .ThenBy(x => x.FirstName)
            .Select(x => new
            {
                x.Id,
                x.FirstName,
                x.LastName
            })
            .ToListAsync(ct);

        var creators = creatorRows
            .Select(x => new CatalogLookupOption(
                x.Id,
                $"{x.FirstName} {x.LastName}".Trim()))
            .ToList();

        var genres = await db.Genres
            .AsNoTracking()
            .OrderBy(x => x.Name)
            .Select(x => new CatalogLookupOption(
                x.Id,
                x.Name ?? string.Empty))
            .ToListAsync(ct);

        var tags = await db.Tags
            .AsNoTracking()
            .OrderBy(x => x.Name)
            .Select(x => new CatalogLookupOption(
                x.Id,
                x.Name ?? string.Empty))
            .ToListAsync(ct);

        return new CatalogLookups(
            languages,
            publishers,
            creators,
            genres,
            tags);
    }
}
