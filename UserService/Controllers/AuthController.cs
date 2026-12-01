using Library.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MySqlConnector;
using System.Security.Claims;
using UserService.Services;

namespace UserService.Controllers
{
    [ApiController]
    [Route("api/v1/auth")]
    public class AuthController : ControllerBase
    {
        private readonly UserService.Services.UserService _userService;
        private readonly KeycloakUserClient _keycloakUserClient;

        public AuthController(
            UserService.Services.UserService userService,
            KeycloakUserClient keycloakUserClient)
        {
            _userService = userService;
            _keycloakUserClient = keycloakUserClient;
        }

        // Return the identity from a validated Keycloak JWT.
        [Authorize(Policy = "LibraryUser")]
        [HttpGet("me")]
        public IActionResult GetCurrentUser()
        {
            var userId = User.FindFirstValue("sub");
            var username = User.FindFirstValue(
                "preferred_username");
            var email = User.FindFirstValue("email");

            return Ok(new
            {
                UserId = userId,
                LibraryUserId = User.GetLibraryUserId(),
                IsAdmin = User.IsInRole("admin"),
                Username = username,
                Email = email,
                Authenticated = User.Identity?.IsAuthenticated
            });
        }

        // Create or retrieve the authenticated user's library profile.
        // The Keycloak subject is always read from the validated JWT.
        [Authorize(Policy = "LibraryUser")]
        [HttpPost("profile")]
        public async Task<IActionResult> CreateOrGetProfile()
        {
            var keycloakSubject = User.FindFirstValue("sub");
            var email = User.FindFirstValue("email");

            // A valid Keycloak subject is required.
            if (string.IsNullOrWhiteSpace(keycloakSubject))
            {
                return Unauthorized(
                    "Keycloak subject is missing.");
            }

            // The email claim is required for this profile model.
            if (string.IsNullOrWhiteSpace(email))
            {
                return BadRequest(
                    "The access token does not contain an email claim.");
            }

            // Read profile information from the validated JWT.
            var firstName =
                User.FindFirstValue("given_name")
                ?? string.Empty;

            var lastName =
                User.FindFirstValue("family_name")
                ?? string.Empty;

            try
            {
                var existing = await _userService.GetUserByKeycloakSubjectAsync(keycloakSubject);
                if (existing != null && !existing.IsActive)
                    return Forbid();

                // Keep sensitive attributes out of the token.
                var attributes = await _keycloakUserClient.GetUserAttributesAsync(keycloakSubject);

                // Create or retrieve the library profile in MySQL.
                var result =
                    await _userService.GetOrCreateKeycloakUserAsync(
                        keycloakSubject,
                        firstName,
                        lastName,
                        email,
                        attributes.CPR,
                        attributes.TLF);

                if (!result.User.IsActive)
                    return Forbid();

                // The profile and outbox have already committed in MySQL.
                // This is safe to retry if Keycloak was temporarily unavailable.
                await _keycloakUserClient.SetLibraryUserIdAsync(keycloakSubject, result.User.Id);

                // Do not expose CPR in the API response.
                return Ok(new
                {
                    result.User.Id,
                    result.User.KeycloakSubject,
                    result.User.FirstName,
                    result.User.LastName,
                    result.User.Email,
                    result.User.TLF,
                    result.User.IsActive,
                    Created = result.Created,
                    RefreshRequired = User.GetLibraryUserId() != result.User.Id
                });
            }
            catch (LibraryIdMappingConflictException)
            {
                return Conflict(new { Message = "Library identity mapping needs administrator review." });
            }
            catch (HttpRequestException)
            {
                return StatusCode(503, new { Message = "Identity provisioning is unavailable. Retry profile initialization." });
            }
            catch (TaskCanceledException) when (!HttpContext.RequestAborted.IsCancellationRequested)
            {
                return StatusCode(503, new { Message = "Identity provisioning timed out. Retry profile initialization." });
            }
            catch (DbUpdateException ex)
                when (ex.InnerException is MySqlException mysqlEx
                    && mysqlEx.Number == 1062
                    && mysqlEx.Message.Contains("IX_Users_CPR"))
            {
                // MySQL rejected a duplicate CPR value.
                return Conflict(new
                {
                    Message = "CPR number is already registered."
                });
            }
        }
    }
}
