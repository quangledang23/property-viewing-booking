using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PropertyViewing.Api.Dtos;
using PropertyViewing.Api.Services;

namespace PropertyViewing.Api.Controllers;

[ApiController]
[Route("api/viewings")]
public class ViewingsController : ControllerBase
{
    private readonly IBookingService _bookingService;

    public ViewingsController(IBookingService bookingService) => _bookingService = bookingService;

    /// <summary>Books a viewing for the signed-in user (user id taken from the JWT).</summary>
    [HttpPost]
    [Authorize]
    public ActionResult<BookingResponse> Book([FromBody] CreateBookingRequest request)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
            return Unauthorized(new { error = "Token is missing a user identifier." });

        var result = _bookingService.Book(request.PropertyId, request.StartTime, userId);
        if (result.Succeeded)
        {
            var booking = result.Booking!;
            var body = new BookingResponse(
                booking.Id, booking.PropertyId, booking.StartTime, booking.EndTime, booking.UserId);
            return CreatedAtAction(nameof(Book), new { id = booking.Id }, body);
        }

        // `code` lets the client tell the two 409s apart (slot-taken vs. cap reached).
        var error = new { error = result.ErrorMessage, code = result.Error.ToString() };
        return result.Error switch
        {
            BookingErrorType.SlotAlreadyBooked => Conflict(error),     // 409
            BookingErrorType.TooManyActiveBookings => Conflict(error), // 409
            _ => BadRequest(error),                                    // 400
        };
    }

    /// <summary>Returns the slot grid (available + booked) for a property over a date range.</summary>
    [HttpGet("search")]
    [AllowAnonymous]
    public ActionResult<SearchResponse> Search(
        [FromQuery] string propertyId,
        [FromQuery] DateTime from,
        [FromQuery] DateTime to)
    {
        if (string.IsNullOrWhiteSpace(propertyId))
            return BadRequest(new { error = "propertyId is required." });

        return Ok(_bookingService.Search(propertyId, from, to));
    }
}
