using System.ComponentModel.DataAnnotations;

namespace Loan.Models;

/// <summary>
/// What a client sends to create a loan. The loan date, due date,
/// status and return date are all set by the server, and the item
/// name comes from Catalog.
/// </summary>
public class CreateLoanRequest
{
    /// <summary>The Catalog item to loan.</summary>
    /// <example>101</example>
    [Range(1, int.MaxValue)]
    public int ItemId { get; set; }

    /// <summary>The user who borrows the item.</summary>
    /// <example>1</example>
    [Range(1, int.MaxValue)]
    public int LoanerId { get; set; }

    /// <summary>
    /// Optional: a specific copy to hand out (e.g. a scanned barcode).
    /// Leave it out and the first available copy of the item is used.
    /// </summary>
    /// <example>null</example>
    public int? InventoryId { get; set; }
}
