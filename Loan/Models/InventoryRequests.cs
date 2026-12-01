using System.ComponentModel.DataAnnotations;

namespace Loan.Models;

/// <summary>
/// What a client sends to register a new copy. The id is chosen by the
/// database and a new copy always starts as Available.
/// </summary>
public class CreateInventoryRequest
{
    /// <summary>The Catalog item this is a copy of.</summary>
    /// <example>101</example>
    [Range(1, int.MaxValue)]
    public int ItemId { get; set; }

    /// <summary>Unique barcode of this physical copy.</summary>
    /// <example>CAT-101-1</example>
    [MaxLength(128)]
    public string Barcode { get; set; } = string.Empty;

    /// <summary>Where the copy is kept.</summary>
    /// <example>Main library - shelf A1</example>
    [MaxLength(128)]
    public string Placement { get; set; } = string.Empty;
}

/// <summary>
/// What a client may change on an existing copy. A copy always stays a
/// copy of the same item, so there is no ItemId here.
/// </summary>
public class UpdateInventoryRequest
{
    /// <summary>Available, Loaned or Unavailable.</summary>
    /// <example>Unavailable</example>
    [EnumDataType(typeof(InventoryStatus))]
    public InventoryStatus Status { get; set; }

    /// <summary>Unique barcode of this physical copy.</summary>
    /// <example>CAT-101-1</example>
    [MaxLength(128)]
    public string Barcode { get; set; } = string.Empty;

    /// <summary>Where the copy is kept.</summary>
    /// <example>Main library - shelf B2</example>
    [MaxLength(128)]
    public string Placement { get; set; } = string.Empty;
}
