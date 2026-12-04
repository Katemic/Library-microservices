using Microsoft.AspNetCore.Mvc;
using ReservationAPIMicroservice.Data;
using ReservationAPIMicroservice.DTOs.Reservations;
using ReservationAPIMicroservice.Events;
using ReservationAPIMicroservice.Models;

namespace ReservationAPIMicroservice.Services
{
        public interface IReservationService
        {
            Task<List<ReservationResponseDto>> GetAllReservationsAsync(int? ownerId = null);
            Task<ReservationResponseDto?>GetReservationById(int id, int? ownerId = null);
            Task<Result<ReservationResponseDto>> CreateReservationAsync(ReservationCreateDto dto);
            Task<Reservation?> DeleteReservationAsync(int id, int? ownerId = null);
        }
}
