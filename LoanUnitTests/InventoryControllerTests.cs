using Loan.Controllers;
using Loan.Messaging;
using Loan.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Moq;

namespace LoanUnitTests;

[TestClass]
public sealed class InventoryControllerTests
{
    private static InventoryController NewController(LoanTestFixture fixture) =>
        new(fixture.Db, fixture.Publisher.Object);

    private static CreateInventoryRequest NewCopy(int itemId, string barcode = "BC-1") =>
        new() { ItemId = itemId, Barcode = barcode, Placement = "Shelf A1" };

    // ------------------------------------------------------------------
    // Create: the item must be known to Loan and not deleted
    // ------------------------------------------------------------------

    [TestMethod]
    public async Task Create_KnownItem_ReturnsCreatedAndPublishesEvent()
    {
        using var fixture = new LoanTestFixture();
        await fixture.AddItemSnapshotAsync(id: 1, name: "Dune");

        var result = await NewController(fixture).Create(NewCopy(itemId: 1), CancellationToken.None);

        Assert.IsInstanceOfType<CreatedAtActionResult>(result.Result);
        fixture.Publisher.Verify(
            p => p.PublishAsync("Inventory.Created", It.IsAny<InventoryCreatedEvent>(), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [TestMethod]
    public async Task Create_UnknownItem_ReturnsNotFound()
    {
        using var fixture = new LoanTestFixture();

        var result = await NewController(fixture).Create(NewCopy(itemId: 777001), CancellationToken.None);

        Assert.IsInstanceOfType<NotFoundObjectResult>(result.Result);
    }

    [TestMethod]
    public async Task Create_DeletedItem_ReturnsConflict()
    {
        using var fixture = new LoanTestFixture();
        await fixture.AddItemSnapshotAsync(id: 1, name: "Dune", isDeleted: true);

        var result = await NewController(fixture).Create(NewCopy(itemId: 1), CancellationToken.None);

        Assert.IsInstanceOfType<ConflictObjectResult>(result.Result);
    }

    [TestMethod]
    public async Task Create_UnknownOrDeletedItem_SavesNothingAndPublishesNothing()
    {
        using var fixture = new LoanTestFixture();
        await fixture.AddItemSnapshotAsync(id: 2, name: "Gone", isDeleted: true);
        var controller = NewController(fixture);

        await controller.Create(NewCopy(itemId: 1, barcode: "BC-1"), CancellationToken.None);
        await controller.Create(NewCopy(itemId: 2, barcode: "BC-2"), CancellationToken.None);

        await using var db = fixture.NewDbContext();
        Assert.AreEqual(0, await db.Inventories.CountAsync());
        // Nothing was published, so Reservation never hears about the copy.
        Assert.AreEqual(0, fixture.Publisher.Invocations.Count);
    }

    [TestMethod]
    public async Task Create_NewCopyIsAvailableWithTrimmedBarcode()
    {
        using var fixture = new LoanTestFixture();
        await fixture.AddItemSnapshotAsync(id: 1, name: "Dune");

        var result = await NewController(fixture).Create(NewCopy(itemId: 1, barcode: "  BC-9  "), CancellationToken.None);

        var copy = (Inventory)((CreatedAtActionResult)result.Result!).Value!;
        Assert.AreEqual(1, copy.ItemId);
        Assert.AreEqual(InventoryStatus.Available, copy.Status);
        Assert.AreEqual("BC-9", copy.Barcode);
    }

    // ------------------------------------------------------------------
    // Update: status, barcode and placement change; the item never does
    // ------------------------------------------------------------------

    [TestMethod]
    public async Task Update_ChangesFieldsAndKeepsItem()
    {
        using var fixture = new LoanTestFixture();
        var copy = await fixture.AddInventoryAsync(itemId: 1);

        var result = await NewController(fixture).Update(
            copy.Id,
            new UpdateInventoryRequest { Status = InventoryStatus.Unavailable, Barcode = "BC-NEW", Placement = "Shelf Z9" },
            CancellationToken.None);

        Assert.IsInstanceOfType<OkObjectResult>(result.Result);
        await using var db = fixture.NewDbContext();
        var saved = (await db.Inventories.FindAsync(copy.Id))!;
        Assert.AreEqual(1, saved.ItemId);
        Assert.AreEqual(InventoryStatus.Unavailable, saved.Status);
        Assert.AreEqual("BC-NEW", saved.Barcode);
        Assert.AreEqual("Shelf Z9", saved.Placement);
        fixture.Publisher.Verify(
            p => p.PublishAsync("Inventory.Updated", It.Is<InventoryUpdatedEvent>(e => e.ItemId == 1), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [TestMethod]
    public async Task Update_UnknownCopy_ReturnsNotFound()
    {
        using var fixture = new LoanTestFixture();

        var result = await NewController(fixture).Update(
            12345,
            new UpdateInventoryRequest { Barcode = "BC-1", Placement = "Shelf A1" },
            CancellationToken.None);

        Assert.IsInstanceOfType<NotFoundResult>(result.Result);
    }

    [TestMethod]
    public void UpdateRequest_HasNoItemId()
    {
        // The item of a copy can't be changed, so the request must not offer it.
        Assert.IsNull(typeof(UpdateInventoryRequest).GetProperty("ItemId"));
    }
}
