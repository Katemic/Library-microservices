using Microsoft.AspNetCore.Mvc;

namespace LoanUnitTests;

[TestClass]
public sealed class LoanReadAuthorizationTests
{
    [TestMethod]
    public async Task Member_CannotReadAnotherUsersLoanById()
    {
        using var fixture = new LoanTestFixture(role: "user", userId: 42);
        var loan = await fixture.AddLoanAsync(itemId: 1, inventoryId: null, loanerId: 73);
        var result = await fixture.Controller.GetById(loan.Id, CancellationToken.None);
        Assert.IsInstanceOfType<NotFoundResult>(result.Result);
    }

    [TestMethod]
    public async Task Member_CannotReadAnotherLoanersCollection()
    {
        using var fixture = new LoanTestFixture(role: "user", userId: 42);
        var result = await fixture.Controller.GetByLoaner(73, CancellationToken.None);
        Assert.IsInstanceOfType<ForbidResult>(result.Result);
    }

    [TestMethod]
    public async Task Member_CanReadOwnLoanByIdAndLoaner()
    {
        using var fixture = new LoanTestFixture(role: "user", userId: 42);
        var own = await fixture.AddLoanAsync(itemId: 1, inventoryId: null, loanerId: 42);
        await fixture.AddLoanAsync(itemId: 2, inventoryId: null, loanerId: 73);
        var one = await fixture.Controller.GetById(own.Id, CancellationToken.None);
        Assert.IsInstanceOfType<OkObjectResult>(one.Result);
        var list = await fixture.Controller.GetByLoaner(42, CancellationToken.None);
        Assert.AreEqual(1, list.Value!.Count);
        Assert.AreEqual(own.Id, list.Value[0].Id);
    }

    [TestMethod]
    public async Task Member_WithoutLibraryId_CannotUseNewReadEndpoints()
    {
        using var fixture = new LoanTestFixture(role: "user");
        Assert.IsInstanceOfType<ForbidResult>((await fixture.Controller.GetById(1, CancellationToken.None)).Result);
        Assert.IsInstanceOfType<ForbidResult>((await fixture.Controller.GetByLoaner(1, CancellationToken.None)).Result);
    }
}
