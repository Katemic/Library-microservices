using Loan.Messaging;
using Loan.Models;
using Microsoft.EntityFrameworkCore;
using Moq;

namespace LoanUnitTests;

[TestClass]
public sealed class OverdueLoanWorkerTests
{
    private static readonly DateTime Now = new(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);

    /// <summary>A loan made 40 days before <see cref="Now"/>, so 10 days past its 30-day due date.</summary>
    private static Task<Loan.Models.Loan> AddOverdueLoanAsync(LoanTestFixture fixture) =>
        fixture.AddLoanAsync(itemId: 1, inventoryId: null, loanerId: 7, itemName: "Dune", loanedAtUtc: Now.AddDays(-40));

    private static List<string> PublishedKeys(LoanTestFixture fixture) =>
        fixture.Publisher.Invocations.Select(call => (string)call.Arguments[0]).ToList();

    // ------------------------------------------------------------------
    // Loan becomes overdue -> fine is created, not overdue yet
    // ------------------------------------------------------------------

    [TestMethod]
    public async Task OverdueLoan_IsMarkedOverdueAndGetsCreatedFineWithPaymentDeadline()
    {
        using var fixture = new LoanTestFixture();
        var loan = await AddOverdueLoanAsync(fixture);

        await fixture.NewOverdueWorker(new LoanOptions { FineAmount = 25m, FinePaymentDays = 14 })
            .RunOnceAsync(Now, CancellationToken.None);

        await using var db = fixture.NewDbContext();
        Assert.AreEqual(LoanStatus.Overdue, (await db.Loans.FindAsync(loan.Id))!.Status);
        var fine = await db.Fines.SingleAsync();
        Assert.AreEqual(loan.Id, fine.LoanId);
        Assert.AreEqual(7, fine.LoanerId);
        Assert.AreEqual(25m, fine.Amount);
        Assert.AreEqual(FineStatus.Created, fine.Status);
        Assert.AreEqual(Now, fine.CreatedAtUtc);
        Assert.AreEqual(Now.AddDays(14), fine.DueAtUtc);
    }

    [TestMethod]
    public async Task OverdueLoan_PublishesLoanOverdueAndFineCreated_ButNotFineOverdue()
    {
        using var fixture = new LoanTestFixture();
        await AddOverdueLoanAsync(fixture);

        await fixture.NewOverdueWorker().RunOnceAsync(Now, CancellationToken.None);

        CollectionAssert.AreEqual(new[] { "Loan.Overdue", "Fine.Created" }, PublishedKeys(fixture));
        fixture.Publisher.Verify(
            p => p.PublishAsync(
                "Fine.Created",
                It.Is<FineCreatedEvent>(e => e.Status == "Created" && e.DueDate == Now.AddDays(14)),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [TestMethod]
    public async Task LoanNotDueYet_IsLeftAlone()
    {
        using var fixture = new LoanTestFixture();
        var loan = await fixture.AddLoanAsync(itemId: 1, inventoryId: null, loanedAtUtc: Now.AddDays(-5));

        await fixture.NewOverdueWorker().RunOnceAsync(Now, CancellationToken.None);

        await using var db = fixture.NewDbContext();
        Assert.AreEqual(LoanStatus.Active, (await db.Loans.FindAsync(loan.Id))!.Status);
        Assert.AreEqual(0, await db.Fines.CountAsync());
        Assert.AreEqual(0, fixture.Publisher.Invocations.Count);
    }

    [TestMethod]
    public async Task ReturnedLoan_IsNeverFined()
    {
        using var fixture = new LoanTestFixture();
        await fixture.AddLoanAsync(
            itemId: 1, inventoryId: null, loanedAtUtc: Now.AddDays(-40), returnedAtUtc: Now.AddDays(-35));

        await fixture.NewOverdueWorker().RunOnceAsync(Now, CancellationToken.None);

        await using var db = fixture.NewDbContext();
        Assert.AreEqual(0, await db.Fines.CountAsync());
    }

    [TestMethod]
    public async Task RunningTwice_DoesNotFineTheSameLoanAgain()
    {
        using var fixture = new LoanTestFixture();
        await AddOverdueLoanAsync(fixture);
        var worker = fixture.NewOverdueWorker();

        await worker.RunOnceAsync(Now, CancellationToken.None);
        await worker.RunOnceAsync(Now.AddMinutes(1), CancellationToken.None);

        await using var db = fixture.NewDbContext();
        Assert.AreEqual(1, await db.Fines.CountAsync());
    }

    // ------------------------------------------------------------------
    // Fine not paid in time -> overdue
    // ------------------------------------------------------------------

    [TestMethod]
    public async Task UnpaidFine_StaysCreatedUntilItsDeadline()
    {
        using var fixture = new LoanTestFixture();
        await AddOverdueLoanAsync(fixture);
        var worker = fixture.NewOverdueWorker(new LoanOptions { FinePaymentDays = 14 });
        await worker.RunOnceAsync(Now, CancellationToken.None);

        await worker.RunOnceAsync(Now.AddDays(13), CancellationToken.None);

        await using var db = fixture.NewDbContext();
        Assert.AreEqual(FineStatus.Created, (await db.Fines.SingleAsync()).Status);
        CollectionAssert.DoesNotContain(PublishedKeys(fixture), "Fine.Overdue");
    }

    [TestMethod]
    public async Task UnpaidFine_BecomesOverdueAfterItsDeadline_Once()
    {
        using var fixture = new LoanTestFixture();
        await AddOverdueLoanAsync(fixture);
        var worker = fixture.NewOverdueWorker(new LoanOptions { FinePaymentDays = 14 });
        await worker.RunOnceAsync(Now, CancellationToken.None);

        await worker.RunOnceAsync(Now.AddDays(15), CancellationToken.None);
        await worker.RunOnceAsync(Now.AddDays(16), CancellationToken.None);

        await using var db = fixture.NewDbContext();
        Assert.AreEqual(FineStatus.Overdue, (await db.Fines.SingleAsync()).Status);
        Assert.AreEqual(1, PublishedKeys(fixture).Count(key => key == "Fine.Overdue"));
    }

    [TestMethod]
    public async Task PaidFine_NeverBecomesOverdue()
    {
        using var fixture = new LoanTestFixture();
        await AddOverdueLoanAsync(fixture);
        var worker = fixture.NewOverdueWorker(new LoanOptions { FinePaymentDays = 14 });
        await worker.RunOnceAsync(Now, CancellationToken.None);
        await using (var db = fixture.NewDbContext())
        {
            var fine = await db.Fines.SingleAsync();
            fine.Status = FineStatus.Paid;
            fine.PaidAtUtc = Now.AddDays(3);
            await db.SaveChangesAsync();
        }

        await worker.RunOnceAsync(Now.AddDays(30), CancellationToken.None);

        await using var check = fixture.NewDbContext();
        Assert.AreEqual(FineStatus.Paid, (await check.Fines.SingleAsync()).Status);
        CollectionAssert.DoesNotContain(PublishedKeys(fixture), "Fine.Overdue");
    }
}
