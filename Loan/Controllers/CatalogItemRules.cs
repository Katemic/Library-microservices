namespace Loan.Controllers;

/// <summary>
/// Error messages for the rule that copies and loans may only be created
/// for items Catalog has sent to Loan and has not deleted.
/// </summary>
internal static class CatalogItemRules
{
    public static string UnknownItem(int itemId) =>
        $"Item {itemId} is unknown: Catalog has not sent it to Loan (yet).";

    public static string DeletedItem(int itemId) =>
        $"Item {itemId} has been deleted in Catalog.";
}
