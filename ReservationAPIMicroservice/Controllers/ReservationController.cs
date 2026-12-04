using Library.Security;
using Microsoft.AspNetCore.Authorization;
using Asp.Versioning;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ReservationAPIMicroservice.Data;
using ReservationAPIMicroservice.DTOs.Reservations;
using ReservationAPIMicroservice.Events;
using ReservationAPIMicroservice.Models;
using ReservationAPIMicroservice.Services;
using ReservationAPIMicroservice.Services.RabbitMQ;

namespace ReservationAPIMicroservice.Controllers;

[ApiController]
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/[controller]")]
[Authorize(Policy = "LibraryMember")]
public class ReservationsController : ControllerBase
{
    private readonly IReservationService _reservationService;

    public ReservationsController(
        IReservationService reservationService)
    {
                _reservationService = reservationService;
    }

    // GET: api/reservations
    [HttpGet]
    public async Task<ActionResult<IEnumerable<ReservationResponseDto>>>
        GetReservations()
    {
       
        var ownerId = User.IsInRole("admin") ? null : User.GetLibraryUserId();
        if (!User.IsInRole("admin") && ownerId == null)
            return Forbid();

        var reservations = await _reservationService.GetAllReservationsAsync(ownerId);
        if(reservations == null || !reservations.Any())
        {
            return NotFound();
        }
        return Ok(reservations);
    }

    // GET: api/reservations/5
    [HttpGet("{id}")]
    public async Task<ActionResult<ReservationResponseDto>>
        GetReservation(int id)
    {
        var ownerId = User.IsInRole("admin") ? null : User.GetLibraryUserId();
        if (!User.IsInRole("admin") && ownerId == null)
            return Forbid();

        var reservation = await _reservationService.GetReservationById(id, ownerId);

        if (reservation == null)
            return NotFound();

        return Ok(reservation);
    }

    // POST: api/reservations
    [HttpPost]
    public async Task<ActionResult<ReservationResponseDto>>
        CreateReservation(ReservationCreateDto dto)
    {
        if (dto.UserId <= 0)
            return BadRequest("User ID must be positive.");
        if (!User.IsInRole("admin"))
        {
            var userId = User.GetLibraryUserId();
            if (userId == null || dto.UserId != userId.Value)
                return Forbid();
        }
        var result = await _reservationService.CreateReservationAsync(dto);

        if (result == null)
            return Problem("Reservation creation failed.");

        if (!result.Success)
        {
            if (result.ErrorMessage?.Contains("does not exist") == true)
                return NotFound(result.ErrorMessage);

            return BadRequest(result.ErrorMessage);
        }

        return CreatedAtAction(
            nameof(GetReservation),
            new { id = result.Data!.Id },
            result.Data);
    }

    // DELETE: api/reservations/5
    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteReservation(int id)
    {
        var ownerId = User.IsInRole("admin") ? null : User.GetLibraryUserId();
        if (!User.IsInRole("admin") && ownerId == null)
            return Forbid();

        var deletion = await _reservationService.DeleteReservationAsync(id, ownerId);

        if(deletion == null)
            return NotFound();

        return Ok(deletion);
    }
}
