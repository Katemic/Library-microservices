using Library.Security;
using Microsoft.AspNetCore.Authorization;
using Asp.Versioning;
using Loan.Data;
using Loan.Messaging;
using Loan.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Loan.Controllers;

[ApiController]
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/[controller]")]
[Authorize(Policy = "LibraryMember")]
public class FinesController(
    LoanDbContext dbContext,
    IRabbitMqPublisher publisher) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<Fine>>> GetAll(CancellationToken cancellationToken)
    {
        var query = dbContext.Fines.AsNoTracking();
        if (!User.IsInRole("admin"))
        {
            var userId = User.GetLibraryUserId();
            if (userId == null) return Forbid();
            query = query.Where(fine => fine.LoanerId == userId.Value);
        }
        return await query
            .OrderByDescending(fine => fine.CreatedAtUtc)
            .ToListAsync(cancellationToken);
    }

    [Authorize(Policy = "AdminOnly")]
    [HttpPost("{id:int}/pay")]
    public async Task<ActionResult<Fine>> Pay(
        int id,
        CancellationToken cancellationToken)
    {
        var fine = await dbContext.Fines
            .SingleOrDefaultAsync(item => item.Id == id, cancellationToken);

        if (fine is null)
        {
            return NotFound();
        }

        if (fine.Status == FineStatus.Paid)
        {
            return Conflict("The fine has already been paid.");
        }

        fine.Status = FineStatus.Paid;
        fine.PaidAtUtc = DateTime.UtcNow;
        await dbContext.SaveChangesAsync(cancellationToken);

        await publisher.PublishAsync(
            "Fine.Paid",
            new FinePaidEvent(
                fine.Id,
                fine.LoanId,
                fine.LoanerId,
                fine.ItemId,
                fine.ItemName,
                fine.Amount,
                fine.Status.ToString(),
                fine.PaidAtUtc.Value),
            cancellationToken);

        return Ok(fine);
    }
}