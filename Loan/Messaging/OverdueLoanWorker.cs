using Loan.Data;
using Loan.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Loan.Messaging;

/// <summary>
/// Runs every few seconds and handles two deadlines:
/// 1. A loan past its due date becomes Overdue and gets a fine (status Created)
///    that must be paid within <see cref="LoanOptions.FinePaymentDays"/>.
/// 2. A fine that is still unpaid after its payment deadline becomes Overdue.
/// </summary>
public class OverdueLoanWorker(
    IServiceScopeFactory scopeFactory,
    IRabbitMqPublisher publisher,
    IOptions<LoanOptions> loanOptions,
    ILogger<OverdueLoanWorker> logger) : BackgroundService
{
    private static readonly TimeSpan CheckInterval = TimeSpan.FromSeconds(10);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(CheckInterval);

        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            await RunOnceAsync(DateTime.UtcNow, stoppingToken);
        }
    }

    /// <summary>One check of both deadlines at the given time. Public so tests can call it.</summary>
    public async Task RunOnceAsync(DateTime utcNow, CancellationToken cancellationToken)
    {
        using var scope = scopeFactory.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<LoanDbContext>();

        await FineOverdueLoansAsync(dbContext, utcNow, cancellationToken);
        await MarkUnpaidFinesOverdueAsync(dbContext, utcNow, cancellationToken);
    }

    private async Task FineOverdueLoansAsync(
        LoanDbContext dbContext,
        DateTime now,
        CancellationToken cancellationToken)
    {
        var overdueLoans = await dbContext.Loans
            .Where(loan =>
                loan.Status == LoanStatus.Active &&
                loan.DueAtUtc < now)
            .ToListAsync(cancellationToken);

        if (overdueLoans.Count == 0)
        {
            return;
        }

        var options = loanOptions.Value;
        var fines = new List<Fine>();

        foreach (var loan in overdueLoans)
        {
            loan.Status = LoanStatus.Overdue;

            // A new fine is not overdue yet: the loaner gets time to pay it.
            var fine = new Fine
            {
                LoanId = loan.Id,
                LoanerId = loan.LoanerId,
                ItemId = loan.ItemId,
                ItemName = loan.ItemName,
                Amount = options.FineAmount,
                Status = FineStatus.Created,
                CreatedAtUtc = now,
                DueAtUtc = now.AddDays(options.FinePaymentDays)
            };

            dbContext.Fines.Add(fine);
            fines.Add(fine);
        }

        // The loan status and its fine are saved together.
        await dbContext.SaveChangesAsync(cancellationToken);

        for (var i = 0; i < overdueLoans.Count; i++)
        {
            var loan = overdueLoans[i];
            var fine = fines[i];

            await publisher.PublishAsync(
                "Loan.Overdue",
                new LoanOverdueEvent(
                    loan.Id,
                    loan.LoanerId,
                    loan.ItemName,
                    loan.DueAtUtc),
                cancellationToken);

            await publisher.PublishAsync(
                "Fine.Created",
                new FineCreatedEvent(
                    fine.Id,
                    fine.LoanId,
                    fine.LoanerId,
                    fine.ItemId,
                    fine.ItemName,
                    fine.Amount,
                    fine.Status.ToString(),
                    fine.CreatedAtUtc,
                    fine.DueAtUtc),
                cancellationToken);
        }

        logger.LogInformation(
            "Marked {LoanCount} loan(s) as overdue and created their fines",
            overdueLoans.Count);
    }

    private async Task MarkUnpaidFinesOverdueAsync(
        LoanDbContext dbContext,
        DateTime now,
        CancellationToken cancellationToken)
    {
        var unpaidFines = await dbContext.Fines
            .Where(fine =>
                fine.Status == FineStatus.Created &&
                fine.DueAtUtc < now)
            .ToListAsync(cancellationToken);

        if (unpaidFines.Count == 0)
        {
            return;
        }

        foreach (var fine in unpaidFines)
        {
            fine.Status = FineStatus.Overdue;
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        foreach (var fine in unpaidFines)
        {
            await publisher.PublishAsync(
                "Fine.Overdue",
                new FineOverdueEvent(
                    fine.Id,
                    fine.LoanId,
                    fine.LoanerId,
                    fine.ItemId,
                    fine.ItemName,
                    fine.Amount,
                    fine.Status.ToString(),
                    fine.DueAtUtc),
                cancellationToken);
        }

        logger.LogInformation(
            "Marked {FineCount} unpaid fine(s) as overdue",
            unpaidFines.Count);
    }
}
